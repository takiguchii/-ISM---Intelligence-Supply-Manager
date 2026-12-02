using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ISM.Application.Interfaces.Integrations.IFood;
using ISM.Application.Options;
using ISM.Domain.Interfaces;
using Microsoft.Extensions.Options;


namespace ISM.Application.Services.Integrations.IFood;

public sealed class IFoodCatalogClient : IIFoodCatalogClient
{
    private readonly HttpClient _httpClient;
    private readonly IIFoodAuthClient _authClient;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly IFoodOptions  _options;

    public IFoodCatalogClient(
        HttpClient httpClient,
        IIFoodAuthClient authClient,
        IRestaurantRepository restaurantRepository,
        IOptions<IFoodOptions> options)
    {
        _httpClient = httpClient;
        _authClient = authClient;
        _restaurantRepository = restaurantRepository;
        _options = options.Value;
    }

    public async Task<string> UpsertCategoryAsync(int restaurantId, string name, CancellationToken ct)
    {
        var merchantId = await GetMerchantIdOrThrowAsync(restaurantId, ct);
        var catalogId = await GetCatalogIdAsync(restaurantId, merchantId, ct);
        var categoryId = Guid.NewGuid().ToString();

        var payload = new
        {
            id = categoryId,
            name,
            status = "AVAILABLE",
            index = 0,
            template = "DEFAULT"
        };

        using var response = await SendAsync(restaurantId, HttpMethod.Post, $"/catalog/v2.0/merchants/{merchantId}/catalogs/{catalogId}/categories", payload, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(body)) return categoryId;

        var created = global::System.Text.Json.JsonSerializer.Deserialize<IFoodCategoryResponse>(body);
        return string.IsNullOrWhiteSpace(created?.Id) ? categoryId : created.Id;
    }

    public async Task<string> UpsertItemAsync(int restaurantId, int dishId, string ifoodCategoryId, string name, string description, decimal price, string? ifoodItemId, string? ifoodProductId, CancellationToken ct)
    {
        if (price <= 0)
            throw new InvalidOperationException($"O prato '{name}' precisa ter preço maior que zero para ser publicado no iFood.");

        var merchantId = await GetMerchantIdOrThrowAsync(restaurantId, ct);
        var itemId = string.IsNullOrWhiteSpace(ifoodItemId) ? Guid.NewGuid().ToString() : ifoodItemId;
        var productId = string.IsNullOrWhiteSpace(ifoodProductId) ? Guid.NewGuid().ToString() : ifoodProductId;

        var payload = new
        {
            item = new
            {
                id = itemId,
                type = "DEFAULT",
                categoryId = ifoodCategoryId,
                status = "AVAILABLE",
                price = new { value = price },
                index = 0,
                productId,
                externalCode = $"ISM-R{restaurantId}-D{dishId}"
            },
            products = new[]
            {
                new { id = productId, name, description, externalCode = $"ISM-R{restaurantId}-D{dishId}-PRODUCT" }
            },
            optionGroups = Array.Empty<object>(),
            options = Array.Empty<object>()
        };

        using var _ = await SendAsync(restaurantId, HttpMethod.Put, $"/catalog/v2.0/merchants/{merchantId}/items", payload, ct);
        return itemId;
    }

    public async Task<IReadOnlyCollection<IFoodCategoryInfo>> GetCategoriesAsync(int restaurantId, CancellationToken ct)
    {
        var merchantId = await GetMerchantIdOrThrowAsync(restaurantId, ct);
        var catalogId = await GetCatalogIdAsync(restaurantId, merchantId, ct);
        using var response = await SendAsync(restaurantId, HttpMethod.Get,
            $"/catalog/v2.0/merchants/{merchantId}/catalogs/{catalogId}/categories", null, ct);
        var categories = await response.Content.ReadFromJsonAsync<List<IFoodCategoryResponse>>(cancellationToken: ct) ?? [];
        return categories
            .Where(category => !string.IsNullOrWhiteSpace(category.Id) && !string.IsNullOrWhiteSpace(category.Name))
            .Select(category => new IFoodCategoryInfo(category.Id, category.Name))
            .ToArray();
    }

