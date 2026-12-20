namespace MiniMarket.Models;

/// <summary>
/// Позиция корзины гостя. Хранится в сессии, а не в базе данных,
/// поэтому используется только сервисом CartService.
/// </summary>
public class CartItem
{
    /// <summary>Идентификатор товара.</summary>
    public int ProductId { get; set; }

    /// <summary>Название товара на момент добавления в корзину.</summary>
    public string Name { get; set; } = "";

    /// <summary>Цена за единицу.</summary>
    public decimal Price { get; set; }

    /// <summary>Количество единиц.</summary>
    public int Quantity { get; set; }

    /// <summary>Стоимость позиции.</summary>
    public decimal Total => Price * Quantity;
}