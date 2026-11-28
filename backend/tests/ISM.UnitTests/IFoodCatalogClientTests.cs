using System.Net;
using System.Text;
using System.Text.Json;
using ISM.Application.Interfaces.Integrations.IFood;
using ISM.Application.Options;
using ISM.Application.Services.Integrations.IFood;
using ISM.Domain.Entities;
using Microsoft.Extensions.Options;

namespace ISM.UnitTests;

public sealed class IFoodCatalogClientTests
{
    [Fact]
    public async Task UpsertCategoryAsync_UsesCatalogRouteAndReturnsIdFromIFood()
    {
        var handler = new RecordingHandler(request => request.Method == HttpMethod.Get
            ? JsonResponse("[{\"catalogId\":\"catalog-123\"}]")
            : JsonResponse("{\"id\":\"ifood-category-456\"}"));
        var client = CreateClient(handler);

        var categoryId = await client.UpsertCategoryAsync(1, "Bebidas", CancellationToken.None);

        Assert.Equal("ifood-category-456", categoryId);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
        Assert.Equal("/catalog/v2.0/merchants/merchant-123/catalogs", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Post, handler.Requests[1].Method);
        Assert.Equal("/catalog/v2.0/merchants/merchant-123/catalogs/catalog-123/categories", handler.Requests[1].RequestUri!.AbsolutePath);

        using var body = JsonDocument.Parse(handler.Bodies[1]);
        Assert.Equal("Bebidas", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("AVAILABLE", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("DEFAULT", body.RootElement.GetProperty("template").GetString());
    }

    [Fact]
    public async Task UpsertItemAsync_SendsCompleteDefaultItemPayload()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = CreateClient(handler);

        var itemId = await client.UpsertItemAsync(1, 7, "category-1", "Suco", "Laranja natural", 12.5m, null, null, CancellationToken.None);

        Assert.True(Guid.TryParse(itemId, out _));
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("/catalog/v2.0/merchants/merchant-123/items", request.RequestUri!.AbsolutePath);

        using var body = JsonDocument.Parse(handler.Bodies[0]);
        var item = body.RootElement.GetProperty("item");
        Assert.Equal(itemId, item.GetProperty("id").GetString());
        Assert.Equal("category-1", item.GetProperty("categoryId").GetString());
        Assert.Equal(12.5m, item.GetProperty("price").GetProperty("value").GetDecimal());
        Assert.Equal("Suco", body.RootElement.GetProperty("products")[0].GetProperty("name").GetString());
        Assert.Empty(body.RootElement.GetProperty("optionGroups").EnumerateArray());
        Assert.Empty(body.RootElement.GetProperty("options").EnumerateArray());
    }

    [Fact]
    public async Task UpsertItemAsync_ReusesExistingIdsForUpdate()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = CreateClient(handler);

        var itemId = await client.UpsertItemAsync(1, 7, "category-1", "Suco", "Laranja natural", 12.5m, "existing-item", "existing-product", CancellationToken.None);

        Assert.Equal("existing-item", itemId);
        using var body = JsonDocument.Parse(handler.Bodies[0]);
        Assert.Equal("existing-item", body.RootElement.GetProperty("item").GetProperty("id").GetString());
        Assert.Equal("existing-product", body.RootElement.GetProperty("products")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task ValidateCatalogAccessAsync_RequiresAnAvailableCatalog()
    {
        var handler = new RecordingHandler(_ => JsonResponse("[]"));
        var client = CreateClient(handler);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.ValidateCatalogAccessAsync(1, CancellationToken.None));

        Assert.Contains("Nenhum catálogo", error.Message);
        Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
    }

    [Fact]
    public async Task GetItemsByCategoryAsync_CombinesItemAndProductResponse()
    {
        var handler = new RecordingHandler(_ => JsonResponse("""
            {"categoryId":"category-1","items":[{"id":"item-1","productId":"product-1","externalCode":"ISM-R1-D7"}],"products":[{"id":"product-1","name":"Suco"}],"optionGroups":[],"options":[]}
            """));
        var client = CreateClient(handler);

        var item = Assert.Single(await client.GetItemsByCategoryAsync(1, "category-1", CancellationToken.None));

        Assert.Equal("item-1", item.Id);
        Assert.Equal("Suco", item.Name);
        Assert.Equal("ISM-R1-D7", item.ExternalCode);
        Assert.Equal("product-1", item.ProductId);
        Assert.Equal("/catalog/v2.0/merchants/merchant-123/categories/category-1/items", handler.Requests[0].RequestUri!.AbsolutePath);
    }

    private static IFoodCatalogClient CreateClient(RecordingHandler handler)
    {
        var restaurants = new FakeRestaurantRepository();
        restaurants.Seed(new Restaurant { Id = 1, Name = "Teste", IFoodMerchantId = "merchant-123" });
        return new IFoodCatalogClient(
            new HttpClient(handler),
            new FakeIFoodAuthClient(),
            restaurants,
            Options.Create(new IFoodOptions { ApiBaseUrl = "https://merchant-api.ifood.test" }));
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return respond(request);
        }
    }
}
