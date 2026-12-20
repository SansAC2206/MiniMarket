using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;

namespace MiniMarket.Controllers;

/// <summary>
/// Учётные записи: регистрация, вход, выход и восстановление пароля.
/// </summary>
public class AccountController : Controller
{
    private readonly UserService _users;
    private readonly CartService _cart;
    private readonly CompareService _compare;

    /// <summary>Создаёт контроллер учётных записей.</summary>
    public AccountController(UserService users, CartService cart, CompareService compare)
    {
        _users = users;
        _cart = cart;
        _compare = compare;
    }

    // ─────────────────────────── Регистрация ───────────────────────────

    /// <summary>Форма регистрации.</summary>
    [HttpGet]
    public IActionResult Register() => View();

    /// <summary>
    /// Регистрирует пользователя, сразу выполняет вход и переносит
    /// корзину и список сравнения гостя в его учётную запись.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!ModelState.IsValid)
            return View(vm);

        var (ok, error, user) = _users.Register(
            vm.UserName, vm.DisplayName, vm.Password,
            vm.SecurityQuestion, vm.SecurityAnswer);

        if (!ok || user == null)
        {
            ModelState.AddModelError("", error ?? "Не удалось создать учётную запись");
            return View(vm);
        }

        await SignInAsync(user);

        // Методы переноса принимают идентификатор явно, поэтому выполняются
        // корректно и до того, как HttpContext.User обновится на следующем запросе.
        _cart.MergeGuestCart(user.Id);
        _compare.MergeGuestCompare(user.Id);

        return RedirectToAction("Index", "Home");
    }

    // ─────────────────────────── Вход и выход ───────────────────────────

    /// <summary>Форма входа.</summary>
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    /// <summary>
    /// Проверяет логин и пароль, выполняет вход и переносит данные гостя.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm, string? returnUrl = null)
    {
        if (!ModelState.IsValid)
            return View(vm);

        var user = _users.FindByName(vm.UserName);
        if (user == null || !_users.Verify(user, vm.Password))
        {
            // Одна формулировка для обоих случаев: иначе по тексту ошибки
            // можно узнать, какие логины есть в системе.
            ModelState.AddModelError("", "Неверный логин или пароль");
            return View(vm);
        }

        await SignInAsync(user);

        _cart.MergeGuestCart(user.Id);
        _compare.MergeGuestCompare(user.Id);

        // Возврат только на собственный адрес приложения — защита от открытого перенаправления.
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    /// <summary>Выход из учётной записи.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        // Сессию очищаем вместе с выходом: в ней может остаться корзина гостя.
        HttpContext.Session.Clear();

        return RedirectToAction("Index", "Home");
    }

    // ─────────────────── Восстановление пароля ───────────────────

    /// <summary>Первый шаг восстановления — ввод логина.</summary>
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    /// <summary>
    /// Второй шаг — показывает контрольный вопрос указанного пользователя.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(string? userName)
    {
        var vm = new ForgotPasswordViewModel { UserName = userName ?? "" };
        var user = _users.FindByName(vm.UserName);

        if (user == null)
        {
            ModelState.AddModelError("", "Пользователь не найден");
            return View(vm);
        }

        vm.Question = user.SecurityQuestion ?? "(вопрос не задан)";
        return View(vm);
    }

    /// <summary>
    /// Третий шаг — проверяет ответ на контрольный вопрос и задаёт новый пароль.
    /// </summary>
    /// <remarks>
    /// Обязательность полей проверяется атрибутами <see cref="ForgotPasswordViewModel"/>,
    /// поэтому пустой пароль или ответ отсекаются проверкой ModelState.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ResetPassword(ForgotPasswordViewModel vm)
    {
        var user = _users.FindByName(vm.UserName);
        if (user == null)
        {
            ModelState.AddModelError("", "Пользователь не найден");
            return View("ForgotPassword", vm);
        }

        // Вопрос возвращаем в форму при любой ошибке, иначе пользователю нечего будет отвечать.
        vm.Question = user.SecurityQuestion ?? "(вопрос не задан)";

        if (!ModelState.IsValid)
            return View("ForgotPassword", vm);

        if (!_users.VerifySecurityAnswer(user, vm.SecurityAnswer))
        {
            ModelState.AddModelError("", "Неверный ответ на контрольный вопрос");
            return View("ForgotPassword", vm);
        }

        _users.ResetPassword(user.Id, vm.NewPassword);
        TempData["Message"] = "Пароль изменён. Войдите с новым паролем.";
        return RedirectToAction(nameof(Login));
    }

    // ─────────────────────────── Профиль ───────────────────────────

    /// <summary>Страница отказа в доступе.</summary>
    [HttpGet]
    public IActionResult AccessDenied() => View();

    /// <summary>Профиль текущего пользователя.</summary>
    [Authorize]
    [HttpGet]
    public IActionResult Profile()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userId, out var id))
            return Unauthorized();

        var user = _users.FindById(id);
        if (user == null)
            return NotFound();

        return View(user);
    }

    // ─────────────────────────── Вспомогательное ───────────────────────────

    /// <summary>
    /// Выполняет вход: создаёт cookie с идентификатором, именем и ролями пользователя.
    /// </summary>
    /// <remarks>
    /// Роли попадают в cookie, поэтому выданные позже права начнут действовать
    /// только после следующего входа пользователя.
    /// </remarks>
    private async Task SignInAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new("DisplayName", user.DisplayName)
        };

        foreach (var role in user.Roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }
}