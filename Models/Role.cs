namespace MiniMarket.Models;

/// <summary>
/// Справочник ролей системы. Используется для вывода списка доступных ролей
/// в админке; фактические роли пользователя хранятся в User.Roles.
/// </summary>
public class Role
{
    public int Id { get; set; }

    /// <summary>Название роли: Admin, Moderator или User.</summary>
    public string Name { get; set; } = "";
}