namespace MiniMarket.Models;

/// <summary>
/// Лайк товара пользователем. Один пользователь — один лайк на товар
/// (уникальный индекс задан в AppDbContext).
/// </summary>
public class Like
{
    public int Id { get; set; }

    /// <summary>Идентификатор товара.</summary>
    public int ProductId { get; set; }

    /// <summary>Товар, которому поставлен лайк.</summary>
    public Product? Product { get; set; }

    /// <summary>Идентификатор пользователя, поставившего лайк.</summary>
    public int UserId { get; set; }
}