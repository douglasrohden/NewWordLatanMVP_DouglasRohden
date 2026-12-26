using System.Net.Http.Headers;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

// One API and one database container for the whole test run.
[assembly: AssemblyFixture(typeof(Horizonte.IntegrationTests.ApiFactory))]

namespace Horizonte.IntegrationTests;

// Runs the real API in memory against a real PostgreSQL inside a throwaway container.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same image as docker-compose.yml: tests and app use the same database engine.
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync();

        // Start the API here, once. Otherwise two test classes running in parallel could both start it.
        StartServer();
    }

    public Task StopDatabaseAsync() => _database.StopAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Horizonte", _database.GetConnectionString());
        builder.UseSetting("Jwt:Secret", "integration-tests-only-not-a-real-secret");
        builder.UseSetting("SeedDemoData", "true");
    }

    // A client logged in as a brand new user, so tests never share data.
    public async Task<(HttpClient Client, User User)> LoginAsNewUserAsync(UserRole role = UserRole.Usuario, decimal balance = 0, string? password = null)
    {
        var user = new User { Email = $"{Guid.NewGuid()}@test.local", Role = role, CurrentBalance = balance };
        if (password is not null) user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        await QueryAsync(db => { db.Users.Add(user); return db.SaveChangesAsync(); });

        var client = CreateClient();
        var token = Services.GetRequiredService<JwtTokens>().Create(user);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, user);
    }

    public Task<int> PaymentCategoryIdAsync() =>
        QueryAsync(db => db.Categories.Where(c => c.Type == CategoryType.Pago).OrderBy(c => c.Id).Select(c => c.Id).FirstAsync());

    // A valid body for POST /api/payment-commitments.
    public async Task<object> NewPaymentAsync(decimal totalAmount, int installments = 1, string firstDueDate = "2027-01-10",
        string description = "Pago de prueba", string priority = "Esencial", int? categoryId = null) => new
    {
        description,
        categoryId = categoryId ?? await PaymentCategoryIdAsync(),
        totalAmount,
        firstDueDate,
        installmentCount = installments,
        priority
    };

    // Direct database access, to prepare data and to check what was really saved.
    public async Task<T> QueryAsync<T>(Func<HorizonteDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<HorizonteDbContext>());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
