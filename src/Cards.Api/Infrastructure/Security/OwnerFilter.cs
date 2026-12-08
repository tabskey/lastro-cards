namespace Cards.Api.Infrastructure.Security;

public sealed class OwnerFilter(string routeParameter) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var routeId = http.Request.RouteValues[routeParameter]?.ToString();
        var sub = http.User.FindFirst("sub")?.Value;

        // 404, not 403: a caller cannot tell "not yours" from "does not exist" (IDOR).
        return Guid.TryParse(routeId, out var resource) && Guid.TryParse(sub, out var owner) && resource == owner
            ? next(context)
            : ValueTask.FromResult<object?>(Results.NotFound());
    }
}

public static class OwnerFilterExtensions
{
    public static RouteHandlerBuilder RequireOwner(this RouteHandlerBuilder builder, string routeParameter) =>
        builder.RequireAuthorization().AddEndpointFilter(new OwnerFilter(routeParameter));
}
