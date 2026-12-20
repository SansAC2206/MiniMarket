namespace MiniMarket.Models;

/// <summary>
/// Позиция корзины авторизованного пользователя (в отличие от гостевой корзины в сессии).
/// Один товар — одна запись на пользователя (уникальный индекс в AppDbContext).
/// </summary>
public class UserCartItem
{
    public int Id { get; set; }

    /// <summary>Владелец корзины.</summary>
    public int UserId { get; set; }

    /// <summary>Товар.</summary>
    public int ProductId { get; set; }

    /// <summary>Количество единиц.</summary>
    public int Quantity { get; set; }
}