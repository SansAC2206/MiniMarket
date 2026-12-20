using System.Security.Claims;
using System.Text.Json;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Список сравнения товаров.
/// <para>
/// Как и корзина, хранится по-разному: у авторизованного пользователя —
/// в таблице <c>UserCompareItems</c>, у гостя — в сессии под ключом <c>compare</c>.
/// Сравнивать можно только товары одной категории: категорию задаёт первый
/// добавленный товар, остальные должны ей соответствовать.
/// </para>
/// </summary>
public class CompareService
{
    /// <summary>Максимальное число товаров в списке сравнения.</summary>
    public const int MaxItems = 3;

    /// <summary>Минимальное число товаров, при котором сравнение имеет смысл.</summary>
    public const int MinItems = 2;

    /// <summary>Ключ сессии, под которым хранится сравнение гостя.</summary>
    private const string SessionKey = "compare";

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;

    /// <summary>Создаёт сервис сравнения.</summary>
    public CompareService(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    /// <summary>Текущая сессия. Сервис работает только внутри HTTP-запроса.</summary>
    private ISession Session =>
        _http.HttpContext?.Session
        ?? throw new InvalidOperationException(
            "CompareService доступен только внутри HTTP-запроса: вне него нет ни сессии, ни пользователя.");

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
    /// Возвращает идентификаторы товаров в списке сравнения.
    /// </summary>
    /// <remarks>
    /// Идентификаторы удалённых товаров отбрасываются: без этого «мёртвые» записи
    /// занимали бы места в лимите <see cref="MaxItems"/>, и пользователь не смог бы
    /// добавить новые товары, не видя при этом ни одной позиции в списке.
    /// </remarks>
    public List<int> GetIds()
    {
        if (UserId.HasValue)
        {
            var ids = _db.UserCompareItems
                .Where(x => x.UserId == UserId.Value)
                .Select(x => x.ProductId)
                .ToList();

            return FilterExisting(ids);
        }

        var guestIds = ReadGuestIds();
        if (guestIds.Count == 0)
            return guestIds;

        var existing = FilterExisting(guestIds);
        if (existing.Count != guestIds.Count)
            SaveGuestIds(existing);

        return existing;
    }

    /// <summary>
    /// Возвращает категорию товаров в списке сравнения.
    /// </summary>
    /// <returns>Категория или null, если список пуст.</returns>
    /// <remarks>
    /// Категория определяется по первому товару списка и служит ограничением
    /// для всех последующих: сравнивать ноутбук с мышью бессмысленно.
    /// </remarks>
    public string? GetCategory() => GetCategoryOf(GetIds());

    /// <summary>Проверяет, есть ли товар в списке сравнения.</summary>
    public bool Contains(int productId) => GetIds().Contains(productId);

    /// <summary>Количество товаров в списке сравнения.</summary>
    public int Count() => GetIds().Count;

    // ─────────────────────────── Изменение ───────────────────────────

    /// <summary>
    /// Добавляет товар в сравнение или убирает его, если он уже там есть.
    /// </summary>
    /// <param name="productId">Идентификатор товара.</param>
    /// <returns>
    /// ok — операция выполнена; added — товар добавлен (true) или удалён (false);
    /// error — причина отказа.
    /// </returns>
    public (bool ok, bool added, string? error) Toggle(int productId)
    {
        var product = _db.Products.FirstOrDefault(p => p.Id == productId);
        if (product == null)
            return (false, false, "Товар не найден");

        var ids = GetIds();

        // Повторное нажатие убирает товар из списка — категория при удалении не важна.
        if (ids.Contains(productId))
        {
            ids.Remove(productId);
            Save(ids);
            return (true, false, null);
        }

        // Сравнивать можно только товары одной категории: категорию задаёт
        // первый товар списка. Ноутбук и мышь несопоставимы по характеристикам.
        var category = GetCategoryOf(ids);
        if (category != null && category != product.Category)
        {
            return (false, false,
                $"Сравнивать можно только товары одной категории. В сравнении уже есть «{category}».");
        }

        if (ids.Count >= MaxItems)
            return (false, false, $"Можно сравнивать максимум {MaxItems} товара");

        ids.Add(productId);
        Save(ids);
        return (true, true, null);
    }

    /// <summary>Очищает список сравнения.</summary>
    public void Clear()
    {
        if (UserId.HasValue)
        {
            var dbItems = _db.UserCompareItems.Where(x => x.UserId == UserId.Value).ToList();
            _db.UserCompareItems.RemoveRange(dbItems);
            _db.SaveChanges();
            return;
        }

        Session.Remove(SessionKey);
    }

    // ─────────────────────── Перенос при входе ───────────────────────

    /// <summary>
    /// Переносит список сравнения гостя в базу данных при входе пользователя.
    /// </summary>
    /// <param name="userId">Идентификатор вошедшего пользователя.</param>
    /// <remarks>
    /// Переносятся только существующие товары одной категории и не больше лимита.
    /// Товары других категорий могли попасть в гостевой список до появления
    /// этой проверки — при переносе они отбрасываются.
    /// </remarks>
    public void MergeGuestCompare(int userId)
    {
        var guestIds = ReadGuestIds();
        if (guestIds.Count == 0)
            return;

        var products = _db.Products
            .Where(p => guestIds.Contains(p.Id))
            .ToDictionary(p => p.Id);

        // Категория определяется по первому существующему товару гостевого списка.
        var category = guestIds
            .Where(products.ContainsKey)
            .Select(id => products[id].Category)
            .FirstOrDefault();

        foreach (var productId in guestIds)
        {
            if (!products.TryGetValue(productId, out var product))
                continue;

            if (category != null && product.Category != category)
                continue;

            if (_db.UserCompareItems.Any(x => x.UserId == userId && x.ProductId == productId))
                continue;

            if (_db.UserCompareItems.Count(x => x.UserId == userId) >= MaxItems)
                break;

            _db.UserCompareItems.Add(new UserCompareItem { UserId = userId, ProductId = productId });
        }

        _db.SaveChanges();
        Session.Remove(SessionKey);
    }

    // ─────────────────────── Вспомогательные методы ───────────────────────

    /// <summary>
    /// Сохраняет список сравнения: в базу для авторизованного пользователя,
    /// в сессию — для гостя.
    /// </summary>
    /// <param name="ids">Итоговый список идентификаторов.</param>
    private void Save(List<int> ids)
    {
        if (UserId.HasValue)
        {
            var userId = UserId.Value;

            // Приводим таблицу к состоянию списка: лишние записи удаляем, недостающие добавляем.
            var current = _db.UserCompareItems.Where(x => x.UserId == userId).ToList();

            _db.UserCompareItems.RemoveRange(current.Where(x => !ids.Contains(x.ProductId)));

            var existingIds = current.Select(x => x.ProductId).ToHashSet();
            foreach (var id in ids.Where(id => !existingIds.Contains(id)))
                _db.UserCompareItems.Add(new UserCompareItem { UserId = userId, ProductId = id });

            _db.SaveChanges();
            return;
        }

        SaveGuestIds(ids);
    }

    /// <summary>
    /// Определяет категорию товаров в списке сравнения по первому товару.
    /// </summary>
    /// <param name="ids">Актуальный список идентификаторов.</param>
    /// <returns>Категория или null, если список пуст.</returns>
    private string? GetCategoryOf(List<int> ids)
    {
        if (ids.Count == 0)
            return null;

        return _db.Products
            .Where(p => p.Id == ids[0])
            .Select(p => p.Category)
            .FirstOrDefault();
    }

    /// <summary>Оставляет только идентификаторы существующих товаров.</summary>
    private List<int> FilterExisting(List<int> productIds)
    {
        if (productIds.Count == 0)
            return productIds;

        return _db.Products
            .Where(p => productIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToList();
    }

    /// <summary>Читает список сравнения гостя из сессии.</summary>
    private List<int> ReadGuestIds()
    {
        var json = Session.GetString(SessionKey);
        if (string.IsNullOrEmpty(json))
            return new List<int>();

        try
        {
            return JsonSerializer.Deserialize<List<int>>(json) ?? new List<int>();
        }
        catch (JsonException)
        {
            Session.Remove(SessionKey);
            return new List<int>();
        }
    }

    /// <summary>Сохраняет список сравнения гостя в сессию.</summary>
    private void SaveGuestIds(List<int> ids) =>
        Session.SetString(SessionKey, JsonSerializer.Serialize(ids));
}