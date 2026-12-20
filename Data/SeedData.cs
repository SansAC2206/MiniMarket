using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Models;

namespace MiniMarket.Data;

/// <summary>
/// Стартовое наполнение базы данных: роли, демонстрационные пользователи и каталог товаров.
/// Вызывается из Program.cs после применения миграций.
/// </summary>
public static class SeedData
{
    /// <summary>
    /// Заполняет базу, если соответствующие таблицы пусты.
    /// Повторный вызов безопасен: существующие данные не дублируются.
    /// </summary>
    /// <param name="db">Контекст базы данных.</param>
    public static async Task InitializeAsync(AppDbContext db)
    {
        await SeedRolesAsync(db);
        await SeedUsersAsync(db);
        await SeedProductsAsync(db);
    }

    /// <summary>Добавляет справочник ролей системы.</summary>
    private static async Task SeedRolesAsync(AppDbContext db)
    {
        if (await db.Roles.AnyAsync())
            return;

        db.Roles.AddRange(
            new Role { Name = "Admin" },
            new Role { Name = "Moderator" },
            new Role { Name = "User" });

        await db.SaveChangesAsync();
    }

    /// <summary>Создаёт демонстрационные учётные записи трёх уровней доступа.</summary>
    private static async Task SeedUsersAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        var hasher = new PasswordHasher<User>();

        // Пароли и ответы на контрольный вопрос сохраняются только в виде хеша.
        // Логины и пароли приведены в отчёте и нужны лишь для проверки работы системы.
        db.Users.AddRange(
            CreateUser(hasher, "admin", "Администратор", "admin123", "admin", "Admin"),
            CreateUser(hasher, "moder", "Модератор", "moder123", "moder", "Moderator"),
            CreateUser(hasher, "user", "Иван Покупатель", "user123", "user", "User"));

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Создаёт пользователя с хешированным паролем и хешированным ответом
    /// на контрольный вопрос.
    /// </summary>
    /// <param name="hasher">Хешер паролей ASP.NET Core Identity.</param>
    /// <param name="userName">Логин.</param>
    /// <param name="displayName">Отображаемое имя.</param>
    /// <param name="password">Пароль в открытом виде (будет захеширован).</param>
    /// <param name="securityAnswer">Ответ на вопрос (будет захеширован).</param>
    /// <param name="role">Единственная роль пользователя.</param>
    private static User CreateUser(
        PasswordHasher<User> hasher,
        string userName,
        string displayName,
        string password,
        string securityAnswer,
        string role)
    {
        var user = new User
        {
            UserName = userName,
            DisplayName = displayName,
            Roles = new List<string> { role },
            SecurityQuestion = "Город, где вы родились?"
        };

        user.PasswordHash = hasher.HashPassword(user, password);
        user.SecurityAnswerHash = hasher.HashPassword(user, securityAnswer);

        return user;
    }

