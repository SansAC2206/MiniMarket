using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;
using System.Security.Claims;

namespace MiniMarket.Controllers;

/// <summary>
/// Чат поддержки: переписка покупателя с сотрудниками магазина.
/// </summary>
[Authorize]
public class SupportController : Controller
{
    /// <summary>Длина текста сообщения в уведомлении.</summary>
    private const int NotificationPreviewLength = 60;

    private readonly SupportService _support;
    private readonly UserService _users;
    private readonly NotificationService _notifications;
    private readonly OrderService _orders;

    /// <summary>Создаёт контроллер поддержки.</summary>
    public SupportController(
        SupportService support,
        UserService users,
        NotificationService notifications,
        OrderService orders)
    {
        _support = support;
        _users = users;
        _notifications = notifications;
        _orders = orders;
    }

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>Является ли текущий пользователь сотрудником магазина.</summary>
    private bool IsStaff() => User.IsInRole("Moderator") || User.IsInRole("Admin");

    /// <summary>
    /// Чат покупателя. Сотрудник перенаправляется в общий список обращений.
    /// </summary>
    [HttpGet]
    public IActionResult Index()
    {
        if (IsStaff())
            return RedirectToAction(nameof(Inbox));

        var userId = CurrentUserId();
        var user = _users.FindById(userId);
        if (user == null)
            return Unauthorized();

        _support.MarkReadByUser(userId);

        var messages = _support.GetThread(userId);

        var vm = new SupportChatViewModel
        {
            UserId = userId,
            UserName = user.DisplayName,
            Messages = messages,
            // Список заказов нужен только для формы «Начать чат» на пустой переписке.
            UserOrders = messages.Count == 0 ? _orders.GetForUser(userId) : new List<Order>()
        };

        return View("Chat", vm);
    }

    /// <summary>
    /// Начинает переписку: создаёт первое сообщение с контекстом обращения.
    /// </summary>
    /// <param name="orderId">Заказ, по которому задан вопрос; null — вопрос не по заказу.</param>
    /// <param name="productName">Тема обращения (товар или «общий вопрос»).</param>
    /// <remarks>
    /// Заказ указывать не обязательно: иначе покупатель, у которого ещё нет
    /// ни одного заказа, не смог бы обратиться в поддержку вообще.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult StartChat(int? orderId, string? productName)
    {
        var userId = CurrentUserId();
        var user = _users.FindById(userId);
        if (user == null)
            return Unauthorized();

        var subject = string.IsNullOrWhiteSpace(productName) ? "общий вопрос" : productName.Trim();
        string text;

        if (orderId.HasValue)
        {
            // Заказ должен принадлежать этому пользователю: иначе через форму
            // можно было бы начать переписку по чужому заказу.
            var order = _orders.GetById(orderId.Value);
            if (order == null || order.UserId != userId)
                return BadRequest("Неверный заказ");

            text = $"Здравствуйте! Пишу по заказу #{order.Id}, тема: {subject}.";
        }
        else
        {
            text = $"Здравствуйте! Тема обращения: {subject}.";
        }

        _support.Send(userId, user.DisplayName, text,
            fromStaff: false, orderId: orderId, productName: productName?.Trim());

        _notifications.AddToMany(
            _users.GetModsAndAdmins().Select(u => u.Id),
            $"Новое обращение от {user.DisplayName}",
            Url.Action(nameof(Chat), new { id = userId }),
            NotificationTypes.Warning);

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Переписка с конкретным пользователем (для сотрудников).</summary>
    /// <param name="id">Идентификатор пользователя — участника переписки.</param>
    /// <remarks>
    /// Имя параметра — id: оно совпадает с сегментом стандартного маршрута
    /// ({controller}/{action}/{id?}), поэтому адрес /Support/Chat/3 привязывается
    /// корректно. При другом имени значение не находилось бы и приходил бы 404.
    /// </remarks>
    [HttpGet, Authorize(Roles = RoleNames.Staff)]
    public IActionResult Chat(int id)
    {
        var user = _users.FindById(id);
        if (user == null)
            return NotFound();

        _support.MarkReadByStaff(id);

        return View("Chat", new SupportChatViewModel
        {
            UserId = id,
            UserName = user.DisplayName,
            Messages = _support.GetThread(id)
        });
    }

    /// <summary>Список всех обращений (для сотрудников).</summary>
    [HttpGet, Authorize(Roles = "Moderator,Admin")]
    public IActionResult Inbox()
    {
        var threads = _support.GetThreads()
            .Select(t => new SupportThreadViewModel
            {
                UserId = t.UserId,
                UserName = t.UserName,
                Last = t.Last,
                Unread = t.Unread
            })
            .ToList();

        return View(threads);
    }

    /// <summary>Число непрочитанных обращений (для значка в шапке).</summary>
    [HttpGet, Authorize(Roles = "Moderator,Admin")]
    public IActionResult UnreadCount() => Json(new { count = _support.UnreadForStaff() });

    /// <summary>
    /// Возвращает переписку для периодического обновления страницы чата.
    /// </summary>
    /// <remarks>
    /// Сотрудник может смотреть любой диалог, покупатель — только свой.
    /// </remarks>
    [HttpGet]
    public IActionResult Poll(int userId)
    {
        if (!IsStaff() && userId != CurrentUserId())
            return Forbid();

        var messages = _support.GetThread(userId).Select(m => new
        {
            m.Id,
            m.Text,
            m.IsFromStaff,
            m.UserName,
            m.OrderId,
            m.ProductName,
            time = m.CreatedAt.ToLocalTime().ToString("HH:mm")
        });

        return Json(messages);
    }

    /// <summary>
    /// Отправляет сообщение в чат.
    /// </summary>
    /// <remarks>
    /// Получателя задаёт только сотрудник. Покупатель всегда пишет в свой диалог,
    /// поэтому подставить чужой идентификатор он не может.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Send(int? userId, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return BadRequest();

        var sender = _users.FindById(CurrentUserId());
        if (sender == null)
            return Unauthorized();

        int target;

        if (IsStaff())
        {
            // Сообщение должно уйти существующему пользователю,
            // иначе в таблице чата появится запись без адресата.
            if (userId is null || _users.FindById(userId.Value) == null)
                return BadRequest();

            target = userId.Value;
        }
        else
        {
            target = sender.Id;
        }

        _support.Send(target, sender.DisplayName, text, fromStaff: IsStaff());

        if (IsStaff())
        {
            _notifications.Add(target, $"Ответ поддержки: {Preview(text)}", Url.Action(nameof(Index)), "info");
        }
        else
        {
            _notifications.AddToMany(
                _users.GetModsAndAdmins().Select(u => u.Id),
                $"Сообщение в поддержку от {sender.DisplayName}: {Preview(text)}",
                Url.Action(nameof(Chat), new { id = userId }),
                NotificationTypes.Warning);
        }

        return Json(new { ok = true });
    }

    /// <summary>Обрезает текст сообщения для уведомления.</summary>
    private static string Preview(string text) =>
        text.Length <= NotificationPreviewLength
            ? text
            : text[..(NotificationPreviewLength - 3)] + "...";
}