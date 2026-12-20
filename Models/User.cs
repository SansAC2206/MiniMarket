namespace MiniMarket.Models;

/// <summary>
/// Учётная запись пользователя.
/// </summary>
public class User
{
    public int Id { get; set; }

    /// <summary>Логин. Уникален (ограничение задано индексом в AppDbContext).</summary>
    public string UserName { get; set; } = "";

    /// <summary>Отображаемое имя.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>Хеш пароля, полученный через PasswordHasher. Открытый пароль не хранится.</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>
    /// Роли пользователя. Хранятся одной колонкой в формате JSON
    /// (примитивная коллекция EF Core 8). Значения: Admin, Moderator, User.
    /// </summary>
    public List<string> Roles { get; set; } = new();

    /// <summary>Контрольный вопрос для восстановления пароля.</summary>
    public string? SecurityQuestion { get; set; }

    /// <summary>Хеш ответа на контрольный вопрос.</summary>
    public string? SecurityAnswerHash { get; set; }
}