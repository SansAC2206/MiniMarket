using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMarket.Models;
using MiniMarket.Services;
using MiniMarket.ViewModels;

namespace MiniMarket.Controllers;

/// <summary>
/// Управление каталогом: список, создание, правка, удаление товаров и склад.
/// Доступно модераторам и администраторам.
/// </summary>
[Authorize(Roles = RoleNames.Staff)]
public class ProductsController : Controller
{
    /// <summary>Допустимые расширения загружаемых изображений.</summary>
    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>Максимальный размер загружаемого изображения — 5 МБ.</summary>
    private const long MaxImageSize = 5 * 1024 * 1024;

    private readonly ProductService _products;
    private readonly StockNotificationService _stockNotifications;
    private readonly IWebHostEnvironment _environment;

    /// <summary>Создаёт контроллер управления каталогом.</summary>
    public ProductsController(
        ProductService products,
        StockNotificationService stockNotifications,
        IWebHostEnvironment environment)
    {
        _products = products;
        _stockNotifications = stockNotifications;
        _environment = environment;
    }

    // ─────────────────────────── Список ───────────────────────────

    /// <summary>Список товаров с фильтром по категории.</summary>
    [HttpGet]
    public IActionResult Index(string? category) => View(new AdminProductsViewModel
    {
        Products = _products.GetByCategory(category),
        Categories = _products.GetAllCategories(),
        SelectedCategory = category
    });

    // ─────────────────────── Создание и правка ───────────────────────

    /// <summary>Форма создания товара.</summary>
    [HttpGet]
    public IActionResult Create() => View("Form", NewForm());

    /// <summary>Создаёт товар вместе с загруженным изображением.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel vm)
    {
        if (!ModelState.IsValid)
            return FormWithErrors(vm);

        // Изображение сохраняем только после проверки модели,
        // чтобы не оставлять файл на диске при ошибке валидации.
        string? imageUrl = null;
        if (vm.ImageFile is { Length: > 0 })
        {
            imageUrl = await TryUploadImageAsync(vm.ImageFile);
            if (imageUrl == null)
                return FormWithErrors(vm);
        }

        _products.Create(vm.Name, vm.Description, vm.Price, vm.Category, vm.Stock, imageUrl);
        TempData["Message"] = $"Товар «{vm.Name}» добавлен";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Форма правки существующего товара.</summary>
    [HttpGet]
    public IActionResult Edit(int id)
    {
        var product = _products.GetBasic(id);
        if (product == null)
            return NotFound();

        return View("Form", new ProductFormViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Category = product.Category,
            Stock = product.Stock,
            ImageUrl = product.ImageUrl,
            AllCategories = _products.GetAllCategories()
        });
    }

    /// <summary>Сохраняет изменения товара и рассылает уведомления о переходе остатка.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductFormViewModel vm)
    {
        if (!vm.Id.HasValue)
            return BadRequest();

        if (!ModelState.IsValid)
            return FormWithErrors(vm);

        var existing = _products.GetBasic(vm.Id.Value);
        if (existing == null)
            return NotFound();

        var stockBefore = existing.Stock;

        // Если новое изображение не загружено, сохраняем прежний адрес.
        var imageUrl = vm.ImageUrl;
        if (vm.ImageFile is { Length: > 0 })
        {
            imageUrl = await TryUploadImageAsync(vm.ImageFile);
            if (imageUrl == null)
                return FormWithErrors(vm);
        }

        _products.Update(vm.Id.Value, vm.Name, vm.Description, vm.Price, vm.Category, imageUrl);
        _products.SetStock(vm.Id.Value, vm.Stock);

        // Читаем фактический остаток: SetStock ограничивает отрицательные значения нулём.
        var stockAfter = _products.GetBasic(vm.Id.Value)?.Stock ?? stockBefore;
        _stockNotifications.NotifyTransitions(vm.Id.Value, stockBefore, stockAfter, vm.Name);

        TempData["Message"] = $"Товар «{vm.Name}» обновлён";
        return RedirectToAction(nameof(Index));
    }

