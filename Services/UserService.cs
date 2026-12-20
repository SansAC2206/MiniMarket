using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Data;
using MiniMarket.Models;

namespace MiniMarket.Services;

/// <summary>
/// Учётные записи: регистрация, проверка пароля, роли и восстановление доступа.
/// </summary>
public class UserService
{
    private readonly AppDbContext _db;

    /// <summary>
    /// Хешер паролей ASP.NET Core Identity. Экземпляр можно переиспользовать:
    /// он не хранит состояния, зависящего от конкретного пользователя.
    /// </summary>
    private static readonly PasswordHasher<User> Hasher = new();

    /// <summary>Создаёт сервис пользователей.</summary>
    public UserService(AppDbContext db) => _db = db;

    // ─────────────────────────── Поиск ───────────────────────────

    /// <summary>
    /// Находит пользователя по логину без учёта регистра.
    /// </summary>
    /// <remarks>
    /// Сравнение выполняется в памяти: функции SQLite (lower, коллация NOCASE)
    /// приводят регистр только латинских букв, поэтому для кириллического логина
    /// запрос в базу дал бы неверный результат. Пользователей в системе немного,
    /// так что полная выборка не создаёт заметной нагрузки.
    /// </remarks>
    public User? FindByName(string? name)
    {
        // Пустой логин возможен, если форма отправлена без этого поля:
        // без проверки следующий вызов Trim() выбросил бы исключение.
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var login = name.Trim();

        return _db.Users
            .AsEnumerable()
            .FirstOrDefault(u => string.Equals(u.UserName, login, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Находит пользователя по идентификатору.</summary>
    public User? FindById(int id) => _db.Users.Find(id);

    /// <summary>Все пользователи (для страницы администрирования).</summary>
    public IReadOnlyList<User> All() => _db.Users.ToList();

    /// <summary>Пользователи с ролью администратора или модератора.</summary>
    public List<User> GetModsAndAdmins() =>
        _db.Users
            .AsEnumerable()
            .Where(u => u.Roles.Contains(RoleNames.Admin) || u.Roles.Contains(RoleNames.Moderator))
            .ToList();

    // ─────────────────────── Регистрация и пароль ───────────────────────

    /// <summary>
    /// Регистрирует нового пользователя с ролью «User».
    /// </summary>
    /// <param name="login">Логин.</param>
    /// <param name="display">Отображаемое имя.</param>
    /// <param name="password">Пароль в открытом виде (будет захеширован).</param>
    /// <param name="securityQuestion">Контрольный вопрос.</param>
    /// <param name="securityAnswer">Ответ на контрольный вопрос (будет захеширован).</param>
    /// <returns>ok = true и созданный пользователь, иначе ok = false и текст ошибки.</returns>
    public (bool ok, string? error, User? user) Register(
    string? login, string? display, string? password,
    string? securityQuestion, string? securityAnswer)
    {
        // Проверяем до Trim(): значение может прийти пустым.
        if (string.IsNullOrWhiteSpace(login))
            return (false, "Логин не может быть пустым", null);

        login = login.Trim();

        if (LoginExists(login))
            return (false, "Такой логин уже занят", null);

        var user = new User
        {
            UserName = login,
            DisplayName = display ?? login,
            SecurityQuestion = securityQuestion,
            Roles = new List<string> { RoleNames.User }
        };

        user.PasswordHash = Hasher.HashPassword(user, password ?? "");
        user.SecurityAnswerHash = Hasher.HashPassword(user, Normalize(securityAnswer));

        _db.Users.Add(user);

        try
        {
            _db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Логин успели занять между проверкой и сохранением.
            return (false, "Такой логин уже занят", null);
        }

        return (true, null, user);
    }

    /// <summary>
    /// Проверяет ответ на контрольный вопрос (регистр и лишние пробелы не учитываются).
    /// </summary>
    public bool VerifySecurityAnswer(User user, string answer)
    {
        if (string.IsNullOrEmpty(user.SecurityAnswerHash))
            return false;

        var result = Hasher.VerifyHashedPassword(user, user.SecurityAnswerHash, Normalize(answer));
        return result is PasswordVerificationResult.Success
                     or PasswordVerificationResult.SuccessRehashNeeded;
    }

    /// <summary>Задаёт пользователю новый пароль.</summary>
    public bool ResetPassword(int userId, string newPassword)
    {
        var user = _db.Users.Find(userId);
        if (user == null)
            return false;

        user.PasswordHash = Hasher.HashPassword(user, newPassword);
        _db.SaveChanges();
        return true;
    }

    /// <summary>Проверяет пароль пользователя.</summary>
    public bool Verify(User user, string password)
    {
        var result = Hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result is PasswordVerificationResult.Success
                     or PasswordVerificationResult.SuccessRehashNeeded;
    }

    // ─────────────────────────── Роли ───────────────────────────

    /// <summary>
    /// Названия ролей из справочника (для выпадающих списков в админке).
    /// </summary>
    /// <remarks>
    /// Фактические роли пользователя хранятся отдельно, в поле <c>User.Roles</c>;
    /// эта таблица играет роль списка доступных значений.
    /// </remarks>
    public List<string> Roles() => _db.Roles.Select(r => r.Name).ToList();

    /// <summary>Добавляет новую роль в справочник.</summary>
    public (bool ok, string? error) CreateRole(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (false, "Название роли не может быть пустым");

        if (_db.Roles.Any(r => r.Name.ToLower() == name.ToLower()))
            return (false, "Такая роль уже существует");

        _db.Roles.Add(new Role { Name = name.Trim() });
        _db.SaveChanges();
        return (true, null);
    }

    /// <summary>
    /// Удаляет роль из справочника и снимает её со всех пользователей.
    /// Системные роли (Admin, Moderator, User) удалить нельзя.
    /// </summary>
    public (bool ok, string? error) DeleteRole(string name)
    {
        if (name is RoleNames.Admin or RoleNames.Moderator or RoleNames.User)
            return (false, "Системную роль удалить нельзя");

        var role = _db.Roles.FirstOrDefault(r => r.Name == name);
        if (role == null)
            return (false, "Роль не найдена");

        // Снимаем роль со всех, у кого она была, иначе останутся ссылки на несуществующую роль.
        var usersWithRole = _db.Users
            .AsEnumerable()
            .Where(u => u.Roles.Contains(name))
            .ToList();

        foreach (var user in usersWithRole)
            user.Roles.Remove(name);

        _db.Roles.Remove(role);
        _db.SaveChanges();
        return (true, null);
    }

    /// <summary>
    /// Выдаёт пользователю роль.
    /// </summary>
    /// <remarks>
    /// Роли попадают в cookie при входе, поэтому изменение подхватится
    /// только после следующего входа пользователя.
    /// </remarks>
    public void AddRole(int userId, string role)
    {
        // Роль должна существовать в справочнике — иначе получится опечатка в правах.
        if (!_db.Roles.Any(r => r.Name == role))
            return;

        var user = _db.Users.Find(userId);
        if (user == null || user.Roles.Contains(role))
            return;

        user.Roles.Add(role);
        _db.SaveChanges();
    }

    /// <summary>
    /// Снимает с пользователя роль.
    /// </summary>
    /// <remarks>
    /// Как и при выдаче роли, изменения вступят в силу после следующего входа.
    /// </remarks>
    public void RemoveRole(int userId, string role)
    {
        var user = _db.Users.Find(userId);
        if (user == null || !user.Roles.Contains(role))
            return;

        user.Roles.Remove(role);
        _db.SaveChanges();
    }

    // ─────────────────────────── Удаление ───────────────────────────

    /// <summary>
    /// Удаляет пользователя вместе с его личными данными.
    /// </summary>
    /// <remarks>
    /// Заказы и отзывы сохраняются: они содержат собственные снимки имени и цены
    /// и нужны для истории магазина. Уведомления, переписка с поддержкой, корзина,
    /// сравнение, лист ожидания и лайки удаляются вместе с пользователем —
    /// внешними ключами эти таблицы не связаны, поэтому чистятся вручную.
    /// </remarks>
    public bool Delete(int userId)
    {
        var user = _db.Users.Find(userId);
        if (user == null)
            return false;

        _db.Notifications.RemoveRange(_db.Notifications.Where(n => n.UserId == userId));
        _db.ChatMessages.RemoveRange(_db.ChatMessages.Where(m => m.UserId == userId));
        _db.UserCartItems.RemoveRange(_db.UserCartItems.Where(c => c.UserId == userId));
        _db.UserCompareItems.RemoveRange(_db.UserCompareItems.Where(c => c.UserId == userId));
        _db.Waitlist.RemoveRange(_db.Waitlist.Where(w => w.UserId == userId));
        _db.Likes.RemoveRange(_db.Likes.Where(l => l.UserId == userId));

        _db.Users.Remove(user);
        _db.SaveChanges();
        return true;
    }

    /// <summary>Проверяет, занят ли логин (без учёта регистра).</summary>
    private bool LoginExists(string login) =>
        _db.Users
            .AsEnumerable()
            .Any(u => string.Equals(u.UserName, login, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Приводит ответ на контрольный вопрос к единому виду:
    /// убирает пробелы по краям и приводит регистр к нижнему.
    /// </summary>
    private static string Normalize(string? value) => (value ?? "").Trim().ToLowerInvariant();
}