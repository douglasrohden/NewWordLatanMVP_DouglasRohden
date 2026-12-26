using System.Net.Http.Headers;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.IntegrationTests;

public sealed class DatabaseTests(ApiFactory api)
{
    [Fact]
    public async Task Schema_comes_from_migrations_and_matches_the_model()
    {
        var applied = await api.QueryAsync(db => db.Database.GetAppliedMigrationsAsync());
        var pending = await api.QueryAsync(db => db.Database.GetPendingMigrationsAsync());
        var modelChangedWithoutMigration = await api.QueryAsync(db => Task.FromResult(db.Database.HasPendingModelChanges()));

        Assert.NotEmpty(applied);
        Assert.Empty(pending);
        Assert.False(modelChangedWithoutMigration);
    }

    [Fact]
    public async Task Seed_creates_one_user_per_role_and_runs_only_once()
    {
        // The API already seeded at startup: a second call must not duplicate anything.
        await api.QueryAsync(async db => { await DemoData.SeedAsync(db, DateOnly.FromDateTime(DateTime.UtcNow)); return true; });

        var admin = await api.QueryAsync(db => db.Users.SingleAsync(u => u.Email == "admin@horizonte.local"));
        var user = await api.QueryAsync(db => db.Users.SingleAsync(u => u.Email == "usuario@horizonte.local"));

        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Equal(UserRole.Usuario, user.Role);
        Assert.DoesNotContain("Admin123!", admin.PasswordHash);
        Assert.Equal(7, await api.QueryAsync(db => db.PaymentCommitments.CountAsync(c => c.UserId == user.Id)));
        string[] seededCategories = ["Salario", "Trabajo independiente", "Vivienda", "Servicios", "Educación", "Suscripciones", "Compras en cuotas"];
        Assert.Equal(7, await api.QueryAsync(db => db.Categories.CountAsync(c => seededCategories.Contains(c.Name))));
    }

    // Requirement 8: the sample data must show a week at risk, whatever the day the application is started.
    [Fact]
    public async Task Sample_data_shows_a_risk_week_for_the_test_user()
    {
        var client = api.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "usuario@horizonte.local", password = "Usuario123!" }, TestContext.Current.CancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await login.ReadAsync<LoginResponse>()).Token);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var forecast = await client.GetAsync<ForecastResponse>($"/api/forecast?today={today:yyyy-MM-dd}");

        Assert.Equal(640, forecast.CurrentBalance);
        Assert.Equal(0, forecast.SafeToSpendToday);
        Assert.NotEmpty(forecast.RiskWeeks);
        Assert.True(forecast.RiskWeeks[0].From <= today.AddDays(7));
        Assert.True(forecast.BalanceIn30Days > 0 && forecast.BalanceIn60Days > 0 && forecast.BalanceIn90Days > 0);
        Assert.Contains(forecast.UpcomingPayments, p => p.Description == "Seguro del celular" && p.DueDate < today); // overdue
        Assert.DoesNotContain(forecast.UpcomingPayments, p => p.Description == "Matrícula del curso");            // already paid
    }
}
