namespace MiniMarket.Models;

/// <summary>
/// Названия ролей. Константы используются и в атрибутах <c>[Authorize(Roles = ...)]</c>,
/// и в проверках вида <c>User.IsInRole(...)</c>, поэтому опечатка в строке
/// становится ошибкой компиляции, а не отказом в доступе.
/// </summary>
public static class RoleNames
{
    /// <summary>Администратор: управление пользователями и ролями.</summary>
    public const string Admin = "Admin";

    /// <summary>Модератор: управление товарами, заказами и отзывами.</summary>
    public const string Moderator = "Moderator";

    /// <summary>Обычный покупатель.</summary>
    public const string User = "User";

    /// <summary>
    /// Роли сотрудников магазина — для атрибута <c>[Authorize(Roles = RoleNames.Staff)]</c>.
    /// </summary>
    public const string Staff = Moderator + "," + Admin;

    /// <summary>Роли, которые нельзя удалить из справочника.</summary>
    public static readonly string[] System = { Admin, Moderator, User };
}

/// <summary>Статусы заказа.</summary>
public static class OrderStatuses
{
    /// <summary>Заказ только что оформлен.</summary>
    public const string New = "Новый";

    /// <summary>Заказ собирается.</summary>
    public const string Processing = "В обработке";

    /// <summary>Заказ передан в доставку.</summary>
    public const string Shipped = "Отправлен";

    /// <summary>Заказ получен покупателем.</summary>
    public const string Delivered = "Доставлен";

    /// <summary>Заказ отменён, товары возвращены на склад.</summary>
    public const string Cancelled = "Отменён";

    /// <summary>Оформлен возврат, товары возвращены на склад.</summary>
    public const string Returned = "Возврат";

    /// <summary>
    /// Допустимые переходы между статусами: ключ — текущий статус,
    /// значение — статусы, в которые разрешено перейти.
    /// </summary>
    /// <remarks>
    /// Из «Доставлен» возможен только возврат: заказ уже получен покупателем,
    /// и отменить его нельзя — иначе товары вернулись бы на склад, оставаясь у покупателя.
    /// «Отменён» и «Возврат» — финальные, из них переходов нет.
    /// Шаг назад по цепочке доставки разрешён, чтобы сотрудник мог исправить ошибку.
    /// </remarks>
    private static readonly Dictionary<string, string[]> Transitions = new()
    {
        [New] = new[] { Processing, Cancelled },
        [Processing] = new[] { New, Shipped, Cancelled },
        [Shipped] = new[] { Processing, Delivered, Cancelled },
        [Delivered] = new[] { Returned }
    };

    /// <summary>
    /// Возвращает статусы, в которые можно перевести заказ из текущего.
    /// </summary>
    /// <param name="currentStatus">Текущий статус заказа.</param>
    /// <returns>Допустимые статусы; пустой список — заказ финальный.</returns>
    /// <remarks>
    /// Этот же метод формирует список в форме смены статуса, поэтому
    /// расхождение между формой и проверкой на сервере невозможно.
    /// </remarks>
    public static string[] NextFrom(string currentStatus) =>
        Transitions.TryGetValue(currentStatus, out var next) ? next : Array.Empty<string>();

    /// <summary>
    /// Проверяет, является ли статус финальным: из него нет переходов,
    /// а товары по заказу уже вернулись на склад.
    /// </summary>
    /// <param name="status">Проверяемый статус.</param>
    /// <remarks>
    /// Результат выводится из <see cref="NextFrom"/>, поэтому отдельного списка
    /// финальных статусов не нужно — расхождение между ними невозможно.
    /// </remarks>
    public static bool IsFinal(string status) => NextFrom(status).Length == 0;

    /// <summary>Проверяет, можно ли перевести заказ из одного статуса в другой.</summary>
    /// <param name="from">Текущий статус.</param>
    /// <param name="to">Целевой статус.</param>
    public static bool CanTransition(string from, string to) => NextFrom(from).Contains(to);
}

/// <summary>Типы уведомлений; значение попадает в CSS-класс и задаёт оформление.</summary>
public static class NotificationTypes
{
    /// <summary>Обычное сообщение.</summary>
    public const string Info = "info";

    /// <summary>Успешное действие.</summary>
    public const string Success = "success";

    /// <summary>Предупреждение (например, товар заканчивается).</summary>
    public const string Warning = "warning";
}

/// <summary>Способы оплаты, доступные при оформлении заказа.</summary>
public static class PaymentMethods
{
    /// <summary>Оплата при получении.</summary>
    public const string Cash = "Наличными при получении";

    /// <summary>Оплата картой на сайте.</summary>
    public const string Card = "Картой онлайн";

    /// <summary>Оплата через систему быстрых платежей.</summary>
    public const string Sbp = "СБП (по QR-коду)";

    /// <summary>Способ оплаты, выбранный в форме по умолчанию.</summary>
    public const string Default = Cash;

    /// <summary>Все способы — для выпадающего списка в форме оформления.</summary>
    public static readonly string[] All = { Cash, Card, Sbp };
}