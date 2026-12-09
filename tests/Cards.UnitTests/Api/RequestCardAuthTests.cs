using System.Net;
using System.Net.Http.Headers;

using Cards.Api.Domain;
using Cards.UnitTests.Infrastructure.Security;

using NSubstitute;

namespace Cards.UnitTests.Api;

public class RequestCardAuthTests(CardsApiFactory factory) : IClassFixture<CardsApiFactory>
{
    private HttpClient ClientWith(string? token)
    {
        var client = factory.CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task RequestCard_NoToken_Returns401()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.PostAsync($"/api/v1/cartoes/{Guid.NewGuid()}", null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RequestCard_OtherCustomersToken_Returns404EmptyAndSkipsRepository()
    {
        // Arrange
        var target = Guid.NewGuid();
        using var client = ClientWith(TestJwt.Mint(factory.SigningKey, Guid.NewGuid()));
        factory.Repository.ClearReceivedCalls();

        // Act
        var response = await client.PostAsync($"/api/v1/cartoes/{target}", null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        await factory.Repository.DidNotReceiveWithAnyArgs().TryAddCardAsync(default, default!, default);
    }
}