    // ─────────────────────────── Удаление ───────────────────────────

    /// <summary>
    /// Удаляет товар.
    /// </summary>
    /// <remarks>
    /// Связанные записи (отзывы, лайки, корзины, сравнение, лист ожидания)
    /// очищает <see cref="ProductService.Delete"/>.
    /// </remarks>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        var product = _products.GetBasic(id);
        if (product == null)
            return NotFound();

        _products.Delete(id);
        TempData["Message"] = $"Товар «{product.Name}» удалён";
        return RedirectToAction(nameof(Index));
    }

    // ─────────────────────────── Склад ───────────────────────────

    /// <summary>Изменяет остаток товара на указанную величину.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult AdjustStock(int productId, int delta)
    {
        var product = _products.GetBasic(productId);
        if (product == null)
            return NotFound();

        var stockBefore = product.Stock;
        _products.AdjustStock(productId, delta);

        return StockResult(productId, stockBefore, product.Name);
    }

    /// <summary>Устанавливает точный остаток товара.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetStock(int productId, int stock)
    {
        var product = _products.GetBasic(productId);
        if (product == null)
            return NotFound();

        var stockBefore = product.Stock;
        _products.SetStock(productId, stock);

        return StockResult(productId, stockBefore, product.Name);
    }

    // ─────────────────────── Вспомогательные методы ───────────────────────

    /// <summary>Пустая форма создания товара со списком существующих категорий.</summary>
    private ProductFormViewModel NewForm() =>
        new() { AllCategories = _products.GetAllCategories() };

    /// <summary>Возвращает форму товара с восстановленным списком категорий.</summary>
    private IActionResult FormWithErrors(ProductFormViewModel vm)
    {
        vm.AllCategories = _products.GetAllCategories();
        return View("Form", vm);
    }

    /// <summary>
    /// Формирует JSON-ответ об изменении остатка и рассылает уведомления.
    /// </summary>
    private IActionResult StockResult(int productId, int stockBefore, string productName)
    {
        var updated = _products.GetBasic(productId)!;

        _stockNotifications.NotifyTransitions(productId, stockBefore, updated.Stock, productName);

        return Json(new
        {
            stock = updated.Stock,
            isDiscounted = updated.IsDiscounted,
            discountPercent = Product.DiscountPercentValue,
            effectivePrice = updated.EffectivePrice,
            basePrice = updated.Price
        });
    }

    /// <summary>
    /// Сохраняет загруженное изображение в <c>wwwroot/images/products</c>.
    /// </summary>
    /// <param name="file">Загруженный файл.</param>
    /// <returns>
    /// Относительный адрес файла, либо null, если файл отклонён —
    /// в этом случае в ModelState уже добавлено сообщение об ошибке.
    /// </returns>
    private async Task<string?> TryUploadImageAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!AllowedImageExtensions.Contains(extension))
        {
            ModelState.AddModelError(
                nameof(ProductFormViewModel.ImageFile),
                "Допустимы только изображения в форматах JPG, PNG или WEBP.");
            return null;
        }

        if (file.Length > MaxImageSize)
        {
            ModelState.AddModelError(
                nameof(ProductFormViewModel.ImageFile),
                "Размер файла не должен превышать 5 МБ.");
            return null;
        }

        // Путь берём из WebRootPath, а не из текущего каталога процесса:
        // после публикации они не совпадают, и файл попал бы мимо wwwroot.
        var webRoot = _environment.WebRootPath
                      ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var uploadsFolder = Path.Combine(webRoot, "images", "products");
        Directory.CreateDirectory(uploadsFolder);

        // Имя генерируем заново: имя от пользователя может совпасть с чужим файлом
        // или содержать недопустимые символы.
        var fileName = Guid.NewGuid().ToString() + extension;
        var filePath = Path.Combine(uploadsFolder, fileName);

        using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        return "/images/products/" + fileName;
    }
}