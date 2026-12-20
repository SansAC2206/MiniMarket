namespace MiniMarket.Models;

/// <summary>
/// Отзыв покупателя на товар.
/// </summary>
public class Review
{
    public int Id { get; set; }

    /// <summary>Идентификатор товара.</summary>
    public int ProductId { get; set; }

    /// <summary>Товар, к которому относится отзыв.</summary>
    public Product? Product { get; set; }

    /// <summary>Идентификатор автора.</summary>
    public int UserId { get; set; }

    /// <summary>Логин автора на момент отзыва.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Оценка от 1 до 5.</summary>
    public int Rating { get; set; }

    /// <summary>Текст отзыва.</summary>
    public string Text { get; set; } = "";

    /// <summary>Дата создания (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Ответ магазина на отзыв.</summary>
    public string? Reply { get; set; }

    /// <summary>Кто ответил (логин сотрудника).</summary>
    public string? ReplyBy { get; set; }

    /// <summary>Когда был дан ответ (UTC).</summary>
    public DateTime? ReplyAt { get; set; }
}