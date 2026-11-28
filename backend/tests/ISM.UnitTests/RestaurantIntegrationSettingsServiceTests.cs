using ISM.Application.Interfaces.Telegram;
using ISM.Application.Services.Restaurant;
using ISM.Domain.Entities;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ISM.UnitTests;

public sealed class RestaurantIntegrationSettingsServiceTests
{
    [Fact]
    public async Task SetAsync_DesligaPlanilhasESalvaEstado()
    {
        var repository = CreateRepository();
        var service = CreateService(repository);

        var result = await service.SetAsync(1, "planilhas", false, CancellationToken.None);

        Assert.False(result.SpreadsheetImportEnabled);
        Assert.False(repository.GetRestaurantByIdAsync(1).Result!.SpreadsheetImportEnabled);
        Assert.Equal(1, repository.SaveChangesCalls);
    }

    [Fact]
    public async Task SetAsync_AtivaEDesativaIFoodSemApagarCredenciais()
    {
        var repository = CreateRepository();
        var service = CreateService(repository);

        var enabled = await service.SetAsync(1, "ifood", true, CancellationToken.None);
        var disabled = await service.SetAsync(1, "ifood", false, CancellationToken.None);
        var restaurant = await repository.GetRestaurantByIdAsync(1);

        Assert.True(enabled.IFoodEnabled);
        Assert.False(disabled.IFoodEnabled);
        Assert.Equal("client", restaurant!.IFoodClientId);
        Assert.Equal("secret", restaurant.IFoodClientSecret);
        Assert.Equal("merchant", restaurant.IFoodMerchantId);
    }

    [Fact]
    public async Task SetAsync_AtivaIFoodMesmoSemValidacaoExterna()
    {
        var repository = CreateRepository(includeIFoodCredentials: false);
        var service = CreateService(repository);

        var result = await service.SetAsync(1, "ifood", true, CancellationToken.None);

        Assert.True(result.IFoodEnabled);
        Assert.True((await repository.GetRestaurantByIdAsync(1))!.IFoodIntegrationEnabled);
    }

    [Fact]
    public void SettingsDto_UsaNomeDePropriedadeEsperadoPeloFrontend()
    {
        var json = JsonSerializer.Serialize(new ISM.Application.DTOs.Restaurant.RestaurantIntegrationSettingsDto
        {
            IFoodEnabled = true
        });

        Assert.Contains("\"ifoodEnabled\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetAsync_RejeitaIntegraçãoIndisponivel()
    {
        var service = CreateService(CreateRepository());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SetAsync(1, "99food", true, CancellationToken.None));

        Assert.Contains("não está disponível", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static FakeRestaurantRepository CreateRepository(bool includeIFoodCredentials = true)
    {
        var repository = new FakeRestaurantRepository();
        repository.Seed(new Restaurant
        {
            Id = 1,
            Name = "Restaurante teste",
            CNPJ = "12345678901234",
            IFoodClientId = includeIFoodCredentials ? "client" : null,
            IFoodClientSecret = includeIFoodCredentials ? "secret" : null,
            IFoodMerchantId = includeIFoodCredentials ? "merchant" : null
        });
        return repository;
    }

    private static RestaurantIntegrationSettingsService CreateService(FakeRestaurantRepository repository)
    {
        var telegramOptions = Options.Create(new TelegramOptions
        {
            Enabled = true,
            BotToken = "123456:token",
            BotUsername = "ism_test_bot"
        });
        return new RestaurantIntegrationSettingsService(repository, telegramOptions);
    }
}
