using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Чат поддержки: переписка пользователей с сотрудниками магазина.
/// </summary>
public class SupportService
{
    private readonly AppDbContext _db;

    /// <summary>Создаёт сервис поддержки.</summary>
    public SupportService(AppDbContext db) => _db = db;

    /// <summary>
    /// Отправляет сообщение в чат.
    /// </summary>
    /// <param name="userId">Пользователь — участник переписки.</param>
    /// <param name="userName">Имя отправителя на момент отправки.</param>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="fromStaff">true, если сообщение отправлено сотрудником.</param>
    /// <param name="orderId">Заказ, по которому задан вопрос (необязательно).</param>
    /// <param name="productName">Товар, по которому задан вопрос (необязательно).</param>
    public ChatMessage Send(int userId, string userName, string text, bool fromStaff,
                            int? orderId = null, string? productName = null)
    {
        var message = new ChatMessage
        {
            UserId = userId,
            UserName = userName,
            Text = text.Trim(),
            IsFromStaff = fromStaff,
            OrderId = orderId,
            ProductName = productName,
            CreatedAt = DateTime.UtcNow
        };

        _db.ChatMessages.Add(message);
        _db.SaveChanges();
        return message;
    }

    /// <summary>Переписка с конкретным пользователем в порядке отправки.</summary>
    public List<ChatMessage> GetThread(int userId) =>
        _db.ChatMessages
            .Where(m => m.UserId == userId)
            .OrderBy(m => m.CreatedAt)
            .ToList();

    /// <summary>
    /// Список диалогов для сотрудника: последнее сообщение и число непрочитанных.
    /// </summary>
    /// <remarks>
    /// Сообщений в учебном проекте немного, поэтому группировка выполняется в памяти —
    /// так проще получить и последнее сообщение, и счётчик непрочитанных сразу.
    /// </remarks>
    public List<(int UserId, string UserName, ChatMessage Last, int Unread)> GetThreads()
    {
        var messages = _db.ChatMessages.OrderBy(m => m.CreatedAt).ToList();

        return messages
            .GroupBy(m => m.UserId)
            .Select(g =>
            {
                var last = g.Last();
                int unread = g.Count(m => !m.IsFromStaff && !m.ReadByStaff);
                return (UserId: g.Key, UserName: last.UserName, Last: last, Unread: unread);
            })
            .OrderByDescending(t => t.Last.CreatedAt)
            .ToList();
    }

    /// <summary>Сколько сообщений пользователей ещё не прочитано сотрудниками.</summary>
    public int UnreadForStaff() =>
        _db.ChatMessages.Count(m => !m.IsFromStaff && !m.ReadByStaff);

    /// <summary>Помечает ответы сотрудников прочитанными пользователем.</summary>
    public void MarkReadByUser(int userId)
    {
        var messages = _db.ChatMessages
            .Where(m => m.UserId == userId && m.IsFromStaff && !m.ReadByUser)
            .ToList();

        foreach (var message in messages)
            message.ReadByUser = true;

        _db.SaveChanges();
    }

    /// <summary>Помечает сообщения пользователя прочитанными сотрудниками.</summary>
    public void MarkReadByStaff(int userId)
    {
        var messages = _db.ChatMessages
            .Where(m => m.UserId == userId && !m.IsFromStaff && !m.ReadByStaff)
            .ToList();

        foreach (var message in messages)
            message.ReadByStaff = true;

        _db.SaveChanges();
    }
}