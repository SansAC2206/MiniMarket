using MiniMarket.Models;

namespace MiniMarket.ViewModels;

/// <summary>Диалог в списке обращений для сотрудника поддержки.</summary>
public class SupportThreadViewModel
{
    /// <summary>Пользователь — участник переписки.</summary>
    public int UserId { get; set; }

    /// <summary>Имя пользователя.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Последнее сообщение в переписке.</summary>
    public ChatMessage Last { get; set; } = null!;

    /// <summary>Сколько сообщений пользователя ещё не прочитано сотрудниками.</summary>
    public int Unread { get; set; }
}

/// <summary>
/// Данные страницы чата поддержки. Используется и покупателем, и сотрудником:
/// покупателю UserId — его собственный, сотруднику — идентификатор собеседника.
/// </summary>
public class SupportChatViewModel
{
    /// <summary>Идентификатор собеседника (для покупателя — его собственный).</summary>
    public int UserId { get; set; }

    /// <summary>Имя собеседника — для заголовка диалога у сотрудника.</summary>
    public string UserName { get; set; } = "";

    /// <summary>Сообщения переписки в порядке отправки.</summary>
    public List<ChatMessage> Messages { get; set; } = new();

    /// <summary>
    /// Заказы пользователя — для формы «Начать чат» на пустой переписке.
    /// Заполняется только для покупателя.
    /// </summary>
    public List<Order> UserOrders { get; set; } = new();
}