    /// <summary>Заполняет каталог товаров.</summary>
    private static async Task SeedProductsAsync(AppDbContext db)
    {
        if (await db.Products.AnyAsync())
            return;

        // Изображения загружаются по внешним ссылкам, поэтому для показа
        // демонстрации нужен доступ в интернет.
        db.Products.AddRange(
            // ── Ноутбуки ──
            new Product
            {
                Name = "Ноутбук ASUS Vivobook",
                Description = "15.6\", i5, 16GB RAM, SSD 512GB",
                Price = 55000m,
                Category = "Ноутбуки",
                Stock = 10,
                ImageUrl = "https://images.unsplash.com/photo-1496181133206-80ce9b88a853?w=500&q=80"
            },
            new Product
            {
                Name = "Ноутбук Lenovo IdeaPad",
                Description = "14\", Ryzen 5, 8GB RAM",
                Price = 48000m,
                Category = "Ноутбуки",
                Stock = 5,
                ImageUrl = "https://images.unsplash.com/photo-1588872657578-7efd1f1555ed?w=500&q=80"
            },

            // ── Периферия ──
            new Product
            {
                Name = "Мышь Logitech G102",
                Description = "Игровая, 8000 DPI, RGB",
                Price = 1500m,
                Category = "Периферия",
                Stock = 20,
                ImageUrl = "https://images.unsplash.com/photo-1527814050087-3793815479db?w=500&q=80"
            },
            new Product
            {
                Name = "Мышь Razer DeathAdder",
                Description = "Эргономичная, 16000 DPI",
                Price = 4500m,
                Category = "Периферия",
                Stock = 12,
                ImageUrl = "https://images.unsplash.com/photo-1615663245857-ac93bb7c39e7?w=500&q=80"
            },
            new Product
            {
                Name = "Клавиатура Redragon",
                Description = "Механическая, синие свитчи",
                Price = 3500m,
                Category = "Периферия",
                Stock = 8,
                ImageUrl = "https://images.unsplash.com/photo-1595225476474-87563907a212?w=500&q=80"
            },
            new Product
            {
                Name = "Клавиатура Logitech MX Keys",
                Description = "Беспроводная, мембранная, для работы",
                Price = 9000m,
                Category = "Периферия",
                Stock = 15,
                ImageUrl = "https://images.unsplash.com/photo-1587829741301-dc798b83add3?w=500&q=80"
            },

            // ── Мониторы ──
            new Product
            {
                Name = "Монитор LG 27\"",
                Description = "IPS, 144 Гц, 1ms",
                Price = 18000m,
                Category = "Мониторы",
                Stock = 2,
                ImageUrl = "https://images.unsplash.com/photo-1527443224154-c4a3942d3acf?w=500&q=80"
            },
            new Product
            {
                Name = "Монитор Dell UltraSharp",
                Description = "27\", 4K, идеальная цветопередача",
                Price = 35000m,
                Category = "Мониторы",
                Stock = 4,
                ImageUrl = "https://images.unsplash.com/photo-1586210579191-33b45e38fa2c?w=500&q=80"
            },

            // ── Аудио ──
            new Product
            {
                Name = "Наушники HyperX",
                Description = "Игровые, 7.1, микрофон",
                Price = 7000m,
                Category = "Аудио",
                Stock = 1,
                ImageUrl = "https://images.unsplash.com/photo-1618366712010-f4ae9c647dcb?w=500&q=80"
            },
            new Product
            {
                Name = "Наушники Sony WH-1000XM4",
                Description = "Беспроводные, шумоподавление",
                Price = 25000m,
                Category = "Аудио",
                Stock = 6,
                ImageUrl = "https://images.unsplash.com/photo-1613040809024-b4ef7ba99bc3?w=500&q=80"
            },
            new Product
            {
                Name = "Микрофон HyperX QuadCast",
                Description = "USB, для стримов, с антивибрацией",
                Price = 12000m,
                Category = "Аудио",
                Stock = 3,
                ImageUrl = "https://images.unsplash.com/photo-1590602847861-f357a9332bbc?w=500&q=80"
            },

            // ── Аксессуары ──
            new Product
            {
                Name = "Коврик для мыши",
                Description = "Большой, тканевый, с подсветкой",
                Price = 1500m,
                Category = "Аксессуары",
                Stock = 30,
                ImageUrl = "https://images.unsplash.com/photo-1616469829581-73993eb86b02?w=500&q=80"
            },
            new Product
            {
                Name = "Подставка для ноутбука",
                Description = "Алюминиевая, регулируемая",
                Price = 2500m,
                Category = "Аксессуары",
                Stock = 18,
                ImageUrl = "https://images.unsplash.com/photo-1611186871348-b1ce696e52c9?w=500&q=80"
            },
            new Product
            {
                Name = "Веб-камера Logitech C920",
                Description = "Full HD 1080p, встроенные микрофоны",
                Price = 6000m,
                Category = "Аксессуары",
                Stock = 10,
                ImageUrl = "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcSTojUYjFhshSTn4xGeF7LZh0T0Zzkq7BoEujZnATypeg&s"
            },

            // ── Комплектующие ──
            new Product
            {
                Name = "Внешний SSD Samsung T7",
                Description = "1TB, USB 3.2, скорость 1050 МБ/с",
                Price = 13000m,
                Category = "Комплектующие",
                Stock = 7,
                ImageUrl = "https://avatars.mds.yandex.net/get-mpic/21028083/2a0000019f94004dc50b4fff745a1e37f9cb/orig"
            });

        await db.SaveChangesAsync();
    }
}