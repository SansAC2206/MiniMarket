using System.Security.Claims;
using System.Text.Json;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Корзина покупателя.
/// <para>
/// Позиции авторизованного пользователя хранятся в таблице <c>UserCartItems</c>,
/// позиции гостя — в сессии под ключом <c>cart</c> в виде JSON.
/// При входе гостевая корзина переносится в базу методом <see cref="MergeGuestCart"/>.
/// </para>
/// </summary>
public class CartService
{
    /// <summary>Ключ сессии, под которым хранится корзина гостя.</summary>
    private const string SessionKey = "cart";

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;

    /// <summary>Создаёт сервис корзины.</summary>
    public CartService(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    /// <summary>Текущая сессия. Сервис работает только внутри HTTP-запроса.</summary>
    private ISession Session =>
        _http.HttpContext?.Session
        ?? throw new InvalidOperationException(
            "CartService доступен только внутри HTTP-запроса: вне него нет ни сессии, ни пользователя.");

    /// <summary>Идентификатор авторизованного пользователя или null, если гость.</summary>
    private int? UserId
    {
        get
        {
            var value = _http.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }
    }

    // ─────────────────────────── Чтение ───────────────────────────

    /// <summary>
    /// Возвращает содержимое корзины с актуальными названиями и ценами товаров.
    /// </summary>
    public List<CartItem> GetItems() =>
        UserId.HasValue ? GetUserItems(UserId.Value) : GetGuestItems();

    /// <summary>Количество единиц товара в корзине.</summary>
    public int Count() => GetItems().Sum(i => i.Quantity);

    /// <summary>Суммарная стоимость корзины.</summary>
    public decimal Total() => GetItems().Sum(i => i.Total);

    /// <summary>Корзина авторизованного пользователя из базы данных.</summary>
    private List<CartItem> GetUserItems(int userId)
    {
        var dbItems = _db.UserCartItems
            .Where(x => x.UserId == userId)
            .ToList();

        if (dbItems.Count == 0)
            return new List<CartItem>();

        // Данные товаров подтягиваем одним запросом, а не по одному на позицию.
        var productIds = dbItems.Select(x => x.ProductId).ToList();
        var products = _db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionary(p => p.Id);

        return dbItems
            .Where(x => products.ContainsKey(x.ProductId)) // товар могли удалить
            .Select(x =>
            {
                var product = products[x.ProductId];
                return new CartItem
                {
                    ProductId = x.ProductId,
                    Name = product.Name,
                    Price = product.EffectivePrice,
                    Quantity = x.Quantity
                };
            })
            .ToList();
    }

    /// <summary>Корзина гостя из сессии.</summary>
    /// <remarks>
    /// Название и цену всегда берём из каталога: скидка зависит от остатка и могла
    /// измениться, пока товар лежал в корзине. Позиции удалённых товаров убираем
    /// сразу, иначе оформление заказа для гостя всегда будет завершаться ошибкой.
    /// </remarks>
    private List<CartItem> GetGuestItems()
    {
        var items = ReadGuestItems();
        if (items.Count == 0)
            return items;

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = _db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionary(p => p.Id);

        bool changed = items.RemoveAll(i => !products.ContainsKey(i.ProductId)) > 0;

        foreach (var item in items)
        {
            var product = products[item.ProductId];
            if (item.Name == product.Name && item.Price == product.EffectivePrice)
                continue;

            item.Name = product.Name;
            item.Price = product.EffectivePrice;
            changed = true;
        }

        if (changed)
            SaveGuestItems(items);

        return items;
    }

    // ─────────────────────────── Изменение ───────────────────────────

    /// <summary>
    /// Добавляет товар в корзину.
    /// </summary>
    /// <param name="product">Товар (должен существовать в каталоге).</param>
    /// <param name="qty">Сколько единиц добавить.</param>
    /// <returns>ok = true при успехе, иначе текст ошибки.</returns>
    public (bool ok, string? error) Add(Product product, int qty = 1)
    {
        if (qty <= 0)
            return (false, "Некорректное количество");

        if (product.Stock <= 0)
            return (false, "Товара нет в наличии");

        var items = GetItems();
        var existing = items.FirstOrDefault(i => i.ProductId == product.Id);
        int inCart = existing?.Quantity ?? 0;

        if (inCart + qty > product.Stock)
            return (false, $"На складе только {product.Stock} шт. (в корзине уже {inCart})");

        if (UserId.HasValue)
        {
            var dbItem = _db.UserCartItems
                .FirstOrDefault(x => x.UserId == UserId.Value && x.ProductId == product.Id);

            if (dbItem != null)
            {
                dbItem.Quantity += qty;
            }
            else
            {
                _db.UserCartItems.Add(new UserCartItem
                {
                    UserId = UserId.Value,
                    ProductId = product.Id,
                    Quantity = qty
                });
            }

            _db.SaveChanges();
        }
        else
        {
            if (existing != null)
            {
                existing.Quantity += qty;
            }
            else
            {
                items.Add(new CartItem
                {
                    ProductId = product.Id,
                    Name = product.Name,
                    Price = product.EffectivePrice,
                    Quantity = qty
                });
            }

            SaveGuestItems(items);
        }

        return (true, null);
    }

    /// <summary>
    /// Устанавливает точное количество единиц товара в корзине.
    /// </summary>
    /// <param name="productId">Идентификатор товара.</param>
    /// <param name="qty">Новое количество (должно быть больше нуля).</param>
    /// <param name="product">Товар, нужен для проверки остатка на складе.</param>
    public (bool ok, string? error) SetQuantity(int productId, int qty, Product product)
    {
        if (qty <= 0)
            return (false, "Количество должно быть больше нуля");

        if (qty > product.Stock)
            return (false, $"На складе только {product.Stock} шт.");

        if (UserId.HasValue)
        {
            var dbItem = _db.UserCartItems
                .FirstOrDefault(x => x.UserId == UserId.Value && x.ProductId == productId);

            if (dbItem == null)
                return (false, "Товар не найден в корзине");

            dbItem.Quantity = qty;
            _db.SaveChanges();
            return (true, null);
        }

        var items = GetItems();
        var existing = items.FirstOrDefault(i => i.ProductId == productId);
        if (existing == null)
            return (false, "Товар не найден в корзине");

        existing.Quantity = qty;
        SaveGuestItems(items);
        return (true, null);
    }

    /// <summary>Удаляет товар из корзины.</summary>
    public void Remove(int productId)
    {
        if (UserId.HasValue)
        {
            var dbItem = _db.UserCartItems
                .FirstOrDefault(x => x.UserId == UserId.Value && x.ProductId == productId);

            if (dbItem != null)
            {
                _db.UserCartItems.Remove(dbItem);
                _db.SaveChanges();
            }

            return;
        }

        var items = GetItems();
        if (items.RemoveAll(i => i.ProductId == productId) > 0)
            SaveGuestItems(items);
    }

    /// <summary>Полностью очищает корзину.</summary>
    public void Clear()
    {
        if (UserId.HasValue)
        {
            var dbItems = _db.UserCartItems.Where(x => x.UserId == UserId.Value).ToList();
            _db.UserCartItems.RemoveRange(dbItems);
            _db.SaveChanges();
            return;
        }

        Session.Remove(SessionKey);
    }

    // ─────────────────────── Перенос при входе ───────────────────────

    /// <summary>
    /// Переносит корзину гостя в базу данных при входе пользователя.
    /// Количество ограничивается остатком на складе, чтобы после входа
    /// в корзине не оказалось больше товара, чем есть в наличии.
    /// </summary>
    /// <param name="userId">Идентификатор вошедшего пользователя.</param>
    public void MergeGuestCart(int userId)
    {
        var guestItems = ReadGuestItems();
        if (guestItems.Count == 0)
            return;

        var productIds = guestItems.Select(i => i.ProductId).Distinct().ToList();
        var products = _db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionary(p => p.Id);

        var dbItems = _db.UserCartItems
            .Where(x => x.UserId == userId && productIds.Contains(x.ProductId))
            .ToDictionary(x => x.ProductId);

        foreach (var guestItem in guestItems)
        {
            if (!products.TryGetValue(guestItem.ProductId, out var product))
                continue; // товар удалён из каталога

            int already = dbItems.TryGetValue(guestItem.ProductId, out var dbItem) ? dbItem.Quantity : 0;
            int merged = Math.Min(already + guestItem.Quantity, product.Stock);

            if (merged <= 0)
                continue;

            if (dbItem != null)
                dbItem.Quantity = merged;
            else
                _db.UserCartItems.Add(new UserCartItem
                {
                    UserId = userId,
                    ProductId = guestItem.ProductId,
                    Quantity = merged
                });
        }

        _db.SaveChanges();
        Session.Remove(SessionKey);
    }

    // ─────────────────────── Работа с сессией ───────────────────────

    /// <summary>Читает корзину гостя из сессии.</summary>
    private List<CartItem> ReadGuestItems()
    {
        var json = Session.GetString(SessionKey);
        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
        }
        catch (JsonException)
        {
            // Данные в сессии повреждены — начинаем корзину заново,
            // чтобы не отдавать пользователю ошибку 500.
            Session.Remove(SessionKey);
            return new List<CartItem>();
        }
    }

    /// <summary>Сохраняет корзину гостя в сессию.</summary>
    private void SaveGuestItems(List<CartItem> items) =>
        Session.SetString(SessionKey, JsonSerializer.Serialize(items));
}