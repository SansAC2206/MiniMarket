namespace MiniMarket.Models;

/// <summary>
/// Позиция списка сравнения авторизованного пользователя.
/// Один товар — одна запись на пользователя (уникальный индекс в AppDbContext).
/// </summary>
public class UserCompareItem
{
    public int Id { get; set; }

    /// <summary>Владелец списка.</summary>
    public int UserId { get; set; }

    /// <summary>Товар.</summary>
    public int ProductId { get; set; }
}