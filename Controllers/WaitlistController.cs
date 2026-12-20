using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Лист ожидания: подписка на поступление товара, которого сейчас нет в наличии.
/// </summary>
[Authorize]
public class WaitlistController : Controller
{
    private readonly WaitlistService _waitlist;
    private readonly ProductService _products;

    /// <summary>Создаёт контроллер листа ожидания.</summary>
    public WaitlistController(WaitlistService waitlist, ProductService products)
    {
        _waitlist = waitlist;
        _products = products;
    }

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>Товары, поступления которых ждёт пользователь.</summary>
    [HttpGet]
    public IActionResult Index()
    {
        var productIds = _waitlist
            .GetForUser(CurrentUserId())
            .Select(e => e.ProductId)
            .ToList();

        // Один запрос на весь список вместо отдельного запроса на каждый товар.
        return View(_products.GetByIds(productIds));
    }

    /// <summary>
    /// Подписывает на поступление товара или отменяет подписку.
    /// </summary>
    /// <returns>JSON: ok — успех, subscribed — состояние подписки, error — причина отказа.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Toggle(int productId)
    {
        // GetBasic вместо GetById: отзывы и лайки здесь не нужны.
        var product = _products.GetBasic(productId);
        if (product == null)
            return Json(new { ok = false, subscribed = false, error = "Товар не найден" });

        // Ждать имеет смысл только то, чего нет в наличии.
        if (product.Stock > 0)
            return Json(new { ok = false, subscribed = false, error = "Товар есть в наличии" });

        var userId = CurrentUserId();
        bool subscribed;

        if (_waitlist.Contains(userId, productId))
        {
            _waitlist.Unsubscribe(userId, productId);
            subscribed = false;
        }
        else
        {
            _waitlist.Subscribe(userId, productId);
            subscribed = true;
        }

        return Json(new { ok = true, subscribed });
    }
}