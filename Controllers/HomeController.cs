using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;

namespace MiniMarket.Controllers;

/// <summary>
/// Каталог товаров: список с фильтрами и страница отдельного товара.
/// </summary>
public class HomeController : Controller
{
    /// <summary>Число товаров на странице каталога.</summary>
    private const int PageSize = 6;

    private readonly ProductService _products;
    private readonly LikeService _likes;
    private readonly ReviewService _reviews;
    private readonly UserService _users;
    private readonly CompareService _compare;
    private readonly WaitlistService _waitlist;
    private readonly OrderService _orders;

    /// <summary>Создаёт контроллер каталога.</summary>
    public HomeController(
        ProductService products,
        LikeService likes,
        ReviewService reviews,
        UserService users,
        CompareService compare,
        WaitlistService waitlist,
        OrderService orders)
    {
        _products = products;
        _likes = likes;
        _reviews = reviews;
        _users = users;
        _compare = compare;
        _waitlist = waitlist;
        _orders = orders;
    }

    /// <summary>Идентификатор авторизованного пользователя или null для гостя.</summary>
    private int? CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>
    /// Каталог: фильтр по категории, поиск, сортировка и постраничный вывод.
    /// </summary>
    [HttpGet]
    public IActionResult Index(string? category, string? search, string? sortOrder, int page = 1)
    {
        if (page < 1)
            page = 1;

        var (products, totalCount) = _products.GetPagedProducts(category, search, sortOrder, page, PageSize);

        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));

        // Запрошена страница за пределами списка — показываем последнюю существующую.
        // Это случается, когда фильтр сузил выдачу, а номер страницы остался прежним.
        if (page > totalPages)
        {
            page = totalPages;
            (products, totalCount) = _products.GetPagedProducts(category, search, sortOrder, page, PageSize);
        }

        var userId = CurrentUserId();
        var productIds = products.Select(p => p.Id).ToList();

        // Лайки собираются двумя запросами на всю страницу,
        // а не двумя запросами на каждый товар.
        var likeCounts = _likes.CountsFor(productIds);
        var likedIds = userId.HasValue
            ? _likes.LikedBy(productIds, userId.Value)
            : new HashSet<int>();

        var vm = new ProductListViewModel
        {
            Categories = _products.GetAllCategories(),
            SelectedCategory = category,
            SearchString = search,
            SortOrder = sortOrder,
            CurrentPage = page,
            TotalPages = totalPages,
            Products = products.Select(p => new ProductCardViewModel
            {
                Product = p,
                LikesCount = likeCounts.GetValueOrDefault(p.Id),
                Liked = likedIds.Contains(p.Id)
            }).ToList()
        };

        var compareIds = _compare.GetIds();
        vm.CompareIds = compareIds;
        vm.CompareCategory = compareIds.Count > 0
            ? _products.GetBasic(compareIds[0])?.Category
            : null;
        vm.WaitlistIds = GetWaitlistIds(userId);

        return View(vm);
    }

    /// <summary>
    /// Страница товара: описание, отзывы и признаки доступных действий.
    /// </summary>
    [HttpGet]
    public IActionResult Details(int id)
    {
        var product = _products.GetById(id);
        if (product == null)
            return NotFound();

        // Отзывы и идентификатор пользователя нужны несколько раз ниже,
        // поэтому читаем их в переменные до создания модели:
        // внутри инициализатора модели на неё саму (vm) ссылаться нельзя.
        var reviews = _reviews.GetForProduct(id);
        var userId = CurrentUserId();

        var vm = new ProductDetailsViewModel
        {
            Product = product,
            Reviews = reviews,
            LikesCount = _likes.Count(id),
            Liked = userId.HasValue && _likes.IsLiked(id, userId.Value),
            // Отвечать на отзывы могут только сотрудники магазина.
            CanReply = User.IsInRole(RoleNames.Moderator) || User.IsInRole(RoleNames.Admin),
            CurrentUser = userId.HasValue ? _users.FindById(userId.Value) : null,
            // Отзыв можно оставить только на полученный заказ с этим товаром.
            CanReview = userId.HasValue && _orders.HasPurchased(userId.Value, id),
            // Признак «уже оставил отзыв» считается по идентификатору пользователя:
            // сравнение по отображаемому имени давало ложные срабатывания.
            HasReviewed = userId.HasValue && reviews.Any(r => r.UserId == userId.Value),
            CompareIds = _compare.GetIds(),
            WaitlistIds = GetWaitlistIds(userId)
        };

        var compareIds = _compare.GetIds();
        vm.CompareIds = compareIds;
        vm.CompareCategory = compareIds.Count > 0
            ? _products.GetBasic(compareIds[0])?.Category
            : null;
        return View(vm);
    }

    /// <summary>
    /// Идентификаторы товаров в листе ожидания пользователя (для гостя — пустой список).
    /// </summary>
    private List<int> GetWaitlistIds(int? userId) =>
        userId.HasValue
            ? _waitlist.GetForUser(userId.Value).Select(e => e.ProductId).ToList()
            : new List<int>();
}