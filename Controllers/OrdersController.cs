using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;

namespace MiniMarket.Controllers;

/// <summary>
/// Заказы: оформление, история покупателя, отслеживание и управление для сотрудников.
/// </summary>
[Authorize]
public class OrdersController : Controller
{
    /// <summary>Сколько дней после оформления доступен возврат доставленного заказа.</summary>
    private const int ReturnWindowDays = 14;
    private readonly CartService _cart;
    private readonly OrderService _orders;
    private readonly UserService _users;
    private readonly ProductService _products;
    private readonly NotificationService _notifications;
    private readonly StockNotificationService _stockNotifications;

    /// <summary>Создаёт контроллер заказов.</summary>
    public OrdersController(
        CartService cart,
        OrderService orders,
        UserService users,
        ProductService products,
        NotificationService notifications,
        StockNotificationService stockNotifications)
    {
        _cart = cart;
        _orders = orders;
        _users = users;
        _products = products;
        _notifications = notifications;
        _stockNotifications = stockNotifications;
    }

    /// <summary>Идентификатор текущего пользователя из cookie.</summary>
    /// <remarks>
    /// Класс помечен <c>[Authorize]</c>, а идентификатор всегда записывается в claims
    /// при входе (см. AccountController.SignInAsync), поэтому здесь он гарантированно есть.
    /// </remarks>
    private int CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("В claims текущего пользователя нет идентификатора.");

    /// <summary>Является ли текущий пользователь сотрудником магазина.</summary>
    private bool IsStaff() => User.IsInRole("Moderator") || User.IsInRole("Admin");

    // ─────────────────────────── Оформление ───────────────────────────

    /// <summary>Форма оформления заказа.</summary>
    [HttpGet]
    public IActionResult Checkout()
    {
        var items = _cart.GetItems();
        if (items.Count == 0)
            return RedirectToAction("Index", "Cart");

        return View(new CheckoutViewModel
        {
            Items = items,
            Total = items.Sum(i => i.Total),
            CustomerName = User.FindFirst("DisplayName")?.Value ?? "",
            PaymentMethod = "Наличными при получении"
        });
    }

    /// <summary>
    /// Оформляет заказ: списывает товары со склада, создаёт заказ и рассылает уведомления.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Checkout(CheckoutViewModel vm)
    {
        var items = _cart.GetItems();
        if (items.Count == 0)
            return RedirectToAction("Index", "Cart");

        if (!ModelState.IsValid)
            return CheckoutWithCart(vm, items);

        if (!PaymentMethods.All.Contains(vm.PaymentMethod))
        {
            ModelState.AddModelError(nameof(vm.PaymentMethod), "Выберите способ оплаты из списка");
            return CheckoutWithCart(vm, items);
        }

        foreach (var item in items)
        {
            var product = _products.GetBasic(item.ProductId);

            if (product == null)
            {
                ModelState.AddModelError("", $"Товар «{item.Name}» больше не продаётся");
                return CheckoutWithCart(vm, items);
            }

            if (product.Stock < item.Quantity)
            {
                ModelState.AddModelError("",
                    $"«{item.Name}»: на складе только {product.Stock} шт., а в корзине {item.Quantity}");
                return CheckoutWithCart(vm, items);
            }
        }

        var user = _users.FindById(CurrentUserId());
        if (user == null)
            return Unauthorized();

        // Запоминаем остатки до списания, чтобы затем понять,
        // какие уведомления нужно разослать.
        var stockBefore = items.ToDictionary(
            i => i.ProductId,
            i => _products.GetBasic(i.ProductId)?.Stock ?? 0);

        var (ok, order, error) = _orders.Checkout(
            user, items,
            vm.CustomerName, vm.CustomerPhone,
            vm.DeliveryAddress, vm.PaymentMethod,
            vm.Comment,
            clearCart: () => _cart.Clear(),
            decreaseStock: (productId, qty) => _products.DecreaseStock(productId, qty));

        if (!ok || order == null)
        {
            ModelState.AddModelError("", error ?? "Не удалось оформить заказ");
            return CheckoutWithCart(vm, items);
        }

        // Сотрудникам — новый заказ, покупателю — подтверждение.
        _notifications.AddToMany(
            _users.GetModsAndAdmins().Select(u => u.Id),
            $"Новый заказ #{order.Id} на {order.Total:N0} ₽",
            $"/Orders/Details/{order.Id}", "warning");

        _notifications.Add(
            user.Id,
            $"Ваш заказ #{order.Id} принят. Сумма: {order.Total:N0} ₽",
            "/Orders/My", "success");

        // Товары могли закончиться или уйти в распродажу — проверяем каждый.
        foreach (var item in items)
        {
            var stockAfter = _products.GetBasic(item.ProductId)?.Stock ?? 0;
            _stockNotifications.NotifyTransitions(
                item.ProductId, stockBefore[item.ProductId], stockAfter, item.Name);
        }

        return RedirectToAction(nameof(Success), new { id = order.Id });
    }

    /// <summary>Возвращает форму оформления с актуальным содержимым корзины.</summary>
    private IActionResult CheckoutWithCart(CheckoutViewModel vm, List<CartItem> items)
    {
        vm.Items = items;
        vm.Total = items.Sum(i => i.Total);
        return View(vm);
    }

    /// <summary>Страница успешного оформления заказа.</summary>
    [HttpGet]
    public IActionResult Success(int id)
    {
        var order = _orders.GetById(id);
        if (order == null)
            return NotFound();

        // Заказ видит только его владелец или сотрудник магазина.
        if (order.UserId != CurrentUserId() && !IsStaff())
            return Forbid();

        return View(order);
    }

