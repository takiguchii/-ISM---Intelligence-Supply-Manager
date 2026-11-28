using System.Text.Json.Serialization;

namespace ISM.Application.DTOs.Restaurant;

public sealed class RestaurantIntegrationSettingsDto
{
    public bool TelegramEnabled { get; set; }
    [JsonPropertyName("ifoodEnabled")]
    public bool IFoodEnabled { get; set; }
    public bool SpreadsheetImportEnabled { get; set; }
}

public sealed class SetIntegrationEnabledDto
{
    public bool Enabled { get; set; }
}
