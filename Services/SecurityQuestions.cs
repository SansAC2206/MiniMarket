namespace MiniMarket.Services;

/// <summary>
/// Контрольные вопросы, доступные при регистрации и восстановлении пароля.
/// </summary>
public static class SecurityQuestions
{
    /// <summary>Доступные вопросы.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Девичья фамилия матери?",
        "Имя первого питомца?",
        "Город, где вы родились?",
        "Ваш любимый фильм?",
        "Марка первой машины?"
    };
}