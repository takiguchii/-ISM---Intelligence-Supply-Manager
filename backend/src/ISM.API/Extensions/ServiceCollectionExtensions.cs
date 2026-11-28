using System.Text;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using ISM.API.HostedServices;
using ISM.API.Security;
using ISM.Application.Interfaces;
using ISM.Application.Interfaces.DataImport;
using ISM.Application.Interfaces.Menu;
using ISM.Application.Interfaces.Orders;
using ISM.Application.Interfaces.Dashboard;
using ISM.Application.Interfaces.Finance;
using ISM.Application.Interfaces.Integrations.IFood;
using ISM.Application.Services.Finance;
using ISM.Application.Services.Dashboard;
using ISM.Application.Services.Orders;
using ISM.Application.Interfaces.Restaurant;
using ISM.Application.Interfaces.Stock;
using ISM.Application.Interfaces.Suppliers;
using ISM.Application.Interfaces.System;
using ISM.Application.Options;
using ISM.Application.Security;
using ISM.Application.Services;
using ISM.Application.Services.Auth;
using ISM.Application.Services.Menu;
using ISM.Application.Services.Restaurant;
using ISM.Application.Services.Stock;
using ISM.Application.Services.Suppliers;
using ISM.Application.Services.System;
using ISM.Application.Services.Users;
using ISM.Application.Services.Tenants;
using ISM.Application.Services.DataImport;
using ISM.Application.Services.DataImport.Readers;
using ISM.Application.Services.Integrations.IFood;
using ISM.Infrastructure.Data.Options;
using ISM.Infrastructure.DependencyInjection;
using ISM.Infrastructure.Services;
using ISM.Infrastructure.Services.DataImport;
using ISM.Infrastructure.AI;
using ISM.Application.Interfaces.Assistant;
using ISM.Application.Agents;
using ISM.Application.Services.Assistant;
using ISM.Application.Services.Agents;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace ISM.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("ISM");
        if (configuration["DataProtection:KeyPath"] is { Length: > 0 } keyPath)
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
        services.AddScoped<ITwoFactorProtector, TwoFactorProtector>();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("auth", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                }));
        });
        services.Configure<ISM.Application.Interfaces.Telegram.TelegramOptions>(configuration.GetSection("Telegram"));
        services.AddScoped<TelegramUserContext>();
        services.AddScoped<ISM.Domain.Interfaces.ITelegramRepository, ISM.Infrastructure.Repositories.Telegram.TelegramRepository>();
        services.AddScoped<ISM.Application.Interfaces.Telegram.ITelegramService, ISM.Application.Services.Telegram.TelegramService>();
        services.AddSingleton<ISM.Application.Interfaces.Telegram.ITelegramTransport, ISM.Infrastructure.Telegram.TelegramTransport>();
        services.AddHostedService<TelegramWorker>();
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddHttpClient();
        services.AddSingleton(TimeProvider.System);
        services.Configure<AssistantAiOptions>(configuration.GetSection(AssistantAiOptions.SectionName));
        services.AddHttpClient<ILlmTextProvider, OllamaTextProvider>((sp, client) =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AssistantAiOptions>>().Value;
            client.BaseAddress = new Uri(options.OllamaBaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 3, 120));
        });
        services.Configure<ISM.Application.DTOs.Notifications.SmtpOptions>(configuration.GetSection("Notifications:Smtp"));
        services.Configure<ISM.Application.DTOs.Notifications.WhatsAppOptions>(configuration.GetSection("Notifications:WhatsApp"));
        services.AddHttpClient<ISM.Infrastructure.Notifications.NotificationTransport>(client => client.Timeout = TimeSpan.FromSeconds(25));
        services.AddTransient<ISM.Application.Interfaces.Notifications.INotificationTransport>(sp => sp.GetRequiredService<ISM.Infrastructure.Notifications.NotificationTransport>());
        services.AddTransient<ISM.Application.Interfaces.Notifications.IWhatsAppConnection>(sp => sp.GetRequiredService<ISM.Infrastructure.Notifications.NotificationTransport>());
        services.AddScoped<ISM.Application.Interfaces.Notifications.INotificationDeliveryService, ISM.Infrastructure.Notifications.NotificationDeliveryService>();

        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ISM - Intelligence Supply Manager API",
                Version = "v1",
                Description = "API SaaS de gestão inteligente de suprimentos para restaurantes"
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Insira o token JWT: Bearer {token}"
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });

        var databaseOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(databaseOptions);
        databaseOptions.ConnectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? databaseOptions.ConnectionString;

        services.AddSingleton(databaseOptions);

        var jwtOptions = new JwtOptions();
        configuration.GetSection(JwtOptions.SectionName).Bind(jwtOptions);
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (!int.TryParse(userIdValue, out var userId)) { context.Fail("Usuário inválido."); return; }
                        var sessionId = context.Principal?.FindFirstValue("sid");
                        var users = context.HttpContext.RequestServices.GetRequiredService<ISM.Domain.Interfaces.IUserRepository>();
                        var user = await users.GetByIdAsync(userId, context.HttpContext.RequestAborted);
                        if (user is { IsActive: false }) { context.Fail("Usuário inativo."); return; }
                        if (sessionId == null)
                        {
                            // Tokens emitidos antes da inclusão das sessões expiram normalmente,
                            // mas deixam de ser aceitos após uma troca de senha.
                            if (user?.PasswordChangedAtUtc != null) context.Fail("Entre novamente.");
                            return;
                        }
                        var sessions = context.HttpContext.RequestServices.GetRequiredService<ISM.Domain.Interfaces.IAuthSessionRepository>();
                        var session = await sessions.FindAsync(sessionId, context.HttpContext.RequestAborted);
                        if (user == null || session == null || session.UserId != userId ||
                            session.RevokedAtUtc != null || session.ExpiresAtUtc <= DateTime.UtcNow)
                            context.Fail("Sessão encerrada. Entre novamente.");
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(IsmPolicies.SuperAdminOnly, policy =>
                policy.RequireRole(IsmRoles.Admin)
                      .RequireAssertion(ctx =>
                          string.IsNullOrEmpty(ctx.User.FindFirstValue("restaurantId"))))
            .AddPolicy(IsmPolicies.RestaurantAdminOnly, policy =>
                policy.RequireRole(IsmRoles.Admin)
                      .RequireAssertion(ctx =>
                          int.TryParse(ctx.User.FindFirstValue("restaurantId"), out var restaurantId) && restaurantId > 0))
            .AddPolicy(IsmPolicies.UserManagement, policy =>
                policy.RequireRole(IsmRoles.Admin, IsmRoles.Manager)
                      .RequireAssertion(ctx =>
                          (ctx.User.IsInRole(IsmRoles.Admin) && string.IsNullOrEmpty(ctx.User.FindFirstValue("restaurantId"))) ||
                          (int.TryParse(ctx.User.FindFirstValue("restaurantId"), out var restaurantId) && restaurantId > 0)))
            .AddPolicy(IsmPolicies.RestaurantManagerOrAbove, policy =>
                policy.RequireRole(IsmRoles.Admin, IsmRoles.Manager)
                      .RequireAssertion(ctx =>
                          int.TryParse(ctx.User.FindFirstValue("restaurantId"), out var restaurantId) && restaurantId > 0))
            .AddPolicy(IsmPolicies.RestaurantAnyUser, policy =>
                policy.RequireRole(IsmRoles.Admin, IsmRoles.Manager, IsmRoles.Chef, IsmRoles.Waiter, IsmRoles.Cashier)
                      .RequireAssertion(ctx =>
                          int.TryParse(ctx.User.FindFirstValue("restaurantId"), out var restaurantId) && restaurantId > 0))
            .AddPolicy(IsmPolicies.RestaurantOrderOperator, policy =>
                policy.RequireRole(IsmRoles.Admin, IsmRoles.Manager, IsmRoles.Chef, IsmRoles.Waiter)
                      .RequireAssertion(ctx =>
                          int.TryParse(ctx.User.FindFirstValue("restaurantId"), out var restaurantId) && restaurantId > 0));

        var rawCorsOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? configuration["Cors:AllowedOrigins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? configuration["CORS_ALLOWED_ORIGINS"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? ["http://localhost:3000", "http://frontend:3000"];

        var allowedOriginSet = new HashSet<string>(rawCorsOrigins, StringComparer.OrdinalIgnoreCase);

        services.AddCors(options =>
        {
            options.AddPolicy("AllowFrontend", policy =>
            {
                policy.SetIsOriginAllowed(origin =>
                {
                    if (string.IsNullOrWhiteSpace(origin))
                        return false;

                    if (allowedOriginSet.Contains(origin))
                        return true;

                    if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                    {
                        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                            uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                            uri.Host.Equals("frontend", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }

                    return false;
                })
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
            });
        });

        services.AddScoped<ICurrentUser, CurrentUserApi>();
        services.AddScoped<IBackgroundTenantContext, BackgroundTenantContext>();
        services.AddScoped<IPlanEnforcer, PlanEnforcer>();
        services.AddInfrastructure(databaseOptions);
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IDishService, DishService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IPricingCmvService, PricingCmvService>();
        services.AddScoped<IRestaurantService, RestaurantService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IDevAuthService, DevAuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ITmpAuthorizationService, TmpAuthorizationService>();
        services.AddScoped<IRestaurantAiConfigService, RestaurantAiConfigService>();

        services.AddScoped<IImportOrchestrator, ImportOrchestrator>();
        services.AddScoped<IFileImporter, CsvProductImporter>();
        services.AddScoped<IFileImporter, CsvSupplierImporter>();

        // Categorias reconhecidas na análise de planilhas (dry-run / confirmação).
        // Para uma nova categoria: implemente IImportCategoryProfile e registre aqui.
        services.AddScoped<IImportCategoryProfile, StockCategoryProfile>();
        services.AddScoped<IImportCategoryProfile, SuppliersCategoryProfile>();
        services.AddScoped<IImportCategoryProfile, FinanceCategoryProfile>();
        services.AddScoped<ICsvStructureAnalyzer, CsvStructureAnalyzer>();

        // Leitores de formato (CSV, XLSX, XML NF-e, SpreadsheetML, JSON) + resolver
        services.AddScoped<IImportFileReader, CsvImportFileReader>();
        services.AddScoped<IImportFileReader, XlsxImportFileReader>();
        services.AddScoped<IImportFileReader, NFeXmlImportFileReader>();
        services.AddScoped<IImportFileReader, SpreadSheetMlImportFileReader>();
        services.AddScoped<IImportFileReader, JsonWebhookImportFileReader>();
        services.AddScoped<IImportFileReaderResolver, ImportFileReaderResolver>();

        // Importação por foto/PDF escaneado (visão computacional)
        services.Configure<PhotoImportOptions>(configuration.GetSection(PhotoImportOptions.SectionName));
        services.AddHttpClient<LlmVisionPhotoExtractor>(client => client.Timeout = TimeSpan.FromMinutes(3));
        services.AddScoped<IPhotoImportExtractor>(sp => sp.GetRequiredService<LlmVisionPhotoExtractor>());
        services.AddScoped<IReceiptVisionExtractor>(sp => sp.GetRequiredService<LlmVisionPhotoExtractor>());
        services.AddScoped<IPhotoImportService, PhotoImportService>();
        services.AddScoped<ReceiptPreviewService>();
        services.AddScoped<IReceiptConfirmationService, ReceiptConfirmationService>();
        
        // Autenticação e configuração do IFood
        services.Configure<IFoodOptions>(configuration.GetSection(IFoodOptions.SectionName));
        services.AddHttpClient<IIFoodAuthClient, IFoodAuthClient>();
        services.AddScoped<IIFoodConfigService, IFoodConfigService>();
        services.AddScoped<IRestaurantIntegrationSettingsService, RestaurantIntegrationSettingsService>();

        // Sincronização e atualização de cardápio no IFood
        services.AddHttpClient<IIFoodCatalogClient, IFoodCatalogClient>();
        services.AddScoped<IIFoodCatalogSyncService, IFoodCatalogSyncService>();

        // Criação do valor padrão de margem ideal para o preço de um produto
        services.Configure<PricingOptions>(configuration.GetSection(PricingOptions.SectionName));

        // Agentes autônomos (Estoque + Fornecedores + Precificação/CMV)
        services.AddScoped<IStockAgent, StockAgent>();
        services.AddScoped<ISupplierAgent, SupplierAgent>();
        services.AddScoped<IPricingAgent, PricingCmvService>();
        services.AddScoped<ISystemAlertService, SystemAlertService>();
        services.AddScoped<IAgentToolRegistry, AgentToolRegistry>();
        services.AddScoped<IAgentIntentRouter, AgentIntentRouter>();
        services.AddScoped<AssistantIntentCoordinator>();
        services.AddScoped<ConstrainedOrchestrationService>();
        services.AddScoped<IAutomationService, AutomationService>();
        services.AddScoped<IAutomationRunner, AutomationRunner>();
        services.AddScoped<IAgentTool, StockProductTool>();
        services.AddScoped<IAgentTool, FinanceSummaryTool>();
        services.AddScoped<IAgentTool, DishCostTool>();
        services.AddScoped<IAgentTool, AlertContextTool>();
        services.AddScoped<IAgentTool, StockReplenishmentTool>();
        services.AddScoped<IAgentTool, DishPriceSimulationTool>();
        services.AddScoped<IAgentTool, SupplierComparisonTool>();
        services.AddScoped<IAgentTool, FinancePeriodTool>();
        services.AddScoped<IAgentTool, SalesInsightsTool>();
        services.AddScoped<IAgentTool, RevenueForecastTool>();
        services.AddScoped<IAgentTool, LatestOrderTool>();
        services.AddScoped<IAgentTool, RecentOrdersTool>();
        services.AddScoped<IAgentTool, StockOverviewTool>();
        services.AddScoped<IAgentTool, DishOverviewTool>();
        services.AddScoped<IAgentTool, MenuStockImpactTool>();
        services.AddScoped<IAssistantService, AssistantService>();
        services.AddHostedService<AgentsBackgroundScheduler>();
        services.AddHostedService<NotificationDeliveryWorker>();

        return services;
    }
}
