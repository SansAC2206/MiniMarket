using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Отзывы на товары: добавление покупателем, ответ и удаление сотрудником.
/// </summary>
public class ReviewsController : Controller
{
    private readonly ReviewService _reviews;
    private readonly UserService _users;
    private readonly ProductService _products;
    private readonly NotificationService _notifications;
    private readonly OrderService _orders;

    /// <summary>Создаёт контроллер отзывов.</summary>
    public ReviewsController(
        ReviewService reviews,
        UserService users,
        ProductService products,
        NotificationService notifications,
        OrderService orders)
    {
        _reviews = reviews;
        _users = users;
        _products = products;
        _notifications = notifications;
        _orders = orders;
    }

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>
    /// Добавляет отзыв на товар.
    /// </summary>
    /// <remarks>
    /// Отзыв может оставить только покупатель, получивший этот товар
    /// (заказ в статусе «Доставлен»), и только один раз на товар.
    /// Все отказы возвращают на страницу товара с текстом ошибки:
    /// так покупатель понимает, что именно ему нужно сделать.
    /// </remarks>
    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public IActionResult Add(int productId, int rating, string? text)
    {
        var product = _products.GetBasic(productId);
        if (product == null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(text))
        {
            TempData["ReviewError"] = "Введите текст отзыва.";
            return RedirectToAction("Details", "Home", new { id = productId });
        }

        // Оценка приходит из выпадающего списка, но полагаться на разметку нельзя:
        // запрос можно отправить и напрямую.
        if (rating is < 1 or > 5)
        {
            TempData["ReviewError"] = "Оценка должна быть от 1 до 5.";
            return RedirectToAction("Details", "Home", new { id = productId });
        }

        var user = _users.FindById(CurrentUserId());
        if (user == null)
            return Unauthorized();

        if (!_orders.HasPurchased(user.Id, productId))
        {
            TempData["ReviewError"] =
                "Оставлять отзывы могут только те, кто уже получил этот товар (статус «Доставлен»).";
            return RedirectToAction("Details", "Home", new { id = productId });
        }

        if (!_reviews.Add(productId, user, rating, text))
        {
            TempData["ReviewError"] = "Вы уже оставляли отзыв на этот товар.";
            return RedirectToAction("Details", "Home", new { id = productId });
        }

        _notifications.AddToMany(
            _users.GetModsAndAdmins().Select(u => u.Id),
            $"Новый отзыв на «{product.Name}» — нужно ответить",
            $"/Home/Details/{productId}",
            NotificationTypes.Warning);

        return RedirectToAction("Details", "Home", new { id = productId });
    }

    /// <summary>Отвечает на отзыв от имени магазина.</summary>
    [HttpPost, Authorize(Roles = RoleNames.Staff), ValidateAntiForgeryToken]
    public IActionResult Reply(int reviewId, int productId, string? reply)
    {
        if (string.IsNullOrWhiteSpace(reply))
            return BadRequest();

        var review = _reviews.Reply(
            reviewId,
            User.FindFirst("DisplayName")?.Value ?? "Модератор",
            reply);

        // Проверяем и существование отзыва, и его принадлежность указанному товару:
        // иначе после ответа можно было бы вернуться на страницу другого товара.
        if (review == null || review.ProductId != productId)
            return NotFound();

        var productName = _products.GetBasic(productId)?.Name ?? "товар";

        _notifications.Add(
            review.UserId,
            $"Модератор ответил на ваш отзыв о «{productName}»",
            $"/Home/Details/{productId}",
            NotificationTypes.Success);

        return RedirectToAction("Details", "Home", new { id = productId });
    }

    /// <summary>Удаляет отзыв.</summary>
    [HttpPost, Authorize(Roles = RoleNames.Staff), ValidateAntiForgeryToken]
    public IActionResult Delete(int reviewId, int productId)
    {
        var review = _reviews.GetById(reviewId);
        if (review == null || review.ProductId != productId)
            return NotFound();

        _reviews.Delete(reviewId);
        return RedirectToAction("Details", "Home", new { id = productId });
    }
}