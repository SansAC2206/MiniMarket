using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Services;

namespace MiniMarket.Controllers;

/// <summary>
/// Уведомления пользователя: страница со списком, выпадающее меню и отметки о прочтении.
/// Все действия работают только с уведомлениями текущего пользователя.
/// </summary>
[Authorize]
public class NotificationsController : Controller
{
    /// <summary>Сколько уведомлений показывать на отдельной странице.</summary>
    private const int PageSize = 50;

    /// <summary>Сколько уведомлений показывать в выпадающем меню.</summary>
    private const int DropdownSize = 10;

    private readonly NotificationService _notifications;

    /// <summary>Создаёт контроллер уведомлений.</summary>
    public NotificationsController(NotificationService notifications) => _notifications = notifications;

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>Страница со всеми уведомлениями.</summary>
    [HttpGet]
    public IActionResult Index() => View(_notifications.GetForUser(CurrentUserId(), PageSize));

    /// <summary>Число непрочитанных уведомлений (для значка в шапке).</summary>
    [HttpGet]
    public IActionResult UnreadCount() =>
        Json(new { count = _notifications.UnreadCount(CurrentUserId()) });

    /// <summary>Последние уведомления для выпадающего меню.</summary>
    [HttpGet]
    public IActionResult Dropdown()
    {
        var items = _notifications
            .GetForUser(CurrentUserId(), DropdownSize)
            .Select(n => new
            {
                n.Id,
                n.Text,
                n.Url,
                n.Type,
                n.IsRead,
                ago = HumanAgo(n.CreatedAt)
            });

        return Json(items);
    }

    /// <summary>Удаляет все уведомления пользователя.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ClearAll()
    {
        _notifications.ClearAll(CurrentUserId());
        return Json(new { ok = true });
    }

    /// <summary>
    /// Помечает одно уведомление прочитанным.
    /// </summary>
    /// <remarks>
    /// Сервис проверяет принадлежность уведомления пользователю,
    /// поэтому отметить чужое уведомление по идентификатору нельзя.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult MarkRead(int id)
    {
        _notifications.MarkRead(id, CurrentUserId());
        return Json(new { ok = true });
    }

    /// <summary>Помечает прочитанными все уведомления пользователя.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult MarkAllRead()
    {
        _notifications.MarkAllRead(CurrentUserId());
        return Json(new { ok = true });
    }

    /// <summary>
    /// Возвращает время создания уведомления в виде «5 минут назад».
    /// </summary>
    private static string HumanAgo(DateTime utc)
    {
        var elapsed = DateTime.UtcNow - utc;

        if (elapsed.TotalSeconds < 60)
            return "только что";

        if (elapsed.TotalMinutes < 60)
            return $"{Plural((int)elapsed.TotalMinutes, "минуту", "минуты", "минут")} назад";

        if (elapsed.TotalHours < 24)
            return $"{Plural((int)elapsed.TotalHours, "час", "часа", "часов")} назад";

        return $"{Plural((int)elapsed.TotalDays, "день", "дня", "дней")} назад";
    }

    /// <summary>
    /// Склоняет существительное по числу: 1 минуту, 2 минуты, 5 минут.
    /// </summary>
    /// <remarks>
    /// В русском языке форма зависит от последних цифр числа. Сначала проверяется
    /// остаток от деления на 100: числа 11–14 всегда требуют формы «много»
    /// (11 часов, а не «11 час»), и только потом — последняя цифра.
    /// </remarks>
    private static string Plural(int count, string one, string few, string many)
    {
        int lastTwo = count % 100;
        int lastOne = count % 10;

        string form = lastTwo is >= 11 and <= 14
            ? many
            : lastOne switch
            {
                1 => one,
                2 or 3 or 4 => few,
                _ => many
            };

        return $"{count} {form}";
    }
}