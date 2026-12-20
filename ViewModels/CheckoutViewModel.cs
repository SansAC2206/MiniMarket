using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using MiniMarket.Models;

namespace MiniMarket.ViewModels;

/// <summary>Данные формы оформления заказа.</summary>
public class CheckoutViewModel
{
    /// <summary>Имя получателя.</summary>
    [Required(ErrorMessage = "Укажите имя")]
    [StringLength(100)]
    [Display(Name = "Имя получателя")]
    public string CustomerName { get; set; } = "";

    /// <summary>Контактный телефон.</summary>
    [Required(ErrorMessage = "Укажите телефон")]
    [Phone(ErrorMessage = "Некорректный телефон")]
    [StringLength(20)]
    [Display(Name = "Телефон")]
    public string CustomerPhone { get; set; } = "";

    /// <summary>Адрес доставки.</summary>
    [Required(ErrorMessage = "Укажите адрес доставки")]
    [StringLength(300)]
    [Display(Name = "Адрес доставки")]
    public string DeliveryAddress { get; set; } = "";

    /// <summary>Выбранный способ оплаты.</summary>
    [Required(ErrorMessage = "Выберите способ оплаты")]
    [StringLength(100)]
    [Display(Name = "Способ оплаты")]
    public string PaymentMethod { get; set; } = "";

    /// <summary>Комментарий к заказу.</summary>
    [StringLength(500)]
    [Display(Name = "Комментарий к заказу")]
    public string? Comment { get; set; }

    /// <summary>
    /// Содержимое корзины. Заполняется контроллером из актуальных данных,
    /// поэтому из формы не принимается: иначе сумму заказа можно было бы подменить.
    /// </summary>
    [BindNever]
    public List<CartItem> Items { get; set; } = new();

    /// <summary>Итоговая сумма заказа; также заполняется контроллером.</summary>
    [BindNever]
    public decimal Total { get; set; }
}