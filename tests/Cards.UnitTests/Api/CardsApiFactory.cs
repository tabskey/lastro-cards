using System.Security.Cryptography;

using Cards.Api.Domain;

using MassTransit;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Cards.UnitTests.Api;

public sealed class CardsApiFactory : WebApplicationFactory<Program>
{
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), $"lastro-test-{Guid.NewGuid():N}.pem");

    public ICustomerCardsRepository Repository { get; } = Substitute.For<ICustomerCardsRepository>();

    // Private half stays in memory: the app under test only ever sees the public PEM.
    public RsaSecurityKey SigningKey { get; }

    public CardsApiFactory()
    {
        var rsa = RSA.Create(2048);
        SigningKey = new RsaSecurityKey(rsa);
        File.WriteAllText(_keyPath, rsa.ExportSubjectPublicKeyInfoPem());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("RabbitMq:Host", "rabbit.invalid");
        builder.UseSetting("RabbitMq:Username", "guest");
        builder.UseSetting("RabbitMq:Password", "guest");
        builder.UseSetting("ConnectionStrings:Cards", "mongodb://127.0.0.1:1/?serverSelectionTimeoutMS=1000");
        builder.UseSetting("Jwt:PublicKeyPath", _keyPath);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Repository);
            services.AddMassTransitTestHarness();
            // /health must never open real Mongo/RabbitMQ connections.
            services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Clear());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_keyPath)) File.Delete(_keyPath);
    }
}
