namespace MiniMarket.Models;

/// <summary>
/// Заказ покупателя.
/// </summary>
public class Order
{
    public int Id { get; set; }

    /// <summary>Идентификатор покупателя (без внешнего ключа: заказ живёт после удаления пользователя).</summary>
    public int UserId { get; set; }

    /// <summary>Логин покупателя на момент заказа.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Дата оформления (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Текущий статус заказа; набор значений задаётся в OrderService.</summary>
    public string Status { get; set; } = OrderStatuses.New;

    /// <summary>Итоговая сумма заказа.</summary>
    public decimal Total { get; set; }

    /// <summary>Позиции заказа.</summary>
    public List<OrderItem> Items { get; set; } = new();

    /// <summary>Имя получателя.</summary>
    public string CustomerName { get; set; } = "";

    /// <summary>Телефон получателя.</summary>
    public string CustomerPhone { get; set; } = "";

    /// <summary>Адрес доставки.</summary>
    public string DeliveryAddress { get; set; } = "";

    /// <summary>Выбранный способ оплаты.</summary>
    public string PaymentMethod { get; set; } = "";

    /// <summary>Комментарий покупателя к заказу.</summary>
    public string? Comment { get; set; }

    /// <summary>Код отслеживания для страницы «Отследить заказ».</summary>
    public string TrackingCode { get; set; } = "";
}