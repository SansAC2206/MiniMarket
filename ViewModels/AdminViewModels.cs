using MiniMarket.Models;

namespace MiniMarket.ViewModels;

/// <summary>Страница администрирования пользователей.</summary>
public class AdminUsersViewModel
{
    /// <summary>Все пользователи системы.</summary>
    public List<User> Users { get; set; } = new();

    /// <summary>Названия ролей из справочника — для кнопок выдачи и снятия.</summary>
    public List<string> AllRoles { get; set; } = new();
}