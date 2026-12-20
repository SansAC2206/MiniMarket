using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MiniMarket.Services;

/// <summary>
/// Фоновая служба, которая периодически удаляет давно отработанные заказы.
/// <para>
/// Любой <see cref="IHostedService"/> регистрируется как Singleton, поэтому
/// Scoped-зависимости (например, <see cref="OrderService"/> и его <c>AppDbContext</c>)
/// нельзя запрашивать в конструкторе — только внутри отдельного scope.
/// </para>
/// </summary>
public class OrderCleanupService : BackgroundService
{
    /// <summary>Пауза между проверками.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderCleanupService> _logger;

    /// <summary>Создаёт фоновую службу очистки заказов.</summary>
    public OrderCleanupService(IServiceScopeFactory scopeFactory, ILogger<OrderCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>Цикл очистки: выполняется, пока приложение не остановлено.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Создаём scope на одну итерацию: вместе с ним создаётся и закрывается DbContext.
                using var scope = _scopeFactory.CreateScope();
                var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();

                int deleted = await orderService.DeleteExpiredOrdersAsync(stoppingToken);

                if (deleted > 0)
                    _logger.LogInformation("Фоновая очистка: удалено устаревших заказов — {Count}.", deleted);
            }
            catch (OperationCanceledException)
            {
                // Приложение останавливается — выходим из цикла штатно.
                break;
            }
            catch (Exception ex)
            {
                // Сбой одной итерации не должен останавливать службу целиком.
                _logger.LogError(ex, "Ошибка фоновой очистки заказов.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}