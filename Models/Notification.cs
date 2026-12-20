namespace MiniMarket.Models;

/// <summary>
/// Уведомление пользователя (значок «колокольчик»).
/// </summary>
public class Notification
{
    public int Id { get; set; }

    /// <summary>Получатель.</summary>
    public int UserId { get; set; }

    /// <summary>Текст уведомления.</summary>
    public string Text { get; set; } = "";

    /// <summary>Ссылка для перехода по уведомлению.</summary>
    public string? Url { get; set; }

    /// <summary>Оформление уведомления: info, success или warning.</summary>
    public string Type { get; set; } = NotificationTypes.Info;

    /// <summary>Дата создания (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Прочитано ли уведомление.</summary>
    public bool IsRead { get; set; }
}