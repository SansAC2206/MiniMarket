using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;
using System.Security.Claims;

namespace MiniMarket.Controllers;

/// <summary>
/// Администрирование: пользователи и справочник ролей.
/// Доступен только пользователям с ролью Admin.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class AdminController : Controller
{
    private readonly UserService _users;

    /// <summary>Создаёт контроллер администрирования.</summary>
    public AdminController(UserService users) => _users = users;

    // ─────────────────────────── Пользователи ───────────────────────────

    /// <summary>Список всех пользователей с их ролями.</summary>
    [HttpGet]
    public IActionResult Users() => View(new AdminUsersViewModel
    {
        Users = _users.All().ToList(),
        AllRoles = _users.Roles()
    });

    /// <summary>
    /// Удаляет учётную запись вместе с личными данными.
    /// </summary>
    /// <remarks>
    /// Заказы и отзывы сохраняются (они содержат собственные снимки имени и цены),
    /// остальные связанные записи удаляет <see cref="UserService.Delete"/>.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DeleteUser(int userId)
    {
        var user = _users.FindById(userId);
        if (user == null)
            return RedirectToAction(nameof(Users));

        // Свою учётную запись удалить нельзя: администратор потерял бы доступ к разделу.
        if (user.Id == CurrentUserId())
        {
            TempData["Error"] = "Нельзя удалить собственную учётную запись.";
            return RedirectToAction(nameof(Users));
        }

        if (user.Roles.Contains(RoleNames.Admin)
            && _users.All().Count(u => u.Roles.Contains(RoleNames.Admin)) <= 1)
        {
            TempData["Error"] = "Нельзя удалить последнего администратора.";
            return RedirectToAction(nameof(Users));
        }

        _users.Delete(userId);
        TempData["Message"] = $"Пользователь «{user.DisplayName}» удалён";
        return RedirectToAction(nameof(Users));
    }

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>
    /// Выдаёт или снимает роль у пользователя.
    /// </summary>
    /// <param name="userId">Пользователь.</param>
    /// <param name="role">Название роли.</param>
    /// <param name="assign">true — выдать роль, false — снять.</param>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetRole(int userId, string role, bool assign)
    {
        // Защита от потери доступа: снять роль Admin с последнего администратора нельзя.
        if (!assign && role == "Admin"
            && _users.All().Count(u => u.Roles.Contains("Admin")) <= 1)
        {
            TempData["Error"] = "Нельзя снять роль Admin с последнего администратора!";
            return RedirectToAction(nameof(Users));
        }

        if (assign)
            _users.AddRole(userId, role);
        else
            _users.RemoveRole(userId, role);

        TempData["Message"] = "Роли пользователя обновлены";
        return RedirectToAction(nameof(Users));
    }

    // ─────────────────────────── Роли ───────────────────────────

    /// <summary>Справочник ролей системы.</summary>
    [HttpGet]
    public IActionResult Roles() => View(_users.Roles());

    /// <summary>Добавляет роль в справочник.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult CreateRole(string name)
    {
        var (ok, error) = _users.CreateRole(name);

        if (ok)
            TempData["Message"] = "Роль успешно добавлена";
        else
            TempData["Error"] = error;

        return RedirectToAction(nameof(Roles));
    }

    /// <summary>Удаляет роль из справочника и снимает её со всех пользователей.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DeleteRole(string name)
    {
        var (ok, error) = _users.DeleteRole(name);

        if (ok)
            TempData["Message"] = "Роль успешно удалена";
        else
            TempData["Error"] = error;

        return RedirectToAction(nameof(Roles));
    }
}