using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using ISM.Application.Agents;
using ISM.Application.DTOs.Assistant;
using ISM.Application.DTOs.DataImport;
using ISM.Application.DTOs.Finance;
using ISM.Application.DTOs.Menu;
using ISM.Application.Interfaces.Assistant;
using ISM.Application.Interfaces.DataImport;
using ISM.Application.Interfaces.Finance;
using ISM.Application.Security;
using ISM.Application.Services.Assistant;
using ISM.Application.Services.DataImport;
using ISM.Domain.Entities;
using ISM.Domain.Interfaces;
using ISM.Domain.Modules.Assistant.Entities;
using ISM.Domain.Modules.Menu.Entities;
using ISM.Domain.Modules.Orders;
using ISM.Domain.Modules.Stock.Entities;
using ISM.Domain.Modules.System.Entities;
using ISM.Domain.Modules.System.Enums;
using Xunit;

namespace ISM.UnitTests;

public sealed class AssistantImageAndReceiptTests
{
    private static string ResolveNoteImagePath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "Imagens de notas")))
            dir = dir.Parent;
        return dir is null
            ? throw new DirectoryNotFoundException("Pasta 'docs/Imagens de notas' não encontrada.")
            : Path.Combine(dir.FullName, "docs", "Imagens de notas", fileName);
    }

    private static (AssistantService Service, StubLlm Llm, StubVision VisionExtractor, StubReceiptConfirmation ReceiptConfirmation)
        CreateSut(int threadId = 10, int restaurantId = 1)
    {
        var conversations = new StubConversations(threadId, restaurantId);
        var llm = new StubLlm();
        var visionExtractor = new StubVision();
        var receiptConfirmation = new StubReceiptConfirmation();

        var service = new AssistantService(
            NoopProxy<IAssistantRepository>.Create(),
            conversations,
            NoopProxy<ISystemAlertRepository>.Create(),
            new StubProducts(restaurantId),
            NoopProxy<IDishRepository>.Create(),
            NoopProxy<ISupplierRepository>.Create(),
            new StubFinance(),
            llm,
            new StubCurrentUser(restaurantId),
            new StubTools(),
            NoopProxy<IAgentIntentRouter>.Create(),
            new AssistantIntentCoordinator(NoopProxy<IAgentIntentRouter>.Create()),
            (ConstrainedOrchestrationService)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ConstrainedOrchestrationService)),
            NoopProxy<IAutomationService>.Create(),
            receiptPreview: new ReceiptPreviewService(visionExtractor),
            receiptConfirmation: receiptConfirmation);

        return (service, llm, visionExtractor, receiptConfirmation);
    }

    [Theory]
    [InlineData("Analise esse print do dashboard e compare com o banco.")]
    [InlineData("O que você vê nessa imagem do sistema? Os números batem?")]
    public async Task SendMessageAsync_WithSystemImage_ShouldCompareWithDatabaseContext(string prompt)
    {
        var (service, llm, _, _) = CreateSut(threadId: 101);
        llm.NextResult = new LlmTextResult(true, "Os indicadores da imagem conferem com os dados atuais do banco: receita de R$ 12.898,60 e Salmão Fresco em Filé abaixo do mínimo (8 kg).", null);

        var result = await service.SendMessageAsync(101, prompt, CancellationToken.None, new byte[] { 137, 80, 78, 71 }, "image/png", "dashboard.png");

        result.Should().NotBeNull();
        var lastMessage = result!.Messages.Last();
        lastMessage.Mode.Should().Be("llm");
        lastMessage.Content.Should().Contain("12.898,60");
        llm.LastSystemPrompt.Should().Contain("compare diretamente com os dados factuais autorizados");
        llm.LastUserPrompt.Should().Contain("Salmão Fresco em Filé");
        llm.LastUserPrompt.Should().Contain("12.898,60");
    }

    [Fact]
    public async Task SendMessageAsync_WithImageWhenVisionFails_ShouldReturnImageFallback()
    {
        var (service, llm, _, _) = CreateSut(threadId: 102);
        llm.NextResult = new LlmTextResult(false, null, "Vision model unavailable");

        var result = await service.SendMessageAsync(102, "Analise a imagem", CancellationToken.None, new byte[] { 137, 80, 78, 71 }, "image/png", "foto.png");

        result.Should().NotBeNull();
        result!.Messages.Last().Mode.Should().Be("image_fallback");
        result.Messages.Last().Content.Should().Contain("visão computacional");
    }

    [Fact]
    public async Task SendMessageAsync_WithReceiptImageAndConfirmation_ShouldAskAndConfirmStockEntry()
    {
        var (service, _, visionExtractor, receiptConfirmation) = CreateSut(threadId: 103);
        var imageBytes = await File.ReadAllBytesAsync(ResolveNoteImagePath("N01_limpa_estoque.png"));

        visionExtractor.NextJson = JsonSerializer.Serialize(new
        {
            documentKind = "purchase",
            supplier = "Distribuidora Mar Azul",
            documentNumber = "NF-1001",
            issueDate = "2026-12-01",
            subtotal = 500.00m,
            discount = 0m,
            total = 500.00m,
            items = new[]
            {
                new { description = "Salmão Fresco em Filé", quantity = 10m, unit = "kg", unitPrice = 50m, lineTotal = 500m }
            },
            uncertainFields = Array.Empty<string>()
        });

        var previewResponse = await service.SendMessageAsync(103, "Dar entrada no estoque com essa nota", CancellationToken.None, imageBytes, "image/png", "N01_limpa_estoque.png");
        previewResponse!.Messages.Last().Mode.Should().Be("receipt_pending_confirmation");
        previewResponse.Messages.Last().Content.Should().Contain("Deseja dar entrada no estoque com esta nota?");

        var confirmResponse = await service.SendMessageAsync(103, "Sim", CancellationToken.None);
        confirmResponse!.Messages.Last().Mode.Should().Be("receipt_confirmed");
        confirmResponse.Messages.Last().Content.Should().Contain("1");
        receiptConfirmation.ConfirmCalls.Should().Be(1);
        receiptConfirmation.LastRequest!.Confirm.Should().BeTrue();
        receiptConfirmation.LastRequest.ProductMappings.Should().ContainSingle(m => m.ProductId == 42);
    }

    [Fact]
    public async Task SendMessageAsync_WithReceiptImageAndCancellation_ShouldCancelWithoutConfirming()
    {
        var (service, _, visionExtractor, receiptConfirmation) = CreateSut(threadId: 104);
        var imageBytes = await File.ReadAllBytesAsync(ResolveNoteImagePath("N01_limpa_estoque.png"));

        visionExtractor.NextJson = JsonSerializer.Serialize(new
        {
            documentKind = "purchase",
            supplier = "Distribuidora Mar Azul",
            documentNumber = "NF-1002",
            issueDate = "2026-12-01",
            subtotal = 100.00m,
            discount = 0m,
            total = 100.00m,
            items = new[]
            {
                new { description = "Salmão Fresco em Filé", quantity = 2m, unit = "kg", unitPrice = 50m, lineTotal = 100m }
            },
            uncertainFields = Array.Empty<string>()
        });

        await service.SendMessageAsync(104, "Adicionar nota no estoque", CancellationToken.None, imageBytes, "image/png", "N01_limpa_estoque.png");
        var cancelResponse = await service.SendMessageAsync(104, "Não", CancellationToken.None);

        cancelResponse!.Messages.Last().Mode.Should().Be("receipt_cancelled");
        receiptConfirmation.ConfirmCalls.Should().Be(0);
    }

    [Fact]
    public async Task SendMessageAsync_WithReturnReceiptImage_ShouldBlockStockEntry()
    {
        var (service, _, visionExtractor, _) = CreateSut(threadId: 105);
        var imageBytes = await File.ReadAllBytesAsync(ResolveNoteImagePath("N08_devolucao.png"));

        visionExtractor.NextJson = JsonSerializer.Serialize(new
        {
            documentKind = "return",
            supplier = "Fornecedor X",
            documentNumber = "DEV-01",
            issueDate = "2026-12-01",
            subtotal = 50.00m,
            discount = 0m,
            total = 50.00m,
            items = new[]
            {
                new { description = "Item devolvido", quantity = 1m, unit = "un", unitPrice = 50m, lineTotal = 50m }
            },
            uncertainFields = Array.Empty<string>()
        });

        var response = await service.SendMessageAsync(105, "Lançar essa nota no estoque", CancellationToken.None, imageBytes, "image/png", "N08_devolucao.png");
        response!.Messages.Last().Mode.Should().Be("receipt_blocked");
    }

    private sealed class StubLlm : ILlmTextProvider
    {
        public LlmTextResult NextResult { get; set; } = new(true, "ok", null);
        public string? LastSystemPrompt { get; private set; }
        public string? LastUserPrompt { get; private set; }
        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<LlmProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default) => Task.FromResult(new LlmProviderStatus(true, true, "stub", "stub", null));
        public Task<LlmTextResult> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default) => Task.FromResult(NextResult);
        public Task<LlmTextResult> CompleteWithImageAsync(string systemPrompt, string userPrompt, byte[] imageBytes, string contentType, CancellationToken cancellationToken = default)
        {
            LastSystemPrompt = systemPrompt;
            LastUserPrompt = userPrompt;
            return Task.FromResult(NextResult);
        }
    }

    private sealed class StubVision : IReceiptVisionExtractor
    {
        public string NextJson { get; set; } = "{}";
        public Task<string> ExtractReceiptJsonAsync(byte[] imageBytes, string fileName, string contentType, CancellationToken cancellationToken = default) => Task.FromResult(NextJson);
    }

    private sealed class StubReceiptConfirmation : IReceiptConfirmationService
    {
        public int ConfirmCalls { get; private set; }
        public ReceiptConfirmationRequestDto? LastRequest { get; private set; }
        public Task<ReceiptConfirmationResultDto> ConfirmAsync(byte[] imageBytes, string fileName, string contentType, ReceiptConfirmationRequestDto request, CancellationToken ct)
        {
            ConfirmCalls++;
            LastRequest = request;
            return Task.FromResult(new ReceiptConfirmationResultDto(Guid.NewGuid(), false, request.ProductMappings.Count, "sha256"));
        }
    }

    private sealed class StubCurrentUser(int restaurantId) : ICurrentUser
    {
        public int UserId => 1;
        public int? RestaurantId => restaurantId;
        public string? Email => "admin@ism.local";
        public string Role => "Admin";
        public bool IsAuthenticated => true;
        public bool IsSuperAdmin => false;
        public bool IsManagerOrAbove => true;
    }

    private sealed class StubConversations(int threadId, int restaurantId) : IAssistantConversationRepository
    {
        private readonly AssistantThread _thread = new() { Id = threadId, RestaurantId = restaurantId, UserId = 1, SpecialistId = "general", ContextSnapshotJson = "{}" };
        private readonly List<AssistantMessage> _messages = new();
        public Task<AssistantThread?> GetThreadAsync(int id, int rId, int uId, CancellationToken ct = default) => Task.FromResult<AssistantThread?>(id == threadId && rId == restaurantId ? _thread : null);
        public Task<IReadOnlyList<AssistantThread>> GetThreadsAsync(int rId, int uId, int oId, int limit = 20, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AssistantThread>>(new[] { _thread });
        public Task<AssistantThread> CreateThreadAsync(AssistantThread thread, CancellationToken ct = default) => Task.FromResult(thread);
        public Task SaveThreadAsync(AssistantThread thread, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AssistantMessage> AddMessageAsync(AssistantMessage message, CancellationToken ct = default) { _messages.Add(message); return Task.FromResult(message); }
        public Task<IReadOnlyList<AssistantMessage>> GetMessagesAsync(int tId, int rId, int uId, int limit = 200, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AssistantMessage>>(_messages.ToList());
    }

    private class NoopProxy<T> : DispatchProxy where T : class
    {
        public static T Create() => Create<T, NoopProxy<T>>();
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var returnType = targetMethod?.ReturnType;
            if (returnType is null || returnType == typeof(void)) return null;
            if (returnType == typeof(Task)) return Task.CompletedTask;
            if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var inner = returnType.GetGenericArguments()[0];
                object? defaultVal = inner.IsGenericType && inner.GetGenericTypeDefinition() == typeof(ValueTuple<,>)
                    ? ((IReadOnlyList<SystemAlert>)Array.Empty<SystemAlert>(), 0)
                    : typeof(IEnumerable<Dish>).IsAssignableFrom(inner)
                        ? Array.Empty<Dish>()
                        : inner.IsValueType ? Activator.CreateInstance(inner) : null;
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner).Invoke(null, [defaultVal]);
            }
            return returnType.IsValueType ? Activator.CreateInstance(returnType) : null;
        }
    }

    private sealed class StubProducts(int restaurantId) : IProductRepository
    {
        private readonly Product _p = new() { Id = 42, RestaurantId = restaurantId, Name = "Salmão Fresco em Filé", Unit = "kg", CurrentQuantity = 8, MinimumQuantity = 15 };
        public Task<(IReadOnlyList<Product> Items, int TotalCount)> GetPagedAsync(int? rId, int page, int limit, string? search = null, bool? isCritical = null, CancellationToken ct = default) => Task.FromResult<(IReadOnlyList<Product>, int)>((new[] { _p }, 1));
        public Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Product>>(new[] { _p });
        public Task<Product?> GetByIdAsync(int id, CancellationToken ct = default) => Task.FromResult<Product?>(id == 42 ? _p : null);
        public Task<Product> AddAsync(Product entity, CancellationToken ct = default) => Task.FromResult(entity);
        public Task<Product> UpdateAsync(Product entity, CancellationToken ct = default) => Task.FromResult(entity);
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class StubFinance : IFinanceService
    {
        public Task<FinanceOverview> GetAsync(int page, int limit, CancellationToken cancellationToken = default) => Task.FromResult(new FinanceOverview(new FinanceSummary(12898.60m, 0m, 4200m, 0m, 0m), null!, null!));
        public Task<FinanceEntryResponse> CreateAsync(FinanceEntryRequest dto, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<FinanceEntryResponse?> UpdateAsync(int id, FinanceEntryRequest dto, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class StubTools : IAgentToolRegistry
    {
        public IReadOnlyCollection<AgentToolDescriptor> List() => Array.Empty<AgentToolDescriptor>();
        public Task<AgentToolResult> ExecuteAsync(AgentToolExecuteRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AgentToolResult("orders.getRecent", (AgentDecisionCode)0, new { count = 93 }, Array.Empty<EvidenceRef>(), "orders", "ok", 1));
    }
}
