using MiniMarket.Models;
using System.ComponentModel.DataAnnotations;

namespace MiniMarket.ViewModels;

/// <summary>Данные формы создания и правки товара.</summary>
public class ProductFormViewModel
{
    /// <summary>Идентификатор товара: null при создании, задан при правке.</summary>
    public int? Id { get; set; }

    /// <summary>Название товара.</summary>
    [Required(ErrorMessage = "Укажите название")]
    [StringLength(200, ErrorMessage = "Название не длиннее 200 символов")]
    [Display(Name = "Название")]
    public string Name { get; set; } = "";

    /// <summary>Описание товара.</summary>
    [Required(ErrorMessage = "Укажите описание")]
    [StringLength(2000, ErrorMessage = "Описание не длиннее 2000 символов")]
    [Display(Name = "Описание")]
    public string Description { get; set; } = "";

    /// <summary>Базовая цена без скидки.</summary>
    [Required(ErrorMessage = "Укажите цену")]
    [Range(0.01, 1_000_000, ErrorMessage = "Цена должна быть от 0,01 до 1 000 000 ₽")]
    [Display(Name = "Цена, ₽")]
    public decimal Price { get; set; }

    /// <summary>Категория товара.</summary>
    [Required(ErrorMessage = "Укажите категорию")]
    [StringLength(50)]
    [Display(Name = "Категория")]
    public string Category { get; set; } = "";

    /// <summary>Остаток на складе.</summary>
    [Range(0, 100_000, ErrorMessage = "Остаток не может быть отрицательным")]
    [Display(Name = "Остаток на складе")]
    public int Stock { get; set; }

    /// <summary>
    /// Загружаемое изображение. Расширение и размер проверяются в контроллере:
    /// атрибутами валидации такие проверки не выразить.
    /// </summary>
    [Display(Name = "Фото товара")]
    public IFormFile? ImageFile { get; set; }

    /// <summary>Адрес текущего изображения (используется формой правки).</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Существующие категории — для подсказки при вводе.</summary>
    public List<string> AllCategories { get; set; } = new();
}

/// <summary>Данные быстрой правки остатка товара.</summary>
public class StockAdjustViewModel
{
    /// <summary>Товар, остаток которого меняется.</summary>
    public int ProductId { get; set; }

    /// <summary>Название товара — для подписи в форме.</summary>
    public string ProductName { get; set; } = "";

    /// <summary>Текущий остаток на момент открытия формы.</summary>
    public int CurrentStock { get; set; }

    /// <summary>Величина, на которую меняется остаток.</summary>
    [Display(Name = "Изменить на")]
    [Range(-100_000, 100_000, ErrorMessage = "Значение вне допустимого диапазона")]
    public int Delta { get; set; }
}

/// <summary>Страница управления каталогом: товары и фильтр по категории.</summary>
public class AdminProductsViewModel
{
    /// <summary>Товары выбранной категории (или все, если фильтр не задан).</summary>
    public List<Product> Products { get; set; } = new();

    /// <summary>Все доступные категории.</summary>
    public List<string> Categories { get; set; } = new();

    /// <summary>Выбранная категория или null, если фильтр не задан.</summary>
    public string? SelectedCategory { get; set; }
}