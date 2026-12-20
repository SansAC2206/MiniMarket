using Microsoft.EntityFrameworkCore;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Работа с заказами: выборка, смена статуса, оформление и удаление.
/// </summary>
public class OrderService
{
    /// <summary>Сколько дней хранится доставленный заказ.</summary>
    public const int ReturnWindowDays = 14;

    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис заказов.</summary>
    public OrderService(AppDbContext db) => _db = db;

    // ─────────────────────────── Чтение ───────────────────────────

    /// <summary>Все заказы с позициями, новые — первыми (для администратора).</summary>
    public List<Order> GetAll() =>
        _db.Orders
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .ToList();

    /// <summary>Заказы конкретного пользователя, новые — первыми.</summary>
    public List<Order> GetForUser(int userId) =>
        _db.Orders
            .Include(o => o.Items)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToList();

    /// <summary>Заказ по идентификатору вместе с позициями или null.</summary>
    public Order? GetById(int id) =>
        _db.Orders
            .Include(o => o.Items)
            .FirstOrDefault(o => o.Id == id);

    /// <summary>
    /// Проверяет, куплен ли товар пользователем: право оставить отзыв есть
    /// только у того, кто получил заказ с этим товаром.
    /// </summary>
    public bool HasPurchased(int userId, int productId) =>
        _db.Orders.Any(o => o.UserId == userId
                            && o.Status == OrderStatuses.Delivered
                            && o.Items.Any(i => i.ProductId == productId));

    /// <summary>
    /// Находит заказ по коду отслеживания, игнорируя регистр введённых символов.
    /// </summary>
    public Order? GetByTracking(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        // Код состоит только из латинских букв и цифр, поэтому SQLite-функция upper()
        // (она приводит регистр только латиницы) здесь даёт корректный результат.
        var cleanCode = code.Trim().ToUpperInvariant();

        return _db.Orders
            .Include(o => o.Items)
            .FirstOrDefault(o => o.TrackingCode.ToUpper() == cleanCode);
    }

    // ─────────────────────────── Изменение ───────────────────────────

    /// <summary>Меняет статус заказа.</summary>
    public void UpdateStatus(int id, string status)
    {
        var order = _db.Orders.Find(id);
        if (order == null)
            return;

        order.Status = status;
        _db.SaveChanges();
    }

    /// <summary>Удаляет заказ вместе с позициями.</summary>
    public void Delete(int id)
    {
        // Позиции загружаем вместе с заказом: тогда EF Core удалит их сам,
        // не полагаясь на каскад на стороне базы данных.
        var order = _db.Orders
            .Include(o => o.Items)
            .FirstOrDefault(o => o.Id == id);

        if (order == null)
            return;

        _db.Orders.Remove(order);
        _db.SaveChanges();
    }

    /// <summary>
    /// Удаляет доставленные заказы, которые хранятся дольше <see cref="ReturnWindowDays"/> дней.
    /// </summary>
    /// <returns>Сколько заказов удалено.</returns>
    /// <remarks>
    /// Отсчёт ведётся от даты оформления: отдельного поля «дата доставки» в модели нет,
    /// поэтому «отработанным» считается доставленный заказ старше ReturnWindowDays.
    /// </remarks>
    public async Task<int> DeleteExpiredOrdersAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-ReturnWindowDays);

        var expired = await _db.Orders
            .Where(o => o.Status == OrderStatuses.Delivered && o.CreatedAt < cutoff)
            .ToListAsync(cancellationToken);

        if (expired.Count == 0)
            return 0;

        _db.Orders.RemoveRange(expired);
        await _db.SaveChangesAsync(cancellationToken);

        return expired.Count;
    }

    // ─────────────────────── Оформление заказа ───────────────────────

    /// <summary>
    /// Оформляет заказ: списывает товары со склада и создаёт заказ в одной транзакции.
    /// </summary>
    /// <param name="user">Покупатель.</param>
    /// <param name="items">Содержимое корзины на момент оформления.</param>
    /// <param name="customerName">Имя получателя.</param>
    /// <param name="customerPhone">Телефон получателя.</param>
    /// <param name="deliveryAddress">Адрес доставки.</param>
    /// <param name="paymentMethod">Способ оплаты.</param>
    /// <param name="comment">Комментарий к заказу.</param>
    /// <param name="clearCart">Действие, очищающее корзину; вызывается после успешного сохранения заказа.</param>
    /// <param name="decreaseStock">Списание товара со склада: (идентификатор товара, количество) → успех.</param>
    /// <returns>
    /// ok = true и созданный заказ при успехе; иначе ok = false и текст ошибки.
    /// </returns>
    /// <remarks>
    /// Обе переданные функции должны работать с тем же экземпляром <c>AppDbContext</c>
    /// (в приложении это выполняется, так как сервисы зарегистрированы как Scoped),
    /// иначе списание со склада не попадёт в транзакцию.
    /// </remarks>
    public (bool ok, Order? order, string? error) Checkout(
        User user,
        List<CartItem> items,
        string customerName,
        string customerPhone,
        string deliveryAddress,
        string paymentMethod,
        string? comment,
        Action clearCart,
        Func<int, int, bool> decreaseStock)
    {
        if (items == null || items.Count == 0)
            return (false, null, "Корзина пуста");

        Order? order = null;

        using var transaction = _db.Database.BeginTransaction();

        try
        {
            // 1. Списываем товары со склада. Если хотя бы одного не хватает,
            //    исключение откатит уже выполненные списания.
            foreach (var item in items)
            {
                if (!decreaseStock(item.ProductId, item.Quantity))
                    throw new InvalidOperationException($"Товар «{item.Name}» закончился на складе");
            }

            // 2. Создаём заказ. Позиции хранят снимок названия и цены,
            //    поэтому история заказов не зависит от дальнейших правок каталога.
            order = new Order
            {
                UserId = user.Id,
                UserName = user.DisplayName,
                CreatedAt = DateTime.UtcNow,
                Status = "Новый",
                Total = items.Sum(i => i.Total),
                CustomerName = customerName.Trim(),
                CustomerPhone = customerPhone.Trim(),
                DeliveryAddress = deliveryAddress.Trim(),
                PaymentMethod = paymentMethod,
                Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
                TrackingCode = GenerateTrackingCode(),
                Items = items.Select(i => new OrderItem
                {
                    ProductId = i.ProductId,
                    ProductName = i.Name,
                    Price = i.Price,
                    Quantity = i.Quantity
                }).ToList()
            };

            _db.Orders.Add(order);
            _db.SaveChanges();

            transaction.Commit();
        }
        catch (Exception ex)
        {
            try
            {
                transaction.Rollback();
            }
            catch
            {
                // Откат мог не удаться (например, соединение уже разорвано).
                // Пользователю всё равно нужно показать исходную причину сбоя.
            }

            return (false, null, ex.Message);
        }

        // 3. Корзину очищаем только после успешной фиксации заказа:
        //    сбой очистки не должен отменять уже сохранённый заказ.
        try
        {
            clearCart();
        }
        catch
        {
            // Игнорируем: заказ в базе, корзину пользователь сможет очистить вручную.
        }

        return (true, order, null);
    }

    /// <summary>
    /// Генерирует код отслеживания из 8 символов.
    /// </summary>
    /// <remarks>
    /// Из алфавита исключены похожие символы (I, O, 0, 1), чтобы код было
    /// удобно диктовать и вводить вручную.
    /// </remarks>
    private static string GenerateTrackingCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable
            .Range(0, 8)
            .Select(_ => chars[Random.Shared.Next(chars.Length)])
            .ToArray());
    }
}