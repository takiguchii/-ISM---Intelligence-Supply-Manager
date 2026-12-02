namespace ISM.Application.Interfaces.Integrations.IFood;

public interface IIFoodCatalogClient
{
    Task ValidateCatalogAccessAsync(int restaurantId, CancellationToken ct);
    Task<IReadOnlyCollection<IFoodCategoryInfo>> GetCategoriesAsync(int restaurantId, CancellationToken ct);
    Task<IReadOnlyCollection<IFoodCatalogItemInfo>> GetItemsByCategoryAsync(int restaurantId, string ifoodCategoryId, CancellationToken ct);
    Task<string> UpsertCategoryAsync(int restaurantId, string name, CancellationToken ct); //atualiza ou cria categoria dentro do ifood
    Task<string> UpsertItemAsync(int restaurantId, int dishId, string ifoodCategoryId, string name, string description, decimal price, string? ifoodItemId, string? ifoodProductId, CancellationToken ct); //atualiza ou cria itens dentro do ifood
    Task SetItemAvailabilityAsync(int restaurantId, string ifoodItemId, bool isAvailable, CancellationToken ct); //verifica disponibilidade de um item com base no estoque
}

public sealed record IFoodCategoryInfo(string Id, string Name);
public sealed record IFoodCatalogItemInfo(string Id, string Name, string? ExternalCode = null, string? ProductId = null);
