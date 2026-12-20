using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Data;
using MiniMarket.Services;

// ─────────────────────────────────────────────────────────────────────────────
//  MiniMarket — точка входа приложения (ASP.NET Core MVC, .NET 10).
//
//  Здесь настраиваются:
//    • MVC и контейнер внедрения зависимостей (DI);
//    • подключение к базе данных SQLite через Entity Framework Core;
//    • аутентификация по cookie и серверные сессии;
//    • конвейер обработки HTTP-запросов (middleware).
// ─────────────────────────────────────────────────────────────────────────────

var builder = WebApplication.CreateBuilder(args);

// ─── MVC и HttpContext ───────────────────────────────────────────────────────

// Подключает контроллеры и Razor-представления (Views).
builder.Services.AddControllersWithViews();

// Даёт возможность получить HttpContext из любого сервиса — например, чтобы
// узнать текущего пользователя через HttpContext.User. Регистрируется как Singleton.
builder.Services.AddHttpContextAccessor();

// ─── База данных ─────────────────────────────────────────────────────────────

// Строка подключения берётся из appsettings.json, секция ConnectionStrings.
// Хардкодить её в коде нельзя: на разных машинах и окружениях путь к файлу БД
// и параметры подключения отличаются.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "В appsettings.json не задана строка подключения ConnectionStrings:DefaultConnection.");

// AddDbContext регистрирует AppDbContext как Scoped: один экземпляр на HTTP-запрос.
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString));

// ─── Сервисы прикладной логики ───────────────────────────────────────────────

// Все сервисы, работающие с AppDbContext или с сессией, регистрируются как Scoped —
// это совпадает со временем жизни DbContext и исключает его использование после dispose.
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<LikeService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<SupportService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<WaitlistService>();
builder.Services.AddScoped<StockNotificationService>();
builder.Services.AddScoped<CartService>();     // работает с ISession
builder.Services.AddScoped<CompareService>();  // работает с ISession

// ─── Фоновая служба ──────────────────────────────────────────────────────────

// Периодически удаляет просроченные заказы.
// ВАЖНО: HostedService всегда регистрируется как Singleton, поэтому он не должен
// запрашивать Scoped-сервисы (например, AppDbContext) в своём конструкторе —
// только внутри собственного scope через IServiceScopeFactory.
builder.Services.AddHostedService<OrderCleanupService>();

// ─── Аутентификация по cookie ────────────────────────────────────────────────

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".MiniMarket.Auth";
        options.Cookie.HttpOnly = true;   // cookie недоступна из JS — защита от XSS
        options.Cookie.SameSite = SameSiteMode.Lax;  // не отправляется при сторонних POST — защита от CSRF
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Secure при работе по HTTPS

        options.LoginPath = "/Account/Login";              // куда ведём неавторизованных
        options.AccessDeniedPath = "/Account/AccessDenied"; // куда ведём при нехватке прав

        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true; // срок продлевается, пока пользователь активен
        
        // Обычный запрос при отсутствии прав перенаправляем на форму входа
        // или на страницу «Доступ запрещён». AJAX-запрос (его выдаёт заголовок
        // X-Requested-With, который ставят наши скрипты) получает 401/403:
        // fetch следует за перенаправлением и вместо JSON забрал бы HTML формы,
        // из-за чего разбор ответа в скрипте падал бы.
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });

// ─── Сессии ──────────────────────────────────────────────────────────────────

// Сессия используется для корзины и списка сравнения у неавторизованного гостя
// (CartService, CompareService). Данные хранятся в памяти процесса: при перезапуске
// приложения гостевые корзины теряются — для учебного проекта это допустимо.
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".MiniMarket.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true; // без сессии корзина не работает, поэтому cookie обязательна
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.IdleTimeout = TimeSpan.FromHours(2);
});

var app = builder.Build();

// ─── Культура приложения ─────────────────────────────────────────────────────

// Задаём русскую культуру явно. Без этого берётся культура операционной системы,
// и на англоязычной машине цены и даты выводились бы в чужом формате.
var russianCulture = new CultureInfo("ru-RU");

// ВАЖНО: браузер всегда отправляет дробную часть числа через точку — так
// требует HTML для <input type="number">. По умолчанию русская культура ждёт
// запятую, поэтому цена из формы не прошла бы привязку к модели, а при выводе
// в поле value получалась бы строка «55000,00», которую браузер отбрасывает.
// Меняем разделитель на точку: разбор и вывод чисел совпадают с данными формы,
// а разделитель тысяч остаётся пробелом («55 000 ₽»).
russianCulture.NumberFormat.NumberDecimalSeparator = ".";

CultureInfo.DefaultThreadCurrentCulture = russianCulture;
CultureInfo.DefaultThreadCurrentUICulture = russianCulture;

// ─── Инициализация базы данных ───────────────────────────────────────────────

// Применяем неприменённые миграции и наполняем БД стартовыми данными.
// Ошибку здесь логируем и пробрасываем дальше: приложение не должно стартовать
// с неработающей базой и падать потом «где-то в середине».
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await SeedData.InitializeAsync(db);
        app.Logger.LogInformation("База данных готова: миграции применены, данные загружены.");
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex, "Не удалось инициализировать базу данных.");
        throw;
    }
}

// ─── Конвейер обработки запросов ─────────────────────────────────────────────

// Порядок middleware важен: сначала статика, затем маршрутизация, сессия,
// аутентификация и авторизация, и только потом — выполнение действия контроллера.
app.UseStaticFiles();      // отдаём wwwroot напрямую, минуя MVC
app.UseRouting();          // сопоставляем запрос с маршрутом
app.UseSession();          // должен идти до всего, что читает сессию
app.UseAuthentication();   // «кто ты»: разбираем cookie и заполняем HttpContext.User
app.UseAuthorization();    // «что тебе можно»: проверяем [Authorize] и роли

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();