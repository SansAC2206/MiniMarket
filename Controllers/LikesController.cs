using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Лайки товаров. Доступны только авторизованным пользователям.
/// </summary>
[Authorize]
public class LikesController : Controller
{
    private readonly LikeService _likes;
    private readonly ProductService _products;

    /// <summary>Создаёт контроллер лайков.</summary>
    public LikesController(LikeService likes, ProductService products)
    {
        _likes = likes;
        _products = products;
    }

    /// <summary>
    /// Ставит лайк товару или снимает его.
    /// </summary>
    /// <returns>JSON: liked — состояние лайка, count — новое число лайков.</returns>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Toggle(int productId)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        // Товар проверяем заранее: лайк к несуществующему товару либо нарушит
        // внешний ключ (ошибка 500), либо создаст «сироту» в базе.
        if (_products.GetBasic(productId) == null)
            return Json(new { ok = false, liked = false, count = 0, error = "Товар не найден" });

        var (liked, count) = _likes.Toggle(productId, userId);
        return Json(new { ok = true, liked, count });
    }
}