using Microsoft.EntityFrameworkCore;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Уведомления пользователей (значок «колокольчик» в шапке сайта).
/// </summary>
public class NotificationService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис уведомлений.</summary>
    public NotificationService(AppDbContext db) => _db = db;

    /// <summary>
    /// Создаёт уведомление одному пользователю.
    /// </summary>
    /// <param name="userId">Получатель.</param>
    /// <param name="text">Текст уведомления.</param>
    /// <param name="url">Ссылка для перехода (необязательно).</param>
    /// <param name="type">Оформление: info, success или warning.</param>
    public void Add(int userId, string text, string? url = null, string type = NotificationTypes.Info)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Text = text,
            Url = url,
            Type = type,
            CreatedAt = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    /// <summary>
    /// Создаёт одинаковые уведомления нескольким пользователям
    /// (например, всем администраторам и модераторам).
    /// </summary>
    public void AddToMany(IEnumerable<int> userIds, string text, string? url = null, string type = NotificationTypes.Info)
    {
        var createdAt = DateTime.UtcNow;

        _db.Notifications.AddRange(userIds.Select(id => new Notification
        {
            UserId = id,
            Text = text,
            Url = url,
            Type = type,
            CreatedAt = createdAt
        }));

        _db.SaveChanges();
    }

    /// <summary>Последние уведомления пользователя, новые — первыми.</summary>
    public List<Notification> GetForUser(int userId, int take = 20)
    {
        return _db.Notifications
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToList();
    }

    /// <summary>Сколько уведомлений пользователь ещё не прочитал.</summary>
    public int UnreadCount(int userId) =>
        _db.Notifications.Count(n => n.UserId == userId && !n.IsRead);

    /// <summary>Помечает одно уведомление прочитанным.</summary>
    /// <remarks>
    /// Проверка UserId обязательна: без неё пользователь мог бы отметить
    /// прочитанным чужое уведомление, просто подставив его идентификатор.
    /// </remarks>
    public void MarkRead(int id, int userId)
    {
        var notification = _db.Notifications
            .FirstOrDefault(x => x.Id == id && x.UserId == userId);

        if (notification == null)
            return;

        notification.IsRead = true;
        _db.SaveChanges();
    }

    /// <summary>Помечает все уведомления пользователя прочитанными.</summary>
    public void MarkAllRead(int userId)
    {
        // ExecuteUpdate выполняется одним SQL-запросом вместо «загрузить — изменить — сохранить».
        _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdate(setters => setters.SetProperty(n => n.IsRead, true));
    }

    /// <summary>Удаляет все уведомления пользователя.</summary>
    public void ClearAll(int userId)
    {
        _db.Notifications
            .Where(n => n.UserId == userId)
            .ExecuteDelete();
    }
}