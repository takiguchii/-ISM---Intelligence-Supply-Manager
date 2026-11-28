using ISM.Application.DTOs.Restaurant;
using ISM.Application.Interfaces.Restaurant;
using ISM.Application.Interfaces.Telegram;
using ISM.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace ISM.Application.Services.Restaurant;

public sealed class RestaurantIntegrationSettingsService : IRestaurantIntegrationSettingsService
{
    private readonly IRestaurantRepository _restaurants;
    private readonly IIFoodConfigService _ifoodConfig;
    private readonly TelegramOptions _telegramOptions;

    public RestaurantIntegrationSettingsService(
        IRestaurantRepository restaurants,
        IIFoodConfigService ifoodConfig,
        IOptions<TelegramOptions> telegramOptions)
    {
        _restaurants = restaurants;
        _ifoodConfig = ifoodConfig;
        _telegramOptions = telegramOptions.Value;
    }

    public async Task<RestaurantIntegrationSettingsDto> GetAsync(int restaurantId, CancellationToken ct)
    {
        var restaurant = await GetRestaurantAsync(restaurantId, ct);
        return ToDto(restaurant);
    }

    public async Task<RestaurantIntegrationSettingsDto> SetAsync(int restaurantId, string integrationId, bool enabled, CancellationToken ct)
    {
        var restaurant = await GetRestaurantAsync(restaurantId, ct);
        switch (integrationId.Trim().ToLowerInvariant())
        {
            case "telegram":
                if (enabled && !_telegramOptions.IsConfigured)
                    throw new InvalidOperationException("O bot do Telegram ainda não está configurado no servidor.");
                restaurant.TelegramIntegrationEnabled = enabled;
                break;
            case "ifood":
                if (enabled)
                {
                    var config = await _ifoodConfig.TestMyConfigAsync(restaurantId, ct);
                    if (!config.Success)
                        throw new InvalidOperationException(config.ErrorMessage ?? "Valide o acesso ao iFood antes de ativar a integração.");
                }
                restaurant.IFoodIntegrationEnabled = enabled;
                break;
            case "planilhas":
                restaurant.SpreadsheetImportEnabled = enabled;
                break;
            default:
                throw new InvalidOperationException("Esta integração não está disponível para ativação.");
        }

        restaurant.UpdatedAtUtc = DateTime.UtcNow;
        _restaurants.Update(restaurant);
        await _restaurants.SaveChangesAsync(ct);
        return ToDto(restaurant);
    }

    private async Task<ISM.Domain.Entities.Restaurant> GetRestaurantAsync(int restaurantId, CancellationToken ct) =>
        await _restaurants.GetRestaurantByIdAsync(restaurantId, ct)
        ?? throw new InvalidOperationException($"Restaurante {restaurantId} não encontrado.");

    private static RestaurantIntegrationSettingsDto ToDto(ISM.Domain.Entities.Restaurant restaurant) => new()
    {
        TelegramEnabled = restaurant.TelegramIntegrationEnabled,
        IFoodEnabled = restaurant.IFoodIntegrationEnabled,
        SpreadsheetImportEnabled = restaurant.SpreadsheetImportEnabled
    };
}