    // ─────────────────────────── Просмотр ───────────────────────────

    /// <summary>
    /// Отслеживание заказа по коду — доступно без входа в систему.
    /// </summary>
    /// <remarks>
    /// Код состоит из 8 символов, поэтому подобрать его перебором практически
    /// невозможно. Тем не менее страница анонимная, и персональные данные
    /// (телефон, адрес) на неё выводить не следует — проверь разметку Track.cshtml.
    /// </remarks>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Track(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return View((Order?)null);

        return View(_orders.GetByTracking(code));
    }

    /// <summary>История заказов текущего пользователя.</summary>
    [HttpGet]
    public IActionResult My()
    {
        // Срок возврата передаём в представление, чтобы оно не дублировало
        // константу ReturnWindowDays.
        ViewBag.ReturnWindowDays = ReturnWindowDays;
        return View(_orders.GetForUser(CurrentUserId()));
    }

    /// <summary>Все заказы магазина (для сотрудников).</summary>
    [HttpGet, Authorize(Roles = RoleNames.Staff)]
    public IActionResult All() => View(_orders.GetAll());

    /// <summary>Подробности заказа (для сотрудников).</summary>
    [HttpGet, Authorize(Roles = RoleNames.Staff)]
    public IActionResult Details(int id)
    {
        var order = _orders.GetById(id);
        if (order == null)
            return NotFound();

        return View(order);
    }

    // ─────────────────────────── Изменение ───────────────────────────

    /// <summary>
    /// Меняет статус заказа и уведомляет покупателя.
    /// </summary>
    /// <remarks>
    /// Переход проверяется по таблице допустимых переходов (<see cref="OrderStatuses.NextFrom"/>),
    /// она же формирует список в форме. Товары возвращаются на склад только при
    /// отмене или возврате: при оформлении заказа они были списаны.
    /// </remarks>
    [HttpPost, Authorize(Roles = RoleNames.Staff), ValidateAntiForgeryToken]
    public IActionResult UpdateStatus(int id, string status)
    {
        var order = _orders.GetById(id);
        if (order == null)
            return NotFound();

        if (!OrderStatuses.CanTransition(order.Status, status))
        {
            TempData["Error"] = $"Из статуса «{order.Status}» нельзя перейти в «{status}».";
            return RedirectToAction(nameof(Details), new { id });
        }

        var oldStatus = order.Status;
        _orders.UpdateStatus(id, status);

        if (status is OrderStatuses.Cancelled or OrderStatuses.Returned)
            ReturnItemsToStock(order);

        _notifications.Add(
            order.UserId,
            $"Статус заказа #{id} изменён: «{oldStatus}» → «{status}»",
            "/Orders/My",
            status is OrderStatuses.Cancelled or OrderStatuses.Returned
                ? NotificationTypes.Warning
                : NotificationTypes.Success);

        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// Оформляет возврат доставленного заказа по инициативе покупателя.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RequestReturn(int id)
    {
        var order = _orders.GetById(id);

        // Чужой заказ для пользователя не существует.
        if (order == null || order.UserId != CurrentUserId())
            return NotFound();

        if (order.Status == OrderStatuses.Returned)
        {
            TempData["Error"] = "Возврат по этому заказу уже оформлен.";
            return RedirectToAction(nameof(My));
        }

        var daysSinceOrder = (DateTime.UtcNow - order.CreatedAt).TotalDays;

        if (order.Status != OrderStatuses.Delivered || daysSinceOrder > ReturnWindowDays)
        {
            TempData["Error"] =
                $"Возврат возможен только для доставленного заказа в течение {ReturnWindowDays} дней.";
            return RedirectToAction(nameof(My));
        }

        _orders.UpdateStatus(id, OrderStatuses.Returned);
        ReturnItemsToStock(order);

        _notifications.Add(
            order.UserId,
            $"Заказ #{id} оформлен на возврат. Товары возвращены на склад.",
            "/Orders/My", "info");

        return RedirectToAction(nameof(My));
    }

    /// <summary>
    /// Удаляет заказ (для сотрудников).
    /// </summary>
    /// <remarks>
    /// Если заказ ещё не дошёл до покупателя, его товары возвращаются на склад:
    /// иначе списание осталось бы «в никуда». Для доставленных, отменённых
    /// и возвращённых заказов движение товара уже завершено.
    /// </remarks>
    [HttpPost, Authorize(Roles = RoleNames.Staff), ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        var order = _orders.GetById(id);
        if (order == null)
            return RedirectToAction(nameof(All));

        if (order.Status is "Новый" or "В обработке" or "Отправлен")
            ReturnItemsToStock(order);

        _notifications.Add(
            order.UserId,
            $"Ваш заказ #{id} был удалён администрацией",
            "/Orders/My", "warning");

        _orders.Delete(id);
        return RedirectToAction(nameof(All));
    }

    /// <summary>
    /// Возвращает позиции заказа на склад и рассылает уведомления о переходах остатков.
    /// </summary>
    private void ReturnItemsToStock(Order order)
    {
        foreach (var item in order.Items)
        {
            var stockBefore = _products.GetBasic(item.ProductId)?.Stock ?? 0;
            _products.AdjustStock(item.ProductId, item.Quantity);
            var stockAfter = _products.GetBasic(item.ProductId)?.Stock ?? 0;

            _stockNotifications.NotifyTransitions(
                item.ProductId, stockBefore, stockAfter, item.ProductName);
        }
    }
}