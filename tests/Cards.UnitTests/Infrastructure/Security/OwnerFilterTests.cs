using System.Security.Claims;

using Cards.Api.Infrastructure.Security;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Cards.UnitTests.Infrastructure.Security;

public class OwnerFilterTests
{
    private static readonly Guid Id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly object Sentinel = new();

    private static async Task<(object? Result, bool NextCalled)> Run(object? route, string? sub)
    {
        var http = new DefaultHttpContext();
        if (route is not null) http.Request.RouteValues["clienteId"] = route;
        var claims = sub is null ? [] : new[] { new Claim("sub", sub) };
        http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        var called = false;

        var result = await new OwnerFilter("clienteId").InvokeAsync(
            EndpointFilterInvocationContext.Create(http),
            _ => { called = true; return ValueTask.FromResult<object?>(Sentinel); });

        return (result, called);
    }

    [Fact]
    public async Task InvokeAsync_RouteMatchesSub_CallsNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run(Id.ToString(), Id.ToString());

        // Assert
        Assert.True(called);
        Assert.Same(Sentinel, result);
    }

    [Fact]
    public async Task InvokeAsync_SameGuidDifferentFormatting_CallsNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run(Id.ToString().ToUpperInvariant(), Id.ToString().ToLowerInvariant());

        // Assert
        Assert.True(called);
        Assert.Same(Sentinel, result);
    }

    [Fact]
    public async Task InvokeAsync_DifferentGuid_Returns404WithoutNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run(Id.ToString(), Guid.NewGuid().ToString());

        // Assert
        Assert.False(called);
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task InvokeAsync_NoSubClaim_Returns404WithoutNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run(Id.ToString(), null);

        // Assert
        Assert.False(called);
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task InvokeAsync_RouteNotAGuid_Returns404WithoutNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run("not-a-guid", Id.ToString());

        // Assert
        Assert.False(called);
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task InvokeAsync_RouteValueMissing_Returns404WithoutNext()
    {
        // Arrange
        // Act
        var (result, called) = await Run(null, Id.ToString());

        // Assert
        Assert.False(called);
        Assert.IsType<NotFound>(result);
    }
}
