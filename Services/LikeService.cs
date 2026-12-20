using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Лайки товаров.
/// </summary>
public class LikeService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис лайков.</summary>
    public LikeService(AppDbContext db) => _db = db;

    /// <summary>Сколько лайков у товара.</summary>
    public int Count(int productId) =>
        _db.Likes.Count(l => l.ProductId == productId);

    /// <summary>Поставил ли пользователь лайк этому товару.</summary>
    public bool IsLiked(int productId, int userId) =>
        _db.Likes.Any(l => l.ProductId == productId && l.UserId == userId);

    /// <summary>
    /// Переключает лайк: ставит, если его нет, и снимает, если он уже есть.
    /// </summary>
    /// <param name="productId">Товар, который должен существовать в каталоге.</param>
    /// <param name="userId">Пользователь.</param>
    /// <returns>liked — состояние лайка после операции, count — новое число лайков.</returns>
    public (bool liked, int count) Toggle(int productId, int userId)
    {
        var existing = _db.Likes
            .FirstOrDefault(l => l.ProductId == productId && l.UserId == userId);

        bool liked;
        if (existing != null)
        {
            _db.Likes.Remove(existing);
            liked = false;
        }
        else
        {
            _db.Likes.Add(new Like { ProductId = productId, UserId = userId });
            liked = true;
        }

        _db.SaveChanges();
        return (liked, Count(productId));
    }

    /// <summary>
    /// Число лайков для каждого товара из списка.
    /// </summary>
    /// <remarks>
    /// Один запрос на всю страницу каталога вместо отдельного запроса на каждый товар.
    /// Товары без лайков в словарь не попадают — читать через GetValueOrDefault.
    /// </remarks>
    public Dictionary<int, int> CountsFor(IEnumerable<int> productIds)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<int, int>();

        return _db.Likes
            .Where(l => ids.Contains(l.ProductId))
            .GroupBy(l => l.ProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count() })
            .ToDictionary(x => x.ProductId, x => x.Count);
    }

    /// <summary>
    /// Идентификаторы товаров из списка, которым пользователь поставил лайк.
    /// </summary>
    public HashSet<int> LikedBy(IEnumerable<int> productIds, int userId)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return new HashSet<int>();

        return _db.Likes
            .Where(l => l.UserId == userId && ids.Contains(l.ProductId))
            .Select(l => l.ProductId)
            .ToHashSet();
    }
}