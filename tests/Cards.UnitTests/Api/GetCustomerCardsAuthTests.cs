using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Cards.Api.Domain;
using Cards.Api.Features.GetCustomerCards;
using Cards.UnitTests.Infrastructure.Security;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Cards.UnitTests.Api;

public class GetCustomerCardsAuthTests(CardsApiFactory factory) : IClassFixture<CardsApiFactory>
{
    private HttpClient ClientWith(string? token)
    {
        var client = factory.CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static CustomerCards NewCards(Guid customerId)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        return CustomerCards.IssueFrom(customerId, Guid.NewGuid(), "Maria Silva", 2, 1000m,
            new CardNumberGenerator(new SeededDigitSource(7)), clock);
    }

    [Fact]
    public async Task GetCards_NoToken_Returns401()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetCards_GarbageToken_Returns401()
    {
        // Arrange
        using var client = ClientWith("not.a.jwt");

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetCards_TokenSignedWithOtherKey_Returns401()
    {
        // Arrange
        var id = Guid.NewGuid();
        using var client = ClientWith(TestJwt.Mint(TestJwt.NewKey(), id));

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetCards_OtherCustomersToken_Returns404EmptyAndSkipsRepository()
    {
        // Arrange
        var target = Guid.NewGuid();
        using var client = ClientWith(TestJwt.Mint(factory.SigningKey, Guid.NewGuid()));
        factory.Repository.ClearReceivedCalls();

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{target}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        await factory.Repository.DidNotReceive().GetByCustomerIdAsync(target, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetCards_Owner_Returns200WithMaskedCardsOnly()
    {
        // Arrange
        var id = Guid.NewGuid();
        factory.Repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns(NewCards(id));
        using var client = ClientWith(TestJwt.Mint(factory.SigningKey, id));

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Maria", raw);
        var body = System.Text.Json.JsonSerializer.Deserialize<CustomerCardsResponse>(raw,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.Equal(id, body!.CustomerId);
        Assert.Equal(2, body.Cards.Count);
        Assert.All(body.Cards, c => Assert.StartsWith("**** **** **** ", c.MaskedNumber));
    }

    [Fact]
    public async Task GetCards_OwnerWithoutCards_Returns404Empty()
    {
        // Arrange
        var id = Guid.NewGuid();
        factory.Repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns((CustomerCards?)null);
        using var client = ClientWith(TestJwt.Mint(factory.SigningKey, id));

        // Act
        var response = await client.GetAsync($"/api/v1/cartoes/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_Anonymous_Returns200()
    {
        // Arrange
        using var client = ClientWith(null);

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
