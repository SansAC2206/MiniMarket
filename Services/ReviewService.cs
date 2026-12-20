using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Отзывы покупателей на товары.
/// </summary>
public class ReviewService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис отзывов.</summary>
    public ReviewService(AppDbContext db) => _db = db;

    /// <summary>Отзывы на товар, новые — первыми.</summary>
    public List<Review> GetForProduct(int productId) =>
        _db.Reviews
            .Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

    /// <summary>
    /// Добавляет отзыв пользователя на товар.
    /// </summary>
    /// <returns>
    /// false, если товар не существует или пользователь уже оставлял отзыв
    /// (повторный отзыв запрещён, чтобы рейтинг нельзя было накрутить).
    /// </returns>
    public bool Add(int productId, User user, int rating, string text)
    {
        if (!_db.Products.Any(p => p.Id == productId))
            return false;

        if (_db.Reviews.Any(r => r.ProductId == productId && r.UserId == user.Id))
            return false;

        _db.Reviews.Add(new Review
        {
            ProductId = productId,
            UserId = user.Id,
            UserName = user.DisplayName,
            Rating = Math.Clamp(rating, 1, 5),
            Text = text.Trim()
        });

        _db.SaveChanges();
        return true;
    }

    /// <summary>
    /// Добавляет ответ магазина на отзыв.
    /// </summary>
    /// <param name="reviewId">Отзыв, на который отвечают.</param>
    /// <param name="moderatorName">Имя сотрудника, оставившего ответ.</param>
    /// <param name="reply">Текст ответа.</param>
    /// <returns>Обновлённый отзыв или null, если отзыв не найден.</returns>
    public Review? Reply(int reviewId, string moderatorName, string reply)
    {
        var review = _db.Reviews.Find(reviewId);
        if (review == null)
            return null;

        review.Reply = reply.Trim();
        review.ReplyBy = moderatorName;
        review.ReplyAt = DateTime.UtcNow;

        _db.SaveChanges();
        return review;
    }

    /// <summary>Удаляет отзыв.</summary>
    public void Delete(int reviewId)
    {
        var review = _db.Reviews.Find(reviewId);
        if (review == null)
            return;

        _db.Reviews.Remove(review);
        _db.SaveChanges();
    }

    /// <summary>Отзыв по идентификатору или null.</summary>
    public Review? GetById(int reviewId) => _db.Reviews.Find(reviewId);
}