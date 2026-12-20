namespace MiniMarket.Models;

/// <summary>
/// Товар каталога.
/// </summary>
public class Product
{
    /// <summary>Остаток, ниже которого товар считается «последним» и продаётся со скидкой.</summary>
    public const int DiscountStockThreshold = 3;

    /// <summary>Доля цены, которую платит покупатель при распродаже остатка.</summary>
    public const decimal DiscountRate = 0.7m;

    public int Id { get; set; }

    /// <summary>Название товара.</summary>
    public string Name { get; set; } = "";

    /// <summary>Описание товара.</summary>
    public string Description { get; set; } = "";

    /// <summary>Базовая цена без скидки.</summary>
    public decimal Price { get; set; }

    /// <summary>Категория для фильтра каталога.</summary>
    public string Category { get; set; } = "Прочее";

    /// <summary>Остаток на складе.</summary>
    public int Stock { get; set; }

    /// <summary>Ссылка на изображение (внешняя или из wwwroot).</summary>
    public string? ImageUrl { get; set; }

    // Вычисляемые свойства: сеттера нет, поэтому EF Core не создаёт для них колонок.
    // Значения считаются в памяти, использовать их в LINQ-запросах к БД нельзя.

    /// <summary>
    /// Признак распродажи остатка: товар есть в наличии, но его осталось мало.
    /// </summary>
    public bool IsDiscounted => Stock > 0 && Stock < DiscountStockThreshold;

    /// <summary>Цена с учётом скидки на остаток.</summary>
    public decimal EffectivePrice => IsDiscounted ? Math.Round(Price * DiscountRate, 2) : Price;

    /// <summary>Размер скидки в рублях.</summary>
    public decimal DiscountAmount => Price - EffectivePrice;

    /// <summary>Размер скидки в процентах — для подписей в интерфейсе.</summary>
    /// <remarks>
    /// Считается из <see cref="DiscountRate"/>, чтобы текст на странице
    /// не разошёлся с фактическим расчётом цены.
    /// </remarks>
    public static int DiscountPercentValue => (int)Math.Round((1 - DiscountRate) * 100);

    /// <summary>Размер скидки в процентах для этого товара (0, если скидки нет).</summary>
    public int DiscountPercent => IsDiscounted ? DiscountPercentValue : 0;

    /// <summary>Отзывы на товар.</summary>
    public List<Review> Reviews { get; set; } = new();

    /// <summary>Лайки товара.</summary>
    public List<Like> Likes { get; set; } = new();
}