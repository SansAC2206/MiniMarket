using Microsoft.EntityFrameworkCore;
using MiniMarket.Models;

namespace MiniMarket.Data;

/// <summary>
/// Контекст Entity Framework Core: доступ к таблицам приложения и правила их связей.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Свойства DbSet инициализируются значением null!, чтобы компилятор не выдавал
    // предупреждение CS8618: фактически их заполняет сам EF Core при создании контекста.
    // Имена свойств задают имена таблиц, поэтому переименовывать их нельзя без миграции.

    /// <summary>Пользователи.</summary>
    public DbSet<User> Users { get; set; } = null!;

    /// <summary>Справочник ролей.</summary>
    public DbSet<Role> Roles { get; set; } = null!;

    /// <summary>Каталог товаров.</summary>
    public DbSet<Product> Products { get; set; } = null!;

    /// <summary>Отзывы на товары.</summary>
    public DbSet<Review> Reviews { get; set; } = null!;

    /// <summary>Лайки товаров.</summary>
    public DbSet<Like> Likes { get; set; } = null!;

    /// <summary>Заказы.</summary>
    public DbSet<Order> Orders { get; set; } = null!;

    /// <summary>Позиции заказов.</summary>
    public DbSet<OrderItem> OrderItems { get; set; } = null!;

    /// <summary>Уведомления пользователей.</summary>
    public DbSet<Notification> Notifications { get; set; } = null!;

    /// <summary>Лист ожидания товаров.</summary>
    public DbSet<WaitlistEntry> Waitlist { get; set; } = null!;

    /// <summary>Сообщения чата поддержки.</summary>
    public DbSet<ChatMessage> ChatMessages { get; set; } = null!;

    /// <summary>Корзины авторизованных пользователей.</summary>
    public DbSet<UserCartItem> UserCartItems { get; set; } = null!;

    /// <summary>Списки сравнения авторизованных пользователей.</summary>
    public DbSet<UserCompareItem> UserCompareItems { get; set; } = null!;

    /// <summary>
    /// Задаёт связи, индексы и правила удаления записей.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ─── Пользователи и роли ─────────────────────────────────────────────

        // Логин уникален на уровне базы: проверка в коде не защищает от гонки,
        // когда два одинаковых логина регистрируются одновременно.
        modelBuilder.Entity<User>().HasIndex(u => u.UserName).IsUnique();

        // Названия ролей в справочнике также не должны повторяться.
        modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();

        // ─── Товары, отзывы, лайки ───────────────────────────────────────────

        // Каталог фильтруется по категории.
        modelBuilder.Entity<Product>().HasIndex(p => p.Category);

        // Удаление товара удаляет его отзывы и лайки: без товара они бессмысленны.
        modelBuilder.Entity<Review>()
            .HasOne(r => r.Product)
            .WithMany(p => p.Reviews)
            .HasForeignKey(r => r.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Like>()
            .HasOne(l => l.Product)
            .WithMany(p => p.Likes)
            .HasForeignKey(l => l.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Один пользователь может поставить товару только один лайк.
        modelBuilder.Entity<Like>().HasIndex(l => new { l.UserId, l.ProductId }).IsUnique();

        // ─── Заказы ──────────────────────────────────────────────────────────

        // Позиции удаляются вместе с заказом. Обратной навигации OrderItem.Order
        // намеренно нет: она создала бы цикл при сериализации заказа в JSON.
        modelBuilder.Entity<Order>()
            .HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>().HasIndex(o => o.UserId);     // список «Мои заказы»
        modelBuilder.Entity<Order>().HasIndex(o => o.CreatedAt);  // фоновая очистка просроченных заказов

        // ─── Прочие пользовательские данные ──────────────────────────────────

        modelBuilder.Entity<Notification>().HasIndex(n => n.UserId);
        modelBuilder.Entity<ChatMessage>().HasIndex(c => c.UserId);

        // Один товар — одна запись в корзине, в сравнении и в листе ожидания.
        modelBuilder.Entity<UserCartItem>()
            .HasIndex(c => new { c.UserId, c.ProductId }).IsUnique();
        modelBuilder.Entity<UserCompareItem>()
            .HasIndex(c => new { c.UserId, c.ProductId }).IsUnique();
        modelBuilder.Entity<WaitlistEntry>()
            .HasIndex(w => new { w.UserId, w.ProductId }).IsUnique();
    }
}