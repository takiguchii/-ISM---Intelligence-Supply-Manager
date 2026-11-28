using ISM.Application.DTOs.Menu;
using ISM.Application.Interfaces.Integrations.IFood;
using ISM.Application.Interfaces.Menu;
using ISM.Domain.Interfaces;

namespace ISM.Application.Services.Menu;

public sealed class IFoodCatalogSyncService : IIFoodCatalogSyncService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly IDishRepository _dishRepository;
    private readonly IIFoodCatalogClient _catalogClient;
    private readonly IRestaurantRepository _restaurantRepository;

    public IFoodCatalogSyncService(ICategoryRepository categoryRepository, IDishRepository dishRepository, IIFoodCatalogClient catalogClient, IRestaurantRepository restaurantRepository)
    {
        _categoryRepository = categoryRepository;
        _dishRepository = dishRepository;
        _catalogClient = catalogClient;
        _restaurantRepository = restaurantRepository;
    }

    public async Task<IFoodCatalogSyncResultDto> SyncRestaurantCatalogAsync(int restaurantId, CancellationToken ct)
    {
        var restaurant = await _restaurantRepository.GetRestaurantByIdAsync(restaurantId, ct)
            ?? throw new InvalidOperationException($"Restaurante {restaurantId} não encontrado.");
        if (!restaurant.IFoodIntegrationEnabled)
            throw new InvalidOperationException("A integração com o iFood está desligada para este restaurante.");

        var categoriesSynced = 0;
        var categories = await _categoryRepository.GetAllCategoriesAsync(restaurantId, ct);
        var categoriesById = categories.ToDictionary(c => c.Id);
        var remoteCategories = (await _catalogClient.GetCategoriesAsync(restaurantId, ct)).ToList();

        foreach (var category in categories.Where(c => c.IsActive && c.IFoodCategoryId is null))
        {
            var matchingCategories = remoteCategories
                .Where(remote => NamesMatch(remote.Name, category.Name))
                .ToArray();

            if (matchingCategories.Length > 1)
                throw new InvalidOperationException($"Há mais de uma categoria chamada '{category.Name}' no iFood. Resolva a duplicidade antes de sincronizar.");

            var ifoodId = matchingCategories.Length == 1
                ? matchingCategories[0].Id
                : await _catalogClient.UpsertCategoryAsync(restaurantId, category.Name, ct);
            await _categoryRepository.UpdateIFoodCategoryIdAsync(category.Id, ifoodId, ct);
            categoriesById[category.Id].IFoodCategoryId = ifoodId;
            if (matchingCategories.Length == 0)
                remoteCategories.Add(new IFoodCategoryInfo(ifoodId, category.Name));
            categoriesSynced++;
        }

        var itemsSynced = 0;
        var dishes = await _dishRepository.GetAllDishesAsync(restaurantId, cancellationToken: ct);
        var remoteItemsByCategory = new Dictionary<string, List<IFoodCatalogItemInfo>>();

        foreach (var dish in dishes.Where(d => d.IsActive))
        {
            if (!categoriesById.TryGetValue(dish.CategoryId, out var category) || !category.IsActive || category.IFoodCategoryId is null)
                continue;

            if (!remoteItemsByCategory.TryGetValue(category.IFoodCategoryId, out var remoteItems))
            {
                remoteItems = (await _catalogClient.GetItemsByCategoryAsync(restaurantId, category.IFoodCategoryId, ct)).ToList();
                remoteItemsByCategory[category.IFoodCategoryId] = remoteItems;
            }

            var externalCode = $"ISM-R{restaurantId}-D{dish.Id}";
            var matchingItems = !string.IsNullOrWhiteSpace(dish.IFoodItemId)
                ? remoteItems.Where(remote => string.Equals(remote.Id, dish.IFoodItemId, StringComparison.OrdinalIgnoreCase)).ToArray()
                : [];
            if (matchingItems.Length == 0)
                matchingItems = remoteItems
                    .Where(remote => string.Equals(remote.ExternalCode, externalCode, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
            if (matchingItems.Length == 0)
                matchingItems = remoteItems.Where(remote => NamesMatch(remote.Name, dish.Name)).ToArray();

            if (matchingItems.Length > 1)
                throw new InvalidOperationException($"Há mais de um prato chamado '{dish.Name}' na categoria '{category.Name}' do iFood. Resolva a duplicidade antes de sincronizar.");

            var existingItem = matchingItems.SingleOrDefault();
            var ifoodId = await _catalogClient.UpsertItemAsync(
                restaurantId,
                dish.Id,
                category.IFoodCategoryId,
                dish.Name,
                dish.Description,
                dish.Price,
                existingItem?.Id,
                existingItem?.ProductId,
                ct);
            await _dishRepository.UpdateIFoodItemIdAsync(dish.Id, ifoodId, ct);
            if (matchingItems.Length == 0)
                remoteItems.Add(new IFoodCatalogItemInfo(ifoodId, dish.Name, externalCode));
            itemsSynced++;
        }

        return new IFoodCatalogSyncResultDto { CategoriesSynced = categoriesSynced, ItemsSynced = itemsSynced };
    }

    public async Task<IFoodCatalogStatusDto> GetStatusAsync(int restaurantId, CancellationToken ct)
    {
        var categories = await _categoryRepository.GetAllCategoriesAsync(restaurantId, ct);
        var dishes = await _dishRepository.GetAllDishesAsync(restaurantId, cancellationToken: ct);

        return new IFoodCatalogStatusDto
        {
            TotalCategories = categories.Count(c => c.IsActive),
            CategoriesSynced = categories.Count(c => c.IsActive && c.IFoodCategoryId is not null),
            TotalDishes = dishes.Count(d => d.IsActive),
            DishesSynced = dishes.Count(d => d.IsActive && d.IFoodItemId is not null)
        };
    }

    private static bool NamesMatch(string left, string right) =>
        string.Equals(NormalizeName(left), NormalizeName(right), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeName(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();
}
