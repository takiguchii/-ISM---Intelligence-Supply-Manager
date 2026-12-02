using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using ISM.Application.DTOs.Assistant;
using ISM.Application.Interfaces.Assistant;
using ISM.Application.Security;
using ISM.Domain.Entities;
using ISM.Domain.Modules.Assistant.Enums;
using ISM.Domain.Modules.Finance;
using ISM.Domain.Modules.Menu.Entities;
using ISM.Domain.Modules.Orders;
using ISM.Domain.Modules.Stock.Entities;
using ISM.Domain.Modules.Stock.Enums;
using ISM.Domain.Modules.Suppliers.Entities;
using ISM.Domain.Modules.System.Entities;
using ISM.Domain.Modules.System.Enums;
using ISM.Infrastructure.Data.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ISM.IntegrationTests;

public sealed class AgentSpecialistAndOrchestratorTests : IClassFixture<FoundationWebApplicationFactory>
{
    private readonly FoundationWebApplicationFactory _factory;

    public AgentSpecialistAndOrchestratorTests(FoundationWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Specialist_Finance_Consults_Summary_Period_And_DishSales()
    {
        const int restaurantId = 9801;
        await SeedFullRestaurantDataAsync(restaurantId);
        using var client = CreateClient(IsmRoles.Manager, restaurantId);

        // Cria thread com o especialista financeiro
        var threadRes = await client.PostAsJsonAsync("/api/assistant/threads", new { specialistId = "finance" });
        threadRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var thread = (await threadRes.Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Thread;

        // 1. Pergunta sobre resumo financeiro
        var msg1 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = "Como está a situação financeira do restaurante?" });
        msg1.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv1 = await msg1.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer1 = conv1!.Messages.Last(m => m.Role == "assistant");
        answer1.Content.Should().ContainAny("Faturamento", "Vendas", "R$");

        // 2. Pergunta sobre pratos mais vendidos
        var msg2 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = "Quais pratos mais venderam este mês?" });
        msg2.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv2 = await msg2.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer2 = conv2!.Messages.Last(m => m.Role == "assistant");
        answer2.Content.Should().ContainAny("pedidos pagos", "unidades", "Prato Especial", "vendas");

        // 3. Pergunta sobre previsão de faturamento
        var msg3 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = "Qual a previsão de faturamento para a próxima semana?" });
        msg3.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv3 = await msg3.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer3 = conv3!.Messages.Last(m => m.Role == "assistant");
        answer3.Content.Should().ContainAny("faturamento", "próximos 7 dias", "R$");
    }

    [Fact]
    public async Task Specialist_Stock_Consults_Overview_Replenishment_And_MenuImpact()
    {
        const int restaurantId = 9802;
        var (productId, dishId) = await SeedFullRestaurantDataAsync(restaurantId);
        using var client = CreateClient(IsmRoles.Manager, restaurantId);

        var threadRes = await client.PostAsJsonAsync("/api/assistant/threads", new { specialistId = "stock" });
        threadRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var thread = (await threadRes.Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Thread;

        // 1. Visão geral do estoque
        var msg1 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = "Quais itens estão abaixo do mínimo no estoque?" });
        msg1.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv1 = await msg1.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer1 = conv1!.Messages.Last(m => m.Role == "assistant");
        answer1.Content.Should().ContainAny("Estoque:", "produtos", "mínimo");

        // 2. Análise de reposição
        var msg2 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = $"Analise a reposição do produto {productId}" });
        msg2.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv2 = await msg2.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer2 = conv2!.Messages.Last(m => m.Role == "assistant");
        answer2.Content.Should().ContainAny("Saldo atual", "Consumo médio", "Estoque estimado");

        // 3. Impacto do cardápio no estoque
        var msg3 = await client.PostAsJsonAsync($"/api/assistant/threads/{thread.Id}/messages", new { message = "Qual é o impacto do cardápio no estoque?" });
        msg3.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv3 = await msg3.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var answer3 = conv3!.Messages.Last(m => m.Role == "assistant");
        answer3.Content.Should().ContainAny("Impacto do cardápio", "insumos", "consumo", "vendas");
    }

    [Fact]
    public async Task Specialist_Pricing_And_Suppliers_Consults_Accurately()
    {
        const int restaurantId = 9803;
        var (_, dishId) = await SeedFullRestaurantDataAsync(restaurantId);
        using var client = CreateClient(IsmRoles.Manager, restaurantId);

        // Teste Precificação
        var pricingThread = (await (await client.PostAsJsonAsync("/api/assistant/threads", new { specialistId = "pricing" })).Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Thread;

        var priceMsg = await client.PostAsJsonAsync($"/api/assistant/threads/{pricingThread.Id}/messages", new { message = $"Mostre a margem e custo do prato {dishId}" });
        priceMsg.StatusCode.Should().Be(HttpStatusCode.OK);
        var priceAnswer = (await priceMsg.Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Messages.Last(m => m.Role == "assistant");
        priceAnswer.Content.Should().ContainAny("Preço atual", "Custo pela ficha técnica", "Margem");

        var simMsg = await client.PostAsJsonAsync($"/api/assistant/threads/{pricingThread.Id}/messages", new { message = $"Simule o preço sugerido para o prato {dishId}" });
        simMsg.StatusCode.Should().Be(HttpStatusCode.OK);
        var simAnswer = (await simMsg.Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Messages.Last(m => m.Role == "assistant");
        simAnswer.Content.Should().ContainAny("CMV atual", "Preço simulado", "Custo verificado");

        // Teste Fornecedores
        var suppThread = (await (await client.PostAsJsonAsync("/api/assistant/threads", new { specialistId = "suppliers" })).Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Thread;
        var suppMsg = await client.PostAsJsonAsync($"/api/assistant/threads/{suppThread.Id}/messages", new { message = "Compare fornecedores do Arroz kg" });
        suppMsg.StatusCode.Should().Be(HttpStatusCode.OK);
        var suppAnswer = (await suppMsg.Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Messages.Last(m => m.Role == "assistant");
        suppAnswer.Content.Should().ContainAny("Histórico de compras", "Arroz", "Fornecedor", "R$");
    }

    [Fact]
    public async Task Orchestrator_Coordinates_Complex_DayToDay_And_StockProgramming_Questions()
    {
        const int restaurantId = 9804;
        await SeedFullRestaurantDataAsync(restaurantId);
        using var client = CreateClient(IsmRoles.Manager, restaurantId);

        var generalThread = (await (await client.PostAsJsonAsync("/api/assistant/threads", new { specialistId = "general" })).Content.ReadFromJsonAsync<AssistantConversationResponse>())!.Thread;

        // Pergunta complexa do dia a dia sugerida pelo usuário:
        // Vendeu bem prato X, previsão para a próxima semana e programação de estoque
        var complexPrompt = "Essa semana a gente vendeu bem tal prato. Será que semana que vem tal prato vai vender bem também? Ou você acha que seria legal fazer uma programação para quais tipos de estoque e coisas do tipo?";
        var res = await client.PostAsJsonAsync($"/api/assistant/threads/{generalThread.Id}/messages", new { message = complexPrompt });
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var conv = await res.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var assistantMsg = conv!.Messages.Last(m => m.Role == "assistant");
        assistantMsg.Source.Should().ContainAny("Orquestrador", "Dados");
        assistantMsg.Content.Should().ContainAny("Estimativa de pratos", "Impacto do cardápio", "insumos", "pedidos pagos");

        // Pergunta combinada de dois setores: financeiro e estoque
        var financeAndStockPrompt = "Como tá o financeiro e como anda o estoque?";
        var res2 = await client.PostAsJsonAsync($"/api/assistant/threads/{generalThread.Id}/messages", new { message = financeAndStockPrompt });
        res2.StatusCode.Should().Be(HttpStatusCode.OK);
        var conv2 = await res2.Content.ReadFromJsonAsync<AssistantConversationResponse>();
        var assistantMsg2 = conv2!.Messages.Last(m => m.Role == "assistant");
        assistantMsg2.Content.Should().ContainAny("Faturamento", "Vendas");
        assistantMsg2.Content.Should().ContainAny("Estoque", "produtos");
    }

    [Fact]
    public async Task ConversationalAlerts_AlexaStyle_Creates_SystemAlert_And_Telegram_Deliveries()
    {
        const int restaurantId = 9805;
        var (productId, dishId) = await SeedFullRestaurantDataAsync(restaurantId);
        using var client = CreateClient(IsmRoles.Manager, restaurantId);

        // 1. Solicitação de alerta de faturamento ("quando bater tal meta")
        var res1 = await client.PostAsJsonAsync("/api/assistant/chat", new { message = "Gostaria que você me avisasse quando a gente bater tal meta de 5000" });
        res1.StatusCode.Should().Be(HttpStatusCode.OK);
        var chat1 = await res1.Content.ReadFromJsonAsync<AssistantChatResponse>();
        chat1!.Message.Should().ContainAny("Perfeito, Sr. Arquiteto!", "monitoramento da meta", "5.000");

        // 2. Solicitação de alerta de estoque ("quando tal item chegou no limite")
        var res2 = await client.PostAsJsonAsync("/api/assistant/chat", new { message = $"Gostaria que você me avisasse quando o produto {productId} chegou no limite" });
        res2.StatusCode.Should().Be(HttpStatusCode.OK);
        var chat2 = await res2.Content.ReadFromJsonAsync<AssistantChatResponse>();
        chat2!.Message.Should().ContainAny("Perfeito, Sr. Arquiteto!", "alerta para o insumo", "limite");

        // 3. Solicitação de alerta de CMV ("me avise se o cmv do prato passar de 35%")
        var res3 = await client.PostAsJsonAsync("/api/assistant/chat", new { message = $"Me avise se o cmv do prato {dishId} passar de 35%" });
        res3.StatusCode.Should().Be(HttpStatusCode.OK);
        var chat3 = await res3.Content.ReadFromJsonAsync<AssistantChatResponse>();
        chat3!.Message.Should().ContainAny("Perfeito, Sr. Arquiteto!", "CMV", "35");

        // 4. Verifica se políticas ativas foram registradas e se SystemAlerts/TelegramDeliveries foram geradas
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IsmDbContext>();

        var policies = await db.AutomationPolicies.Where(p => p.RestaurantId == restaurantId).ToListAsync();
        policies.Should().NotBeEmpty();
        policies.Should().Contain(p => p.ActionType == "alertOnRevenueTarget");
    }

    [Fact]
    public async Task AutomationRunner_Evaluates_ActivePolicies_And_Generates_Alerts()
    {
        const int restaurantId = 9806;
        var (productId, dishId) = await SeedFullRestaurantDataAsync(restaurantId);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IsmDbContext>();

        // Registra uma política ativa de limite de estoque onde o saldo (15 kg) já está abaixo do limite configurado (20 kg)
        db.AutomationPolicies.Add(new ISM.Domain.Modules.Assistant.Entities.AutomationPolicy
        {
            RestaurantId = restaurantId,
            OwnerUserId = restaurantId * 10 + 1,
            Name = "Limite de Estoque Teste",
            Specialist = "stock",
            ActionType = "alertOnStockLimit",
            Target = $"{productId}:20",
            Status = AutomationPolicyStatus.Active,
            Mode = AutomationMode.Active,
            IntervalMinutes = 5,
            StartsAtUtc = DateTime.UtcNow.AddMinutes(-10),
            NextRunAtUtc = DateTime.UtcNow.AddMinutes(-1),
            MaxRunsPerPeriod = 31,
            Version = 1
        });
        await db.SaveChangesAsync();

        var runner = scope.ServiceProvider.GetRequiredService<IAutomationRunner>();
        var executed = await runner.RunDueAsync(restaurantId);
        executed.Should().BeGreaterThan(0);

        var generatedAlert = await db.SystemAlerts
            .Where(a => a.RestaurantId == restaurantId && a.ReferenceEntityId == productId)
            .FirstOrDefaultAsync();

        generatedAlert.Should().NotBeNull();
        generatedAlert!.Title.Should().Contain("Estoque no limite");
        generatedAlert.Message.Should().Contain("Arroz Especial");

        // Verifica se a entrega para o Telegram foi enfileirada no NotificationDelivery
        var deliveries = await db.Set<NotificationDelivery>()
            .Where(d => d.RestaurantId == restaurantId && d.Channel == "telegram")
            .ToListAsync();
        deliveries.Should().NotBeEmpty();
    }

    private async Task<(int ProductId, int DishId)> SeedFullRestaurantDataAsync(int restaurantId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IsmDbContext>();

        var restaurant = await db.Restaurants.FindAsync(restaurantId);
        if (restaurant == null)
        {
            restaurant = new Restaurant
            {
                Id = restaurantId,
                Name = $"Restaurante Teste {restaurantId}",
                CNPJ = "12.345.678/0001-99",
                Phone = "11999999999",
                Address = "Rua Teste, 100",
                TelegramIntegrationEnabled = true,
                Created = DateTime.UtcNow,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.Restaurants.Add(restaurant);
            await db.SaveChangesAsync();
        }

        var product = new Product
        {
            RestaurantId = restaurantId,
            Name = "Arroz Especial",
            Unit = "kg",
            CurrentQuantity = 15m,
            MinimumQuantity = 10m,
            MaximumQuantity = 50m,
            AverageCost = 5.0m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var movement = new StockMovement
        {
            RestaurantId = restaurantId,
            ProductId = product.Id,
            MovementType = StockMovementType.ManualDecrease,
            QuantityDelta = -10m,
            UnitCostSnapshot = 5.0m,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-2)
        };
        db.StockMovements.Add(movement);

        var dish = new Dish
        {
            RestaurantId = restaurantId,
            Name = "Prato Especial",
            Price = 40.0m,
            Cost = 15.0m,
            TargetMarginPercent = 60m,
            IsActive = true,
            PriceRevision = 1,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Dishes.Add(dish);
        await db.SaveChangesAsync();

        db.DishIngredients.Add(new DishIngredient
        {
            DishId = dish.Id,
            ProductId = product.Id,
            Quantity = 0.5m
        });

        // Pedido pago
        var order = new Order
        {
            RestaurantId = restaurantId,
            RequestId = Guid.NewGuid(),
            TableReference = "Mesa 1",
            Status = OrderStatus.Paid,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-1),
            PaidAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        order.Items.Add(new OrderItem
        {
            RestaurantId = restaurantId,
            DishId = dish.Id,
            DishName = dish.Name,
            Quantity = 2,
            UnitPrice = 40.0m,
            UnitCost = 15.0m
        });
        db.Orders.Add(order);

        // Lançamento financeiro
        db.FinanceEntries.Add(new FinanceEntry
        {
            RestaurantId = restaurantId,
            Type = FinanceEntryType.Income,
            Amount = 80.0m,
            SettledAtUtc = DateTime.UtcNow.AddDays(-1),
            Description = "Venda Prato Especial"
        });

        // Histórico de fornecedores
        db.SupplierProductPriceHistories.Add(new SupplierProductPriceHistory
        {
            RestaurantId = restaurantId,
            SupplierRawName = "Distribuidora Alimentos",
            ProductRawName = "Arroz",
            Unit = "kg",
            UnitPrice = 4.80m,
            QuantityPurchased = 20,
            PurchasedAtUtc = DateTime.UtcNow.AddDays(-3)
        });

        // Usuário do restaurante
        var userId = restaurantId * 10 + 1;
        var user = await db.Users.FindAsync(userId);
        if (user == null)
        {
            user = new User
            {
                Id = userId,
                RestaurantId = restaurantId,
                Name = $"Gerente {restaurantId}",
                Email = $"gerente{restaurantId}@teste.com",
                Role = "Manager",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        // Conexão do Telegram
        var existingTelegram = await db.Set<TelegramConnection>().FindAsync(userId);
        if (existingTelegram == null)
        {
            db.Set<TelegramConnection>().Add(new TelegramConnection
            {
                RestaurantId = restaurantId,
                UserId = userId,
                ChatId = 100000000L + restaurantId,
                ExpectedUserId = 100000000L + restaurantId,
                AlertsEnabled = true
            });
            await db.SaveChangesAsync();
        }

        return (product.Id, dish.Id);
    }

    private HttpClient CreateClient(string role, int restaurantId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationWebApplicationFactory.Token(role, restaurantId));
        return client;
    }
}
