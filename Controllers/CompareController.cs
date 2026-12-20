using Microsoft.AspNetCore.Mvc;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Список сравнения товаров (не более <see cref="CompareService.MaxItems"/> позиций).
/// </summary>
public class CompareController : Controller
{
    private readonly CompareService _compare;
    private readonly ProductService _products;

    /// <summary>Создаёт контроллер сравнения.</summary>
    public CompareController(CompareService compare, ProductService products)
    {
        _compare = compare;
        _products = products;
    }

    /// <summary>Страница сравнения выбранных товаров.</summary>
    [HttpGet]
    public IActionResult Index()
    {
        // Один запрос на весь список вместо отдельного запроса на каждый товар.
        var products = _products.GetByIds(_compare.GetIds());
        return View(products);
    }

    /// <summary>
    /// Добавляет товар в сравнение или убирает его, если он уже добавлен.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Toggle(int productId)
    {
        var (ok, added, error) = _compare.Toggle(productId);
        return Json(new { ok, added, error, count = _compare.Count() });
    }

    /// <summary>Очищает список сравнения.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        _compare.Clear();
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Возвращает число товаров в списке сравнения (для значка в шапке).</summary>
    [HttpGet]
    public IActionResult Count() => Json(new { count = _compare.Count() });

    /// <summary>
    /// Убирает один товар из списка сравнения и возвращает на страницу сравнения.
    /// </summary>
    /// <remarks>
    /// В отличие от <see cref="Toggle"/> (он вызывается по AJAX и возвращает JSON),
    /// это действие работает как обычная форма и перерисовывает страницу.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Remove(int productId)
    {
        _compare.Toggle(productId);
        return RedirectToAction(nameof(Index));
    }
}