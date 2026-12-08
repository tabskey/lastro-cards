using Cards.Api.Domain;
using Cards.Api.Features.GetCustomerCards;
using Cards.Api.Features.IssueCards;
using Cards.Api.Features.RequestCard;
using Cards.Api.Infrastructure;
using Cards.Api.Infrastructure.Security;

using MassTransit;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using MongoDB.Bson;
using MongoDB.Driver;

using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, config) => config
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

var mongoConnection = builder.Configuration.GetConnectionString("Cards")
    ?? throw new InvalidOperationException("Missing connection string 'ConnectionStrings:Cards' (env var ConnectionStrings__Cards).");

CardsMongoMapping.Register();
var mongoClient = new MongoClient(mongoConnection);
var mongoDb = mongoClient.GetDatabase("cards");
builder.Services.AddSingleton<IMongoClient>(mongoClient);
builder.Services.AddSingleton(mongoDb);
builder.Services.AddSingleton<ICustomerCardsRepository, CustomerCardsRepository>();
builder.Services.AddHostedService<MongoIndexInitializer>();
builder.Services.AddSingleton<IRandomDigitSource, CryptoRandomDigitSource>();
builder.Services.AddSingleton<CardNumberGenerator>();
builder.Services.AddScoped<GetCustomerCardsHandler>();
builder.Services.AddScoped<RequestCardHandler>();
builder.Services.AddSingleton(TimeProvider.System);
// The binder appends config items to array defaults, so the arrays are read on their own to replace them.
var resilienceSection = builder.Configuration.GetSection(ConsumerResilienceOptions.Section);
var resilience = (resilienceSection.Get<ConsumerResilienceOptions>() ?? new()) with
{
    RetryIntervals = resilienceSection.GetSection(nameof(ConsumerResilienceOptions.RetryIntervals)).Get<TimeSpan[]>() ?? new ConsumerResilienceOptions().RetryIntervals,
    RedeliveryIntervals = resilienceSection.GetSection(nameof(ConsumerResilienceOptions.RedeliveryIntervals)).Get<TimeSpan[]>() ?? new ConsumerResilienceOptions().RedeliveryIntervals,
};
builder.Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(resilience));

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? throw new InvalidOperationException("RabbitMq:Host is not configured");
var rabbitUser = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException("RabbitMq:Username is not configured");
var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException("RabbitMq:Password is not configured");

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<PropostaGeradaConsumer, PropostaGeradaConsumerDefinition>();
    x.AddDelayedMessageScheduler();
    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host(rabbitHost, "/", h =>
        {
            h.Username(rabbitUser);
            h.Password(rabbitPassword);
        });
        cfg.UseDelayedMessageScheduler();
        cfg.ConfigureEndpoints(ctx);
    });
});

builder.Services.Configure<JwtValidationOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton(sp =>
{
    var path = sp.GetRequiredService<IOptions<JwtValidationOptions>>().Value.PublicKeyPath;
    // Relative paths resolve against the content root, not the working directory.
    var full = string.IsNullOrWhiteSpace(path) ? path : Path.GetFullPath(path, builder.Environment.ContentRootPath);
    return RsaKeyLoader.LoadPublic(full);
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<RsaSecurityKey, IOptions<JwtValidationOptions>>((o, key, jwt) =>
    {
        o.MapInboundClaims = false;
        o.IncludeErrorDetails = false; // don't tell callers which check failed
        o.TokenValidationParameters = JwtValidation.Parameters(jwt.Value, key);
    });
builder.Services.AddAuthorization();

builder.Services.AddHealthChecks()
    .AddAsyncCheck("mongodb", async ct =>
    {
        try
        {
            await mongoDb.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy($"MongoDB unreachable: {ex.GetType().Name}");
        }
    });

var app = builder.Build();

// Fail fast if the JWT public key is missing or invalid.
_ = app.Services.GetRequiredService<RsaSecurityKey>();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGetCustomerCards();
app.MapRequestCard();

app.Run();
