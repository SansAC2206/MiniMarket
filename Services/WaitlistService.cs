using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Лист ожидания: подписка на поступление товара, которого сейчас нет в наличии.
/// </summary>
public class WaitlistService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис листа ожидания.</summary>
    public WaitlistService(AppDbContext db) => _db = db;

    /// <summary>Подписан ли пользователь на товар.</summary>
    public bool Contains(int userId, int productId) =>
        _db.Waitlist.Any(e => e.UserId == userId && e.ProductId == productId);

    /// <summary>
    /// Подписывает пользователя на поступление товара.
    /// Повторная подписка ничего не меняет.
    /// </summary>
    public void Subscribe(int userId, int productId)
    {
        // Товар должен существовать, иначе подписка будет ссылаться в никуда.
        if (!_db.Products.Any(p => p.Id == productId))
            return;

        if (_db.Waitlist.Any(e => e.UserId == userId && e.ProductId == productId))
            return;

        _db.Waitlist.Add(new WaitlistEntry
        {
            UserId = userId,
            ProductId = productId,
            CreatedAt = DateTime.UtcNow
        });

        _db.SaveChanges();
    }

    /// <summary>Отменяет подписку на товар.</summary>
    public void Unsubscribe(int userId, int productId)
    {
        var entry = _db.Waitlist
            .FirstOrDefault(e => e.UserId == userId && e.ProductId == productId);

        if (entry == null)
            return;

        _db.Waitlist.Remove(entry);
        _db.SaveChanges();
    }

    /// <summary>Записи листа ожидания пользователя.</summary>
    public List<WaitlistEntry> GetForUser(int userId) =>
        _db.Waitlist
            .Where(e => e.UserId == userId)
            .ToList();

    /// <summary>Идентификаторы пользователей, ожидающих поступления товара.</summary>
    public List<int> GetWaiterIds(int productId) =>
        _db.Waitlist
            .Where(e => e.ProductId == productId)
            .Select(e => e.UserId)
            .Distinct()
            .ToList();

    /// <summary>
    /// Удаляет все подписки на товар (например, перед удалением товара из каталога).
    /// </summary>
    public void RemoveProduct(int productId)
    {
        var entries = _db.Waitlist
            .Where(e => e.ProductId == productId)
            .ToList();

        if (entries.Count == 0)
            return;

        _db.Waitlist.RemoveRange(entries);
        _db.SaveChanges();
    }
}