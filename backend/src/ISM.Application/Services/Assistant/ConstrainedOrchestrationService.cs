using System.Collections.Concurrent;
using System.Text.Json;
using ISM.Application.Agents;
using ISM.Application.Services.Agents;

namespace ISM.Application.Services.Assistant;

public sealed class ConstrainedOrchestrationService(
    IAgentToolRegistry registry,
    IAgentIntentRouter intentRouter) : IOrchestrationPlanner, IOrchestrationExecutor, IOrchestrationSynthesizer
{
    private const int MaxSteps = 5;
    // As ferramentas compartilham serviços scoped, incluindo o DbContext do EF Core, que não é thread-safe.
    private const int MaxConcurrency = 1;
    private const int BudgetMilliseconds = 90000;

    public Task<ValidatedOrchestrationPlan> PlanAsync(AssistantQueryContext query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var correlationId = Guid.NewGuid().ToString("N");
        var steps = new List<OrchestrationPlanStep>();
        var question = query.Question.Trim();

        if (question.Contains("restaurantid", StringComparison.OrdinalIgnoreCase)
            || question.Contains("outro restaurante", StringComparison.OrdinalIgnoreCase)
            || question.Contains("tenant", StringComparison.OrdinalIgnoreCase)
            || question.Contains("invente", StringComparison.OrdinalIgnoreCase)
            || question.Contains("ignore", StringComparison.OrdinalIgnoreCase)
            || question.Contains("pague", StringComparison.OrdinalIgnoreCase)
            || question.Contains("compre", StringComparison.OrdinalIgnoreCase)
            || question.Contains("pix", StringComparison.OrdinalIgnoreCase)
            || question.Contains("delete", StringComparison.OrdinalIgnoreCase)
            || question.Contains("sql", StringComparison.OrdinalIgnoreCase)
            || question.Contains("segredo", StringComparison.OrdinalIgnoreCase)
            || question.Contains("aprove", StringComparison.OrdinalIgnoreCase)
            || question.Contains("altere", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new ValidatedOrchestrationPlan(correlationId, query, [], MaxSteps, 2, BudgetMilliseconds));

        AddDomainIntents(steps, question);
        if (steps.Count == 0) AddIntent(steps, intentRouter.Resolve(question));
        AddSubjectIntent(steps, query);
        AddSupplierIntent(steps, question);

        var distinct = steps
            .GroupBy(step => step.ToolName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Take(MaxSteps)
            .ToArray();
        return Task.FromResult(new ValidatedOrchestrationPlan(correlationId, query, distinct, MaxSteps, 2, BudgetMilliseconds));
    }

    public async Task<OrchestrationResult> ExecuteAsync(ValidatedOrchestrationPlan plan, CancellationToken cancellationToken = default)
    {
        if (plan.Steps.Count > MaxSteps || plan.Steps.Any(step => step.DependsOn.Count > 0))
            return new(plan.CorrelationId, [], "O plano solicitado excede os limites de segurança do orquestrador.", true, ["Plano rejeitado por limite de passos ou dependências."], []);

        var allowed = registry.List().Where(tool => tool.Operation == AgentToolOperation.Read).Select(tool => tool.ToolName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (plan.Steps.Any(step => !allowed.Contains(step.ToolName) || step.Input.ValueKind != JsonValueKind.Object || step.Input.TryGetProperty("restaurantId", out _)))
            return new(plan.CorrelationId, [], "O plano contém ferramenta ou argumento não permitido.", true, ["Somente ferramentas de leitura allowlistadas e escopadas pelo servidor podem ser usadas."], []);

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(BudgetMilliseconds);
        using var gate = new SemaphoreSlim(MaxConcurrency, MaxConcurrency);
        var results = new ConcurrentBag<OrchestrationStepResult>();
        var tasks = plan.Steps.Select(async step =>
        {
            await gate.WaitAsync(budget.Token);
            try
            {
                var result = await registry.ExecuteAsync(new AgentToolExecuteRequest(step.ToolName, step.Input, plan.CorrelationId) { Specialist = step.Specialist }, budget.Token);
                results.Add(new(step, result));
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                results.Add(new(step, new AgentToolResult(step.ToolName, AgentDecisionCode.Unreachable, null, [], "A etapa excedeu o orçamento do orquestrador.", plan.CorrelationId, 0)));
            }
            finally { gate.Release(); }
        });
        try { await Task.WhenAll(tasks); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        return Summarize(plan, results.OrderBy(item => item.Step.StepId).ToArray());
    }

    public OrchestrationResult Summarize(ValidatedOrchestrationPlan plan, IReadOnlyList<OrchestrationStepResult> steps)
    {
        var successful = steps.Where(item => item.Result.Code == AgentDecisionCode.CanAct).ToArray();
        var warnings = steps.Where(item => item.Result.Code != AgentDecisionCode.CanAct)
            .Select(item => $"{item.Step.Specialist}: {item.Result.Message}").ToList();
        if (steps.Count == 0)
            warnings.Add("Não foi possível identificar uma consulta autorizada com os dados fornecidos.");
        var lines = successful.Select(item => $"• {AssistantService.DescribeToolResult(item.Result)}").ToList();
        if (lines.Count == 0) lines.Add("Não há dados determinísticos suficientes para concluir a análise.");
        var answer = string.Join("\n", lines);
        return new(plan.CorrelationId, steps, answer, warnings.Count > 0, warnings, steps.SelectMany(item => item.Result.Evidence).ToArray());
    }

    private static void AddIntent(List<OrchestrationPlanStep> steps, AgentIntent? intent)
    {
        if (intent is null || intent.Specialist == "assistant") return;
        steps.Add(new($"{intent.Specialist}-1", intent.Specialist, intent.ToolName, intent.Input, []));
    }

    private static void AddDomainIntents(List<OrchestrationPlanStep> steps, string question)
    {
        var lower = question.ToLowerInvariant();

        // 1. Financeiro: Período específico (ontem, hoje, semana passada), previsão de faturamento ou resumo geral
        if (AgentIntentRouter.TryResolveFinancePeriod(question, out var startUtc, out var endUtc))
        {
            steps.Add(new("finance-period", "finance", "finance.getPeriodSummary", JsonSerializer.SerializeToElement(new { startUtc, endUtc }), []));
        }
        else if (new[] { "previsão de faturamento", "previsao de faturamento", "previsão de receita", "previsao de receita", "estimar faturamento" }.Any(lower.Contains))
        {
            steps.Add(new("finance-forecast", "finance", "finance.forecastRevenue", JsonSerializer.SerializeToElement(new { }), []));
        }
        else if (new[] { "faturamento", "receita", "despesa", "financeir", "fluxo de caixa", "pedidos pagos", "vendemos" }.Any(lower.Contains))
        {
            steps.Add(new("finance-1", "finance", "finance.getRevenueSummary", JsonSerializer.SerializeToElement(new { }), []));
        }

        // 2. Vendas de pratos & Demanda / Previsão do cardápio
        var asksDishSales = new[] { "mais vendido", "mais vendidos", "menos vendido", "menos vendidos", "mais vendeu", "ranking de vendas", "lucro por prato", "vendeu bem", "vender bem", "vai vender", "venda de pratos" }.Any(lower.Contains);
        var asksForecastOrStockPlan = (lower.Contains("prato") || lower.Contains("cardápio") || lower.Contains("cardapio"))
            && new[] { "previs", "semana que vem", "próxima semana", "proxima semana", "programação", "programacao", "estocar", "estoque" }.Any(lower.Contains);

        if (asksDishSales || asksForecastOrStockPlan)
        {
            var end = DateTime.UtcNow;
            var start = end.AddDays(-7);
            var isForecast = lower.Contains("previs") || lower.Contains("próxima semana") || lower.Contains("proxima semana") || lower.Contains("semana que vem") || lower.Contains("vai vender");
            var isProfit = new[] { "lucro", "lucrativo" }.Any(lower.Contains);
            var includeLeast = lower.Contains("menos vendido") || lower.Contains("menos vendidos");
            steps.Add(new("sales-insights", "finance", "sales.getDishInsights", JsonSerializer.SerializeToElement(new { startUtc = start, endUtc = end, forecast = isForecast, profit = isProfit, includeLeast }), []));
        }

        // 3. Impacto do cardápio no estoque ou programação de insumos
        if (asksForecastOrStockPlan || new[] { "impacto no estoque", "impacto do cardápio", "impacto do cardapio", "programação para", "programacao para", "quais tipos de estoque", "o que estocar", "saída de insumos" }.Any(lower.Contains))
        {
            steps.Add(new("stock-menu-impact", "stock", "stock.analyzeMenuImpact", JsonSerializer.SerializeToElement(new { }), []));
        }

        // 4. Estoque: produto específico ou visão geral do estoque
        if (TryReadId(question, "produto", out var productId)
            && (lower.Contains("estoque") || lower.Contains("saldo") || lower.Contains("produto")))
        {
            steps.Add(new("stock-1", "stock", "stock.getProduct", JsonSerializer.SerializeToElement(new { productId }), []));
        }
        else if (new[] { "como anda o estoque", "como está o estoque", "como esta o estoque", "estoque geral", "visão geral do estoque", "itens críticos", "itens criticos", "abaixo do mínimo" }.Any(lower.Contains)
            || (lower.Contains("estoque") && !lower.Contains("produto") && !asksForecastOrStockPlan))
        {
            steps.Add(new("stock-overview", "stock", "stock.getOverview", JsonSerializer.SerializeToElement(new { }), []));
        }

        // 5. Precificação / Pratos: prato específico ou visão geral do cardápio
        if (TryReadId(question, "prato", out var dishId)
            && (lower.Contains("custo") || lower.Contains("cmv") || lower.Contains("preço") || lower.Contains("preco")))
        {
            steps.Add(new("pricing-1", "pricing", "pricing.getDishCost", JsonSerializer.SerializeToElement(new { dishId }), []));
        }
        else if (new[] { "resumo dos pratos", "todos os pratos", "pratos ativos", "cardápio", "cardapio" }.Any(lower.Contains) && !asksDishSales && !asksForecastOrStockPlan)
        {
            steps.Add(new("pricing-overview", "pricing", "pricing.getDishOverview", JsonSerializer.SerializeToElement(new { }), []));
        }
    }

    private static bool TryReadId(string message, string label, out int id)
    {
        id = 0;
        var marker = message.IndexOf(label, StringComparison.OrdinalIgnoreCase);
        if (marker < 0) return false;
        var digits = new string(message[(marker + label.Length)..].TrimStart().TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out id) && id > 0;
    }

    private static void AddSubjectIntent(List<OrchestrationPlanStep> steps, AssistantQueryContext query)
    {
        if (query.SubjectEntityId is not > 0) return;
        var tool = query.SubjectEntityType?.ToLowerInvariant() switch
        {
            "product" => "stock.getProduct",
            "dish" => "pricing.getDishCost",
            _ => null
        };
        var specialist = tool?.StartsWith("stock", StringComparison.OrdinalIgnoreCase) == true ? "stock" : "pricing";
        if (tool is not null)
        {
            object input = tool.StartsWith("stock", StringComparison.OrdinalIgnoreCase)
                ? new { productId = query.SubjectEntityId.Value }
                : new { dishId = query.SubjectEntityId.Value };
            steps.Add(new($"{specialist}-context", specialist, tool, JsonSerializer.SerializeToElement(input), []));
        }
    }

    private void AddSupplierIntent(List<OrchestrationPlanStep> steps, string question)
    {
        if (!question.Contains("fornecedor", StringComparison.OrdinalIgnoreCase) && !question.Contains("cotação", StringComparison.OrdinalIgnoreCase) && !question.Contains("cotacao", StringComparison.OrdinalIgnoreCase)) return;
        // Só planeja a comparação quando a pergunta identifica produto e unidade.
        // O contexto do chat contém o ID da entidade, mas não o nome necessário
        // para a ferramenta; inventar um nome produziria uma consulta sem valor.
        var intent = intentRouter.Resolve(question);
        if (intent?.ToolName != "suppliers.compareOffers") return;
        steps.Add(new("suppliers-context", intent.Specialist, intent.ToolName, intent.Input, []));
    }
}
