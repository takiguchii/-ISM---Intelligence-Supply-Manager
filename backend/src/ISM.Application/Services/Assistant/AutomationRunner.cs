using System.Globalization;
using System.Text.Json;
using ISM.Application.Interfaces.Assistant;
using ISM.Domain.Interfaces;
using ISM.Domain.Modules.Assistant.Entities;
using ISM.Domain.Modules.Assistant.Enums;
using ISM.Domain.Modules.Orders;
using ISM.Domain.Modules.System.Entities;
using ISM.Domain.Modules.System.Enums;

namespace ISM.Application.Services.Assistant;

public sealed class AutomationRunner(
    IAutomationRepository repository,
    ISystemAlertRepository alerts,
    TimeProvider clock,
    IOrderRepository? orders = null,
    IProductRepository? products = null,
    IDishRepository? dishes = null) : IAutomationRunner
{
    public async Task<int> RunDueAsync(int restaurantId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await repository.ExpireAsync(restaurantId, now, cancellationToken);
        var due = await repository.GetDueAsync(restaurantId, now, cancellationToken);
        var executed = 0;
        foreach (var policy in due)
        {
            var scheduledAt = policy.NextRunAtUtc;
            if (!await repository.TryClaimAsync(policy, now, cancellationToken)) continue;

            if (policy.ActionType.Equals("alertOnRevenueTarget", StringComparison.OrdinalIgnoreCase) && orders != null)
            {
                if (decimal.TryParse(policy.Target, NumberStyles.Any, CultureInfo.InvariantCulture, out var targetRevenue))
                {
                    var today = now.Date;
                    var allOrders = await orders.GetAllAsync(restaurantId, cancellationToken);
                    var todaySales = allOrders
                        .Where(o => o.Status == OrderStatus.Paid && o.PaidAtUtc.HasValue && o.PaidAtUtc.Value >= today)
                        .SelectMany(o => o.Items)
                        .Sum(i => i.Quantity * i.UnitPrice);

                    if (todaySales >= targetRevenue)
                    {
                        var alert = new SystemAlert
                        {
                            RestaurantId = restaurantId,
                            AlertType = SystemAlertType.StockBelowMinimum,
                            Severity = AlertSeverity.Info,
                            Title = "Meta de Faturamento Atingida!",
                            Message = $"Parabéns! O faturamento de hoje atingiu R$ {todaySales:N2}, alcançando a meta configurada de R$ {targetRevenue:N2}.",
                            GeneratedAtUtc = now
                        };
                        await alerts.CreateAsync(alert, cancellationToken);
                        policy.NextRunAtUtc = today.AddDays(1);
                        await repository.SaveAsync(cancellationToken);
                    }
                }
            }
            else if (policy.ActionType.Equals("alertOnStockLimit", StringComparison.OrdinalIgnoreCase) && products != null)
            {
                var parts = policy.Target.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out var prodId) && decimal.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var targetLimit))
                {
                    var product = await products.GetByIdAsync(prodId, cancellationToken);
                    if (product is not null && product.CurrentQuantity <= targetLimit)
                    {
                        var alert = new SystemAlert
                        {
                            RestaurantId = restaurantId,
                            AlertType = SystemAlertType.StockBelowMinimum,
                            Severity = AlertSeverity.Warning,
                            Title = $"Estoque no limite: {product.Name}",
                            Message = $"O item {product.Name} atingiu {product.CurrentQuantity} {product.Unit}, estando no limite configurado de {targetLimit} {product.Unit}.",
                            ReferenceEntityType = "Product",
                            ReferenceEntityId = product.Id,
                            GeneratedAtUtc = now
                        };
                        await alerts.CreateAsync(alert, cancellationToken);
                        policy.NextRunAtUtc = now.AddHours(4);
                        await repository.SaveAsync(cancellationToken);
                    }
                }
            }
            else if (policy.ActionType.Equals("alertOnCmvDefasagem", StringComparison.OrdinalIgnoreCase) && dishes != null)
            {
                var parts = policy.Target.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out var dishId) && decimal.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var targetCmv))
                {
                    var dish = await dishes.GetDishByIdAsync(dishId, cancellationToken);
                    if (dish is not null && dish.Price > 0m)
                    {
                        var cost = dish.Ingredients.Count > 0 ? dish.Ingredients.Sum(i => i.Quantity * (i.Product?.AverageCost ?? 0m)) : dish.Cost;
                        var currentCmv = cost / dish.Price * 100m;
                        if (currentCmv >= targetCmv)
                        {
                            var alert = new SystemAlert
                            {
                                RestaurantId = restaurantId,
                                AlertType = SystemAlertType.DishCmvDefasagem,
                                Severity = AlertSeverity.Warning,
                                Title = $"Defasagem de CMV: {dish.Name}",
                                Message = $"O prato {dish.Name} atingiu CMV de {currentCmv:N1}%, ultrapassando o limite configurado de {targetCmv:N1}%.",
                                ReferenceEntityType = "Dish",
                                ReferenceEntityId = dish.Id,
                                GeneratedAtUtc = now
                            };
                            await alerts.CreateAsync(alert, cancellationToken);
                            policy.NextRunAtUtc = now.AddHours(4);
                            await repository.SaveAsync(cancellationToken);
                        }
                    }
                }
            }

            var key = $"policy:{policy.Id}:scheduled:{scheduledAt.Ticks}";
            var started = now;
            var evidence = await BuildEvidenceAsync(policy, restaurantId, cancellationToken);
            await repository.AddRunAsync(new AutomationRun
            {
                RestaurantId = restaurantId, PolicyId = policy.Id, Status = AutomationRunStatus.Simulated,
                IdempotencyKey = key, ScheduledAtUtc = scheduledAt, StartedAtUtc = started,
                FinishedAtUtc = clock.GetUtcNow().UtcDateTime,
                Reason = policy.Mode == AutomationMode.DryRun
                    ? "Execução simulada em dry-run; nenhuma mutação ou chamada externa foi realizada."
                    : "Política ativa de monitoramento; verificação concluída e registrada.",
                EvidenceJson = JsonSerializer.Serialize(evidence), CorrelationId = Guid.NewGuid().ToString("N")
            }, cancellationToken);
            executed++;
        }
        return executed;
    }

    private async Task<object> BuildEvidenceAsync(AutomationPolicy policy, int restaurantId, CancellationToken cancellationToken)
    {
        if (policy.ActionType.Equals("scanalerts", StringComparison.OrdinalIgnoreCase))
        {
            var page = await alerts.GetPagedAsync(restaurantId, 1, 1, isDismissed: false, cancellationToken: cancellationToken);
            return new { source = "SystemAlert", observedAtUtc = clock.GetUtcNow().UtcDateTime, unreadOrActiveAlerts = page.TotalCount, target = policy.Target };
        }

        return new
        {
            source = "PolicySchedule",
            observedAtUtc = clock.GetUtcNow().UtcDateTime,
            specialist = policy.Specialist,
            action = policy.ActionType,
            target = policy.Target,
            note = "Ações mutáveis permanecem bloqueadas nesta etapa."
        };
    }
}
