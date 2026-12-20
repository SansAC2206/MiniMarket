namespace MiniMarket.Models;

/// <summary>
/// Запись в листе ожидания: пользователь хочет узнать, когда товар снова появится.
/// Один товар — одна запись на пользователя (уникальный индекс в AppDbContext).
/// </summary>
public class WaitlistEntry
{
    public int Id { get; set; }

    /// <summary>Пользователь, ожидающий товар.</summary>
    public int UserId { get; set; }

    /// <summary>Ожидаемый товар.</summary>
    public int ProductId { get; set; }

    /// <summary>Дата подписки (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}