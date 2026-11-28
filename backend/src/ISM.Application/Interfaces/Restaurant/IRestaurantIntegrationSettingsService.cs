using ISM.Application.DTOs.Restaurant;

namespace ISM.Application.Interfaces.Restaurant;

public interface IRestaurantIntegrationSettingsService
{
    Task<RestaurantIntegrationSettingsDto> GetAsync(int restaurantId, CancellationToken ct);
    Task<RestaurantIntegrationSettingsDto> SetAsync(int restaurantId, string integrationId, bool enabled, CancellationToken ct);
}
