using System.ComponentModel.DataAnnotations;

namespace MiniMarket.ViewModels;

/// <summary>Данные формы регистрации.</summary>
public class RegisterViewModel
{
    /// <summary>Логин; должен быть уникальным.</summary>
    [Required(ErrorMessage = "Укажите логин")]
    [StringLength(50, ErrorMessage = "Логин не длиннее 50 символов")]
    [Display(Name = "Логин")]
    public string UserName { get; set; } = "";

    /// <summary>Имя, которое показывается в шапке сайта и в отзывах.</summary>
    [Required(ErrorMessage = "Укажите имя")]
    [StringLength(100, ErrorMessage = "Имя не длиннее 100 символов")]
    [Display(Name = "Отображаемое имя")]
    public string DisplayName { get; set; } = "";

    /// <summary>Пароль в открытом виде; в базе хранится только его хеш.</summary>
    [Required(ErrorMessage = "Укажите пароль")]
    [StringLength(100, MinimumLength = 4, ErrorMessage = "Пароль должен быть от 4 до 100 символов")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = "";

    /// <summary>Контрольный вопрос для восстановления пароля.</summary>
    [Required(ErrorMessage = "Выберите контрольный вопрос")]
    [StringLength(200)]
    [Display(Name = "Контрольный вопрос")]
    public string SecurityQuestion { get; set; } = "";

    /// <summary>Ответ на контрольный вопрос; хранится в виде хеша.</summary>
    [Required(ErrorMessage = "Укажите ответ")]
    [StringLength(200)]
    [Display(Name = "Ответ на вопрос")]
    public string SecurityAnswer { get; set; } = "";
}

/// <summary>Данные формы входа.</summary>
public class LoginViewModel
{
    /// <summary>Логин.</summary>
    [Required(ErrorMessage = "Укажите логин")]
    [StringLength(50)]
    [Display(Name = "Логин")]
    public string UserName { get; set; } = "";

    /// <summary>Пароль.</summary>
    [Required(ErrorMessage = "Укажите пароль")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = "";
}

/// <summary>
/// Данные восстановления пароля. Одна модель используется всеми тремя шагами:
/// сначала заполняется только логин, затем контроллер подставляет вопрос,
/// и на последнем шаге проверяются ответ и новый пароль.
/// </summary>
public class ForgotPasswordViewModel
{
    /// <summary>Логин пользователя.</summary>
    [Required(ErrorMessage = "Укажите логин")]
    [StringLength(50)]
    [Display(Name = "Логин")]
    public string UserName { get; set; } = "";

    /// <summary>Текст контрольного вопроса; заполняется контроллером.</summary>
    public string? Question { get; set; }

    /// <summary>Ответ на контрольный вопрос.</summary>
    [Required(ErrorMessage = "Укажите ответ")]
    [StringLength(200)]
    [Display(Name = "Ответ на контрольный вопрос")]
    public string SecurityAnswer { get; set; } = "";

    /// <summary>Новый пароль.</summary>
    [Required(ErrorMessage = "Укажите новый пароль")]
    [StringLength(100, MinimumLength = 4, ErrorMessage = "Пароль должен быть от 4 до 100 символов")]
    [DataType(DataType.Password)]
    [Display(Name = "Новый пароль")]
    public string NewPassword { get; set; } = "";
}