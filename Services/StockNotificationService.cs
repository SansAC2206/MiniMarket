using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Рассылает уведомления о переходах остатка товара: появление в наличии,
/// снижение до последних штук и полное отсутствие на складе.
/// </summary>
/// <remarks>
/// Логика вынесена в отдельный сервис, потому что остаток меняется в двух местах:
/// при правке товара сотрудником (ProductsController) и при оформлении,
/// отмене или возврате заказа (OrdersController).
/// </remarks>
public class StockNotificationService
{
    private readonly WaitlistService _waitlist;
    private readonly NotificationService _notifications;
    private readonly UserService _users;

    /// <summary>Создаёт сервис уведомлений об остатках.</summary>
    public StockNotificationService(
        WaitlistService waitlist,
        NotificationService notifications,
        UserService users)
    {
        _waitlist = waitlist;
        _notifications = notifications;
        _users = users;
    }

    /// <summary>
    /// Сравнивает остаток до и после изменения и рассылает нужные уведомления.
    /// </summary>
    /// <param name="productId">Товар.</param>
    /// <param name="stockBefore">Остаток до изменения.</param>
    /// <param name="stockAfter">Остаток после изменения.</param>
    /// <param name="productName">Название товара для текста уведомления.</param>
    public void NotifyTransitions(int productId, int stockBefore, int stockAfter, string productName)
    {
        if (stockBefore == stockAfter)
            return;

        // Товар снова появился: сообщаем всем, кто его ждал.
        if (stockBefore == 0 && stockAfter > 0)
        {
            _notifications.AddToMany(
                _waitlist.GetWaiterIds(productId),
                $"«{productName}» снова в наличии! Не забудьте купить.",
                $"/Home/Details/{productId}",
                NotificationTypes.Success);
        }

        // Остаток опустился ниже порога распродажи: предупреждаем сотрудников.
        if (stockBefore >= Product.DiscountStockThreshold
            && stockAfter < Product.DiscountStockThreshold
            && stockAfter > 0)
        {
            _notifications.AddToMany(
                StaffIds(),
                $"«{productName}» — остаток {stockAfter} шт. Скоро закончится.",
                $"/Products/Edit/{productId}",
                NotificationTypes.Warning);
        }

        // Товар закончился.
        if (stockBefore > 0 && stockAfter == 0)
        {
            _notifications.AddToMany(
                StaffIds(),
                $"«{productName}» закончился на складе",
                $"/Products/Edit/{productId}",
                NotificationTypes.Warning);
        }
    }

    /// <summary>Сотрудники, которым адресованы служебные уведомления.</summary>
    private IEnumerable<int> StaffIds() =>
        _users.GetModsAndAdmins().Select(u => u.Id);
}