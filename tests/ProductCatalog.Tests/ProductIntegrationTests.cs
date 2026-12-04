using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductCatalog.Api.Data;
using ProductCatalog.Api.Models;
using Xunit;

namespace ProductCatalog.Tests;

public class ProductIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ProductIntegrationTests(WebApplicationFactory<Program> factory)
    {
        // Priorité à la variable d'environnement (CI), sinon conteneur local
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__CatalogDbConnection")
            ?? "Server=localhost,1433;Database=CatalogTestDb;User Id=sa;Password=DevOpsPass2026!#;TrustServerCertificate=True;";

        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:CatalogDbConnection", connectionString);

            builder.ConfigureServices(services =>
            {
                // Retire toute configuration existante du DbContext
                var toRemove = services
                    .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>)
                             || d.ServiceType == typeof(DbContextOptions)
                             || (d.ServiceType.IsGenericType
                                 && d.ServiceType.GenericTypeArguments.Length == 1
                                 && d.ServiceType.GenericTypeArguments[0] == typeof(AppDbContext)))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                // Connexion directe au vrai moteur SQL Server
                services.AddDbContext<AppDbContext>(options =>
                    options.UseSqlServer(connectionString));
            });
        });
    }

    // Test d'intégration : persistance réelle dans SQL Server
    [Fact]
    public async Task AddProduct_And_VerifyPersistenceInRealDatabase()
    {
        var client = _factory.CreateClient();
        var uniqueName = "Serveur-Rack-" + Guid.NewGuid().ToString().Substring(0, 6);
        var product = new Product { Name = uniqueName, Price = 1299.99m };

        // 1. Insertion via l'endpoint API
        var postResponse = await client.PostAsJsonAsync("/api/CreateProduct", product);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        // 2. Vérification directe en interrogeant la BD
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var persistedProduct = await db.Products.FirstOrDefaultAsync(p => p.Name == uniqueName);

        Assert.NotNull(persistedProduct);
        Assert.Equal(1299.99m, persistedProduct.Price);
    }
}