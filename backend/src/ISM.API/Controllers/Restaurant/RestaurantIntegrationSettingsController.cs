using ISM.Application.DTOs.Restaurant;
using ISM.Application.Interfaces.Restaurant;
using ISM.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ISM.API.Controllers.Restaurant;

[ApiController]
[Authorize]
public sealed class RestaurantIntegrationSettingsController : ControllerBase
{
    private readonly IRestaurantIntegrationSettingsService _service;
    private readonly ICurrentUser _currentUser;

    public RestaurantIntegrationSettingsController(IRestaurantIntegrationSettingsService service, ICurrentUser currentUser)
    {
        _service = service;
        _currentUser = currentUser;
    }

    [HttpGet("api/me/restaurant/integrations")]
    [Authorize(Policy = IsmPolicies.RestaurantManagerOrAbove)]
    public async Task<ActionResult<RestaurantIntegrationSettingsDto>> GetMySettings(CancellationToken ct)
    {
        if (!_currentUser.RestaurantId.HasValue) return BadRequest("Usuário não pertence a um restaurante.");
        return Ok(await _service.GetAsync(_currentUser.RestaurantId.Value, ct));
    }

    [HttpPut("api/me/restaurant/integrations/{integrationId}")]
    [Authorize(Policy = IsmPolicies.RestaurantManagerOrAbove)]
    public async Task<ActionResult<RestaurantIntegrationSettingsDto>> SetMyIntegration(
        string integrationId, [FromBody] SetIntegrationEnabledDto request, CancellationToken ct)
    {
        if (!_currentUser.RestaurantId.HasValue) return BadRequest("Usuário não pertence a um restaurante.");
        return await SetAsync(_currentUser.RestaurantId.Value, integrationId, request.Enabled, ct);
    }

    [HttpGet("api/restaurants/{restaurantId:int}/integrations")]
    [Authorize(Policy = IsmPolicies.SuperAdminOnly)]
    public async Task<ActionResult<RestaurantIntegrationSettingsDto>> GetRestaurantSettings(int restaurantId, CancellationToken ct) =>
        Ok(await _service.GetAsync(restaurantId, ct));

    [HttpPut("api/restaurants/{restaurantId:int}/integrations/{integrationId}")]
    [Authorize(Policy = IsmPolicies.SuperAdminOnly)]
    public async Task<ActionResult<RestaurantIntegrationSettingsDto>> SetRestaurantIntegration(
        int restaurantId, string integrationId, [FromBody] SetIntegrationEnabledDto request, CancellationToken ct) =>
        await SetAsync(restaurantId, integrationId, request.Enabled, ct);

    private async Task<ActionResult<RestaurantIntegrationSettingsDto>> SetAsync(int restaurantId, string integrationId, bool enabled, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.SetAsync(restaurantId, integrationId, enabled, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
