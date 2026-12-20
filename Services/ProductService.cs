using Microsoft.EntityFrameworkCore;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Каталог товаров: чтение, поиск, сортировка, пагинация и работа со складом.
/// </summary>
/// <remarks>
/// Все методы, изменяющие данные, сохраняют изменения сразу (<c>SaveChanges</c>)
/// и возвращают признак успеха. Методы чтения возвращают либо готовые объекты,
/// либо null / пустой список, если ничего не найдено.
/// </remarks>
public class ProductService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис каталога.</summary>
    /// <param name="db">Контекст базы данных.</param>
    public ProductService(AppDbContext db) => _db = db;

    // ─────────────────────────── Чтение ───────────────────────────

    /// <summary>
    /// Возвращает все товары, отсортированные по рейтингу.
    /// </summary>
    /// <returns>Список товаров от наиболее популярного к наименее популярному.</returns>
    /// <remarks>
    /// Рейтинг считается в памяти (<see cref="CalculateRating"/>): его формула
    /// не переводится в SQL, поэтому товары сначала загружаются целиком вместе
    /// с отзывами и лайками. Для учебного каталога это допустимо.
    /// </remarks>
    public List<Product> GetAll()
    {
        var products = _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .ToList();

        return products.OrderByDescending(CalculateRating).ToList();
    }

    /// <summary>
    /// Возвращает товары выбранной категории, отсортированные по рейтингу.
    /// </summary>
    /// <param name="category">Категория; null или пустая строка — вернуть все товары.</param>
    /// <returns>Список товаров от наиболее популярного к наименее популярному.</returns>
    public List<Product> GetByCategory(string? category)
    {
        var query = _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(p => p.Category == category);

        return query.ToList().OrderByDescending(CalculateRating).ToList();
    }

    /// <summary>
    /// Возвращает товар вместе с отзывами и лайками.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <returns>Товар или null, если товар не найден.</returns>
    /// <remarks>
    /// Используется на странице товара, где нужны связанные данные.
    /// Там, где достаточно цены и остатка (корзина, оформление заказа),
    /// следует применять <see cref="GetBasic"/> — он не тянет лишние запросы.
    /// </remarks>
    public Product? GetById(int id) =>
        _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// Возвращает товар без связанных отзывов и лайков.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <returns>Товар или null, если товар не найден.</returns>
    public Product? GetBasic(int id) =>
        _db.Products.FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// Возвращает товары по списку идентификаторов вместе с отзывами и лайками.
    /// </summary>
    /// <param name="ids">Идентификаторы товаров.</param>
    /// <returns>
    /// Список товаров в том же порядке, в котором переданы идентификаторы;
    /// несуществующие идентификаторы пропускаются. Пустой список, если ничего не найдено.
    /// </returns>
    /// <remarks>
    /// Один запрос вместо запроса на каждый товар. Сохранение порядка важно
    /// для списка сравнения: товары выводятся в том порядке, в котором добавлялись.
    /// </remarks>
    public List<Product> GetByIds(IEnumerable<int> ids)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return new List<Product>();

        var products = _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .Where(p => idList.Contains(p.Id))
            .ToDictionary(p => p.Id);

        return idList
            .Where(products.ContainsKey)
            .Select(id => products[id])
            .ToList();
    }

    /// <summary>
    /// Возвращает список уникальных категорий.
    /// </summary>
    /// <returns>Категории по алфавиту.</returns>
    public List<string> GetAllCategories() =>
        _db.Products
            .Select(p => p.Category)
            .Distinct()
            .OrderBy(c => c)
            .ToList();

    /// <summary>
    /// Возвращает одну страницу каталога с учётом фильтра, поиска и сортировки.
    /// </summary>
    /// <param name="category">Категория или null — без фильтра.</param>
    /// <param name="search">Строка поиска по названию и описанию или null.</param>
    /// <param name="sortOrder">Код сортировки: price_asc, price_desc, name_asc, name_desc;
    /// любое другое значение — сортировка по рейтингу.</param>
    /// <param name="page">Номер страницы, начиная с 1. Значение меньше 1 приводится к 1.</param>
    /// <param name="pageSize">Количество товаров на странице. Значение меньше 1 приводится к 1.</param>
    /// <returns>
    /// Товары запрошенной страницы и общее число товаров, подходящих под фильтр.
    /// </returns>
    /// <remarks>
    /// Поиск и сортировка выполняются в памяти: SQLite сравнивает строки посимвольно
    /// и не умеет регистронезависимый поиск по кириллице (встроенная коллация NOCASE
    /// приводит регистр только латинских букв). Поэтому после фильтра по категории
    /// товары выгружаются и обрабатываются средствами .NET.
    /// </remarks>
    public (List<Product> Products, int TotalCount) GetPagedProducts(
        string? category, string? search, string? sortOrder, int page, int pageSize)
    {
        // Защита от некорректных значений: отрицательный пропуск дал бы неверную выборку.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .AsQueryable();

        // Фильтр по категории выполняется в базе — для него есть индекс.
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(p => p.Category == category);

        var products = query.ToList();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            products = products
                .Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                         || p.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        products = sortOrder switch
        {
            "price_asc" => products.OrderBy(p => p.EffectivePrice).ToList(),
            "price_desc" => products.OrderByDescending(p => p.EffectivePrice).ToList(),
            "name_asc" => products.OrderBy(p => p.Name).ToList(),
            "name_desc" => products.OrderByDescending(p => p.Name).ToList(),
            _ => products.OrderByDescending(CalculateRating).ToList()
        };

        int totalCount = products.Count;

        var pageItems = products
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return (pageItems, totalCount);
    }

    // ─────────────────────── Изменение каталога ───────────────────────

    /// <summary>
    /// Добавляет товар в каталог.
    /// </summary>
    /// <param name="name">Название товара.</param>
    /// <param name="description">Описание товара.</param>
    /// <param name="price">Базовая цена без скидки.</param>
    /// <param name="category">Категория; пустое значение заменяется на «Прочее».</param>
    /// <param name="stock">Остаток на складе; отрицательное значение приводится к 0.</param>
    /// <param name="imageUrl">Адрес изображения или null, если изображения нет.</param>
    /// <returns>Созданный товар с присвоенным идентификатором.</returns>
    public Product Create(string name, string description, decimal price, string? category, int stock, string? imageUrl)
    {
        var product = new Product
        {
            Name = name?.Trim() ?? "",
            Description = description?.Trim() ?? "",
            Price = price,
            Category = string.IsNullOrWhiteSpace(category) ? "Прочее" : category.Trim(),
            Stock = stock < 0 ? 0 : stock,
            ImageUrl = imageUrl
        };

        _db.Products.Add(product);
        _db.SaveChanges();
        return product;
    }

    /// <summary>
    /// Обновляет данные товара. Остаток на складе меняется отдельно —
    /// методами <see cref="SetStock"/> и <see cref="AdjustStock"/>.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <param name="name">Новое название товара.</param>
    /// <param name="description">Новое описание товара.</param>
    /// <param name="price">Новая базовая цена без скидки.</param>
    /// <param name="category">Новая категория; пустое значение заменяется на «Прочее».</param>
    /// <param name="imageUrl">Новое изображение; null — оставить прежнее.</param>
    /// <returns>false, если товар не найден.</returns>
    public bool Update(int id, string name, string description, decimal price, string? category, string? imageUrl)
    {
        var product = _db.Products.Find(id);
        if (product == null)
            return false;

        product.Name = name?.Trim() ?? "";
        product.Description = description?.Trim() ?? "";
        product.Price = price;
        product.Category = string.IsNullOrWhiteSpace(category) ? "Прочее" : category.Trim();

        // Картинка обновляется только при загрузке новой.
        if (imageUrl != null)
            product.ImageUrl = imageUrl;

        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Удаляет товар вместе со связанными данными.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <returns>false, если товар не найден.</returns>
    /// <remarks>
    /// Отзывы и лайки загружаются вместе с товаром и удаляются EF Core, так как
    /// проверка внешних ключей в SQLite может быть отключена и каскад на стороне
    /// базы данных тогда не сработает. Корзины, сравнение и лист ожидания ссылаются
    /// на товар без внешнего ключа, поэтому чистятся вручную: иначе в них останутся
    /// «мёртвые» ссылки, из-за которых в сравнении будет занят лимит, а гость
    /// не сможет оформить заказ.
    /// </remarks>
    public bool Delete(int id)
    {
        var product = _db.Products
            .Include(p => p.Reviews)
            .Include(p => p.Likes)
            .FirstOrDefault(p => p.Id == id);

        if (product == null)
            return false;

        _db.UserCartItems.RemoveRange(_db.UserCartItems.Where(x => x.ProductId == id));
        _db.UserCompareItems.RemoveRange(_db.UserCompareItems.Where(x => x.ProductId == id));
        _db.Waitlist.RemoveRange(_db.Waitlist.Where(x => x.ProductId == id));

        _db.Products.Remove(product);
        _db.SaveChanges();
        return true;
    }

    // ─────────────────────────── Склад ───────────────────────────

    /// <summary>
    /// Списывает указанное количество товара со склада.
    /// </summary>
    /// <param name="productId">Идентификатор товара.</param>
    /// <param name="qty">Сколько единиц списать; значение не больше нуля отклоняется.</param>
    /// <returns>false, если товар не найден или на складе недостаточно единиц.</returns>
    public bool DecreaseStock(int productId, int qty)
    {
        if (qty <= 0)
            return false;

        var product = _db.Products.Find(productId);
        if (product == null || product.Stock < qty)
            return false;

        product.Stock -= qty;
        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Устанавливает точный остаток товара на складе.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <param name="newStock">Новый остаток; отрицательное значение приводится к 0.</param>
    /// <returns>false, если товар не найден.</returns>
    public bool SetStock(int id, int newStock)
    {
        var product = _db.Products.Find(id);
        if (product == null)
            return false;

        product.Stock = newStock < 0 ? 0 : newStock;
        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Изменяет остаток товара на указанную величину.
    /// </summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <param name="delta">Прибавка (может быть отрицательной).</param>
    /// <returns>false, если товар не найден.</returns>
    /// <remarks>
    /// Остаток не уходит ниже нуля: это важно при возврате товара на склад,
    /// когда часть единиц уже успела быть продана другим покупателям.
    /// </remarks>
    public bool AdjustStock(int id, int delta)
    {
        var product = _db.Products.Find(id);
        if (product == null)
            return false;

        product.Stock = Math.Max(0, product.Stock + delta);
        _db.SaveChanges();
        return true;
    }

    // ─────────────────────────── Рейтинг ───────────────────────────

    /// <summary>
    /// Считает рейтинг товара для сортировки каталога.
    /// </summary>
    /// <param name="product">Товар с загруженными отзывами и лайками.</param>
    /// <returns>Число, по которому товары сравниваются между собой.</returns>
    /// <remarks>
    /// Лайк весит 1 балл, отзыв — 2 балла, средняя оценка добавляется как дробная часть.
    /// Формула условная: она нужна, чтобы в начале списка оказывались товары,
    /// которыми покупатели чаще интересуются.
    /// </remarks>
    private static double CalculateRating(Product product)
    {
        int likes = product.Likes?.Count ?? 0;
        bool hasReviews = product.Reviews != null && product.Reviews.Count > 0;

        int reviewsCount = hasReviews ? product.Reviews!.Count : 0;
        double averageStars = hasReviews ? product.Reviews!.Average(r => r.Rating) : 0;

        return likes + reviewsCount * 2 + averageStars;
    }
}