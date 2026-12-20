namespace MiniMarket.Models;

/// <summary>
/// Сообщение в чате поддержки.
/// </summary>
public class ChatMessage
{
    public int Id { get; set; }

    /// <summary>Идентификатор пользователя — участника переписки.</summary>
    public int UserId { get; set; }

    /// <summary>Логин участника на момент отправки.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Текст сообщения.</summary>
    public string Text { get; set; } = "";

    /// <summary>Дата отправки (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Отправлено сотрудником поддержки (иначе — пользователем).</summary>
    public bool IsFromStaff { get; set; }

    /// <summary>Прочитано пользователем.</summary>
    public bool ReadByUser { get; set; }

    /// <summary>Прочитано сотрудником поддержки.</summary>
    public bool ReadByStaff { get; set; }

    /// <summary>Заказ, по которому задан вопрос (если есть).</summary>
    public int? OrderId { get; set; }

    /// <summary>Название товара, по которому задан вопрос (если есть).</summary>
    public string? ProductName { get; set; }
}