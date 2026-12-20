using Microsoft.AspNetCore.Mvc;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Корзина покупателя.
/// <para>
/// Работает и для гостя (корзина в сессии), и для авторизованного пользователя
/// (корзина в базе данных) — разницу скрывает <see cref="CartService"/>.
/// Действия изменения вызываются со страницы по AJAX и возвращают JSON.
/// </para>
/// </summary>
public class CartController : Controller
{
    private readonly CartService _cart;
    private readonly ProductService _products;

    /// <summary>Создаёт контроллер корзины.</summary>
    public CartController(CartService cart, ProductService products)
    {
        _cart = cart;
        _products = products;
    }

    /// <summary>Страница корзины.</summary>
    [HttpGet]
    public IActionResult Index() => View(_cart.GetItems());

    /// <summary>
    /// Добавляет товар в корзину.
    /// </summary>
    /// <param name="productId">Идентификатор товара.</param>
    /// <param name="qty">Сколько единиц добавить.</param>
    /// <returns>JSON с признаком успеха, текстом ошибки и новыми итогами корзины.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Add(int productId, int qty = 1)
    {
        // GetBasic вместо GetById: отзывы и лайки здесь не нужны,
        // а GetById тянет их дополнительными запросами.
        var product = _products.GetBasic(productId);
        if (product == null)
            return CartState(false, "Товар не найден");

        var (ok, error) = _cart.Add(product, qty);
        return CartState(ok, error);
    }

    /// <summary>
    /// Удаляет товар из корзины.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Remove(int productId)
    {
        _cart.Remove(productId);
        return CartState(true);
    }

    /// <summary>
    /// Устанавливает точное количество единиц товара в корзине.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult UpdateQuantity(int productId, int qty)
    {
        var product = _products.GetBasic(productId);
        if (product == null)
            return CartState(false, "Товар не найден");

        var (ok, error) = _cart.SetQuantity(productId, qty, product);
        if (!ok)
            return CartState(false, error);

        // GetItems вызывается один раз: Count() и Total() сделали бы это дважды.
        var items = _cart.GetItems();
        var item = items.FirstOrDefault(i => i.ProductId == productId);
        var total = items.Sum(i => i.Total);

        return Json(new
        {
            ok = true,
            count = items.Sum(i => i.Quantity),
            total,
            itemTotalFormatted = (item?.Total ?? 0).ToString("N0") + " ₽",
            totalFormatted = total.ToString("N0") + " ₽"
        });
    }

    /// <summary>
    /// Возвращает текущее содержимое корзины (используется при загрузке страницы).
    /// </summary>
    [HttpGet]
    public IActionResult GetCart()
    {
        var items = _cart.GetItems();
        return Json(new
        {
            count = items.Sum(i => i.Quantity),
            total = items.Sum(i => i.Total),
            items
        });
    }

    /// <summary>
    /// Формирует JSON-ответ с текущими итогами корзины.
    /// </summary>
    /// <param name="ok">Успешно ли выполнена операция.</param>
    /// <param name="error">Текст ошибки, если операция не удалась.</param>
    private IActionResult CartState(bool ok, string? error = null)
    {
        var items = _cart.GetItems();

        return Json(new
        {
            ok,
            error,
            count = items.Sum(i => i.Quantity),
            total = items.Sum(i => i.Total)
        });
    }
}