namespace MiniMarket.Models;

/// <summary>
/// Позиция заказа — снимок товара на момент оформления.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }

    /// <summary>Идентификатор заказа, к которому относится позиция.</summary>
    public int OrderId { get; set; }

    /// <summary>
    /// Идентификатор товара. Внешним ключом не является: позиция хранит собственные
    /// название и цену, поэтому история заказов не ломается после удаления товара.
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>Название товара на момент заказа.</summary>
    public string ProductName { get; set; } = "";

    /// <summary>Цена за единицу на момент заказа.</summary>
    public decimal Price { get; set; }

    /// <summary>Количество единиц.</summary>
    public int Quantity { get; set; }

    /// <summary>Стоимость позиции (вычисляется в памяти, в БД не хранится).</summary>
    public decimal Total => Price * Quantity;
}