    public async Task<IReadOnlyCollection<IFoodCatalogItemInfo>> GetItemsByCategoryAsync(int restaurantId, string ifoodCategoryId, CancellationToken ct)
    {
        var merchantId = await GetMerchantIdOrThrowAsync(restaurantId, ct);
        using var response = await SendAsync(restaurantId, HttpMethod.Get,
            $"/catalog/v2.0/merchants/{merchantId}/categories/{ifoodCategoryId}/items", null, ct);
        var catalogItems = await response.Content.ReadFromJsonAsync<IFoodCategoryItemsResponse>(cancellationToken: ct)
                           ?? new IFoodCategoryItemsResponse();
        var productsById = catalogItems.Products.ToDictionary(product => product.Id, product => product.Name);

        return catalogItems.Items
            .Where(item => !string.IsNullOrWhiteSpace(item.Id) && productsById.ContainsKey(item.ProductId))
            .Select(item => new IFoodCatalogItemInfo(item.Id, productsById[item.ProductId], item.ExternalCode, item.ProductId))
            .ToArray();
    }

    public async Task SetItemAvailabilityAsync(int restaurantId, string ifoodItemId, bool isAvailable, CancellationToken ct)
    {
        var merchantId = await GetMerchantIdOrThrowAsync(restaurantId, ct);
        var payload = new { itemId = ifoodItemId, status = isAvailable ? "AVAILABLE" : "UNAVAILABLE" };
        using var _ = await SendAsync(restaurantId, HttpMethod.Patch, $"/catalog/v2.0/merchants/{merchantId}/items/status", payload, ct);
    }

    private async Task<string> GetCatalogIdAsync(int restaurantId, string merchantId, CancellationToken ct)
    {
        using var response = await SendAsync(restaurantId, HttpMethod.Get, $"/catalog/v2.0/merchants/{merchantId}/catalogs", null, ct);
        var catalogs = await response.Content.ReadFromJsonAsync<List<IFoodCatalogResponse>>(cancellationToken: ct);
        return catalogs?.FirstOrDefault()?.CatalogId
            ?? throw new InvalidOperationException("Nenhum catálogo encontrado para este merchant no iFood.");
    }

    public async Task ValidateCatalogAccessAsync(int restaurantId, CancellationToken ct)
    {
        _ = await GetCategoriesAsync(restaurantId, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(int restaurantId, HttpMethod method, string path, object? payload, CancellationToken ct)
    {
        var token = await _authClient.GetAccessTokenAsync(restaurantId, ct);
        using var request = new HttpRequestMessage(method, $"{_options.ApiBaseUrl}{path}");
        if (payload is not null)
            request.Content = JsonContent.Create(payload);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Chamada ao catálogo do iFood falhou (HTTP {(int)response.StatusCode}) em {path}: {body}");
        }
        return response;
    }

    private async Task<string> GetMerchantIdOrThrowAsync(int restaurantId, CancellationToken ct)
    {
        var restaurant = await _restaurantRepository.GetRestaurantByIdAsync(restaurantId, ct);
        var merchantId = restaurant?.IFoodMerchantId;
        return !string.IsNullOrWhiteSpace(merchantId)
            ? merchantId
            : throw new InvalidOperationException("MerchantId do iFood não configurado para este restaurante.");
    }

    private sealed class IFoodCategoryResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }

    private sealed class IFoodCategoryItemsResponse
    {
        [JsonPropertyName("items")]
        public List<IFoodItemResponse> Items { get; set; } = [];

        [JsonPropertyName("products")]
        public List<IFoodProductResponse> Products { get; set; } = [];
    }

    private sealed class IFoodItemResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("productId")]
        public string ProductId { get; set; } = string.Empty;

        [JsonPropertyName("externalCode")]
        public string? ExternalCode { get; set; }
    }

    private sealed class IFoodProductResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }

    private sealed class IFoodCatalogResponse
    {
        [JsonPropertyName("catalogId")]
        public string CatalogId { get; set; } = string.Empty;
    }
}
