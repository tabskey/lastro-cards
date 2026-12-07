using Cards.Api.Domain;
using Cards.Api.Infrastructure;

using Microsoft.Extensions.Diagnostics.HealthChecks;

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

app.MapHealthChecks("/health");

app.Run();
