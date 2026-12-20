using MiniMarket.Models;

namespace MiniMarket.ViewModels;

/// <summary>Карточка товара в каталоге.</summary>
public class ProductCardViewModel
{
    /// <summary>Товар.</summary>
    public Product Product { get; set; } = null!;

    /// <summary>Число лайков у товара.</summary>
    public int LikesCount { get; set; }

    /// <summary>Поставил ли лайк текущий пользователь.</summary>
    public bool Liked { get; set; }
}

/// <summary>Страница каталога: товары, фильтры и данные постраничного вывода.</summary>
public class ProductListViewModel
{
    /// <summary>Товары текущей страницы.</summary>
    public List<ProductCardViewModel> Products { get; set; } = new();

    /// <summary>Все доступные категории.</summary>
    public List<string> Categories { get; set; } = new();

    /// <summary>Выбранная категория или null, если фильтр не задан.</summary>
    public string? SelectedCategory { get; set; }

    /// <summary>Строка поиска.</summary>
    public string? SearchString { get; set; }

    /// <summary>Код выбранной сортировки.</summary>
    public string? SortOrder { get; set; }

    /// <summary>Номер текущей страницы, начиная с 1.</summary>
    public int CurrentPage { get; set; }

    /// <summary>Общее число страниц (не меньше 1).</summary>
    public int TotalPages { get; set; }

    /// <summary>Идентификаторы товаров в списке сравнения — для подсветки кнопок.</summary>
    public List<int> CompareIds { get; set; } = new();

    /// <summary>
    /// Категория товаров, уже находящихся в списке сравнения,
    /// или null, если список пуст.
    /// </summary>
    /// <remarks>
    /// Нужна представлению, чтобы сделать кнопку «Сравнить» неактивной
    /// для товаров другой категории: сравнить их всё равно не получится.
    /// </remarks>
    public string? CompareCategory { get; set; }

    /// <summary>Идентификаторы товаров в листе ожидания пользователя.</summary>
    public List<int> WaitlistIds { get; set; } = new();
}

/// <summary>Страница отдельного товара.</summary>
public class ProductDetailsViewModel
{
    /// <summary>Товар.</summary>
    public Product Product { get; set; } = null!;

    /// <summary>Отзывы на товар.</summary>
    public List<Review> Reviews { get; set; } = new();

    /// <summary>Число лайков.</summary>
    public int LikesCount { get; set; }

    /// <summary>Поставил ли лайк текущий пользователь.</summary>
    public bool Liked { get; set; }

    /// <summary>Может ли текущий пользователь отвечать на отзывы (сотрудник магазина).</summary>
    public bool CanReply { get; set; }

    /// <summary>Текущий пользователь или null для гостя.</summary>
    public User? CurrentUser { get; set; }

    /// <summary>Может ли текущий пользователь оставить отзыв (товар был куплен).</summary>
    public bool CanReview { get; set; }

    /// <summary>Уже оставил ли текущий пользователь отзыв на этот товар.</summary>
    /// <remarks>
    /// Считается по идентификатору пользователя: сравнение по отображаемому имени
    /// давало ложные срабатывания, если у двух покупателей совпадало имя.
    /// </remarks>
    public bool HasReviewed { get; set; }

    /// <summary>Идентификаторы товаров в списке сравнения.</summary>
    public List<int> CompareIds { get; set; } = new();

    /// <summary>
    /// Категория товаров, уже находящихся в списке сравнения,
    /// или null, если список пуст.
    /// </summary>
    /// <remarks>
    /// Нужна представлению, чтобы сделать кнопку «Сравнить» неактивной
    /// для товаров другой категории: сравнить их всё равно не получится.
    /// </remarks>
    public string? CompareCategory { get; set; }

    /// <summary>Идентификаторы товаров в листе ожидания пользователя.</summary>
    public List<int> WaitlistIds { get; set; } = new();
}