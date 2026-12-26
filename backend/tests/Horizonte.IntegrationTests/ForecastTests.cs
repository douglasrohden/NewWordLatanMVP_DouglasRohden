using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Data;
using Horizonte.Api.Forecasting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Horizonte.IntegrationTests;

// Requirement 7: the happy path of the forecast, from the API down to a real PostgreSQL.
public sealed class ForecastTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;
    private const string ForecastUrl = "/api/forecast?today=2027-01-01";

    // Balance 1000. Salary of 2000 on the 5th of every month. Rent of 1500 x 3 from the 3rd. A 600 purchase in 2 installments from the 20th.
    private async Task<(HttpClient Client, int UserId, int RentId)> NewUserWithDataAsync()
    {
        var (client, user) = await api.LoginAsNewUserAsync(balance: 1000);
        await client.PostAsJsonAsync("/api/incomes", new { description = "Salario", amount = 2000, date = "2027-01-05", recurrence = "Mensual" }, _cancel);
        var rent = await client.PostAsJsonAsync("/api/payment-commitments",
            await api.NewPaymentAsync(4500, installments: 3, firstDueDate: "2027-01-03", description: "Alquiler"), _cancel);
        await client.PostAsJsonAsync("/api/payment-commitments",
            await api.NewPaymentAsync(600, installments: 2, firstDueDate: "2027-01-20", description: "Televisor", priority: "NoEsencial"), _cancel);
        return (client, user.Id, (await rent.ReadAsync<PaymentCommitmentResponse>()).Id);
    }

    // "N días" counts today as the first one, so the 30-day window ends on today + 29.
    // Each window gets a payment on its last day and another one the day after.
    [Fact]
    public async Task Each_window_includes_its_last_day_and_not_the_next_one()
    {
        var (client, _) = await api.LoginAsNewUserAsync(balance: 1000);
        var today = new DateOnly(2027, 1, 1);
        foreach (var (daysAhead, amount) in new[] { (29, 1), (30, 2), (59, 4), (60, 8), (89, 16), (90, 32) })
            await client.PostAsJsonAsync("/api/payment-commitments",
                await api.NewPaymentAsync(amount, firstDueDate: $"{today.AddDays(daysAhead):yyyy-MM-dd}"), _cancel);

        var forecast = await client.GetAsync<ForecastResponse>(ForecastUrl);

        Assert.Equal(999, forecast.BalanceIn30Days); // only the payment of today + 29
        Assert.Equal(993, forecast.BalanceIn60Days); // and those of today + 30 and today + 59
        Assert.Equal(969, forecast.BalanceIn90Days); // and those of today + 60 and today + 89; today + 90 is outside
        Assert.Equal([today.AddDays(29)], forecast.UpcomingPayments.Select(p => p.DueDate));
    }

    [Fact]
    public async Task Builds_the_90_day_forecast_from_saved_incomes_and_installments()
    {
        var (client, _, rentId) = await NewUserWithDataAsync();

        var forecast = await client.GetAsync<ForecastResponse>(ForecastUrl);

        Assert.Equal(90, forecast.Days.Count);
        Assert.Equal(1000, forecast.CurrentBalance);
        Assert.Equal(new ForecastDay(new DateOnly(2027, 1, 3), 0, 1500, -500), forecast.Days[2]);
        Assert.Equal(new ForecastDay(new DateOnly(2027, 1, 5), 2000, 0, 1500), forecast.Days[4]);
        Assert.Equal(1200, forecast.BalanceIn30Days);  // 1000 - 1500 + 2000 - 300
        Assert.Equal(1400, forecast.BalanceIn60Days);  // - 1500 + 2000 - 300
        Assert.Equal(1900, forecast.BalanceIn90Days);  // - 1500 + 2000
        Assert.Equal(0, forecast.SafeToSpendToday);    // the rent is due before the salary arrives

        // The balance is below zero on 3-4 Jan, 3-4 Feb and 3-4 Mar.
        Assert.Equal(
            [
                new RiskWeek(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 7), new DateOnly(2027, 1, 3), -500),
                new RiskWeek(new DateOnly(2027, 1, 29), new DateOnly(2027, 2, 4), new DateOnly(2027, 2, 3), -300),
                new RiskWeek(new DateOnly(2027, 2, 26), new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 3), -100)
            ],
            forecast.RiskWeeks);

        Assert.Equal(
            [
                new UpcomingPayment(rentId, "Alquiler", 1, 3, 1500, new DateOnly(2027, 1, 3)),
                new UpcomingPayment(forecast.UpcomingPayments[1].CommitmentId, "Televisor", 1, 2, 300, new DateOnly(2027, 1, 20))
            ],
            forecast.UpcomingPayments);
    }

    [Fact]
    public async Task Paying_during_a_forecast_never_combines_the_old_balance_with_the_new_installments()
    {
        var (client, _, rentId) = await NewUserWithDataAsync();
        var payment = new BeforeInstallmentsQuery(async () =>
        {
            var response = await client.PostAsync($"/api/payment-commitments/{rentId}/installments/1/pay", null, _cancel);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        });
        await using var forecastApi = api.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<HorizonteDbContext>(options => options.AddInterceptors(payment))));
        var reader = forecastApi.CreateClient();
        reader.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;

        var during = await reader.GetAsync<ForecastResponse>(ForecastUrl);
        var after = await client.GetAsync<ForecastResponse>(ForecastUrl);

        Assert.Equal(1000, during.CurrentBalance);
        Assert.Equal(-500, after.CurrentBalance);
        Assert.Equal(1200, during.BalanceIn30Days);
        Assert.Equal(during.BalanceIn30Days, after.BalanceIn30Days);
    }

    // Force the other request to finish between the two reads, without relying on timing.
    private sealed class BeforeInstallmentsQuery(Func<Task> pay) : DbCommandInterceptor
    {
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM \"Installments\"")) await pay();
            return result;
        }
    }

    [Fact]
    public async Task A_paid_installment_leaves_the_forecast_and_the_balance()
    {
        var (client, _, rentId) = await NewUserWithDataAsync();

        await client.PostAsync($"/api/payment-commitments/{rentId}/installments/1/pay", null, _cancel);
        var forecast = await client.GetAsync<ForecastResponse>(ForecastUrl);

        Assert.Equal(-500, forecast.CurrentBalance);
        Assert.Equal(0, forecast.Days[2].Payments);
        Assert.Equal(1200, forecast.BalanceIn30Days); // same result: the money left earlier, but it is the same money
        Assert.DoesNotContain(forecast.UpcomingPayments, p => p.Description == "Alquiler");
    }

    // Requirement 5: the forecast only uses the data of the logged-in user.
    [Fact]
    public async Task Does_not_mix_data_of_other_users()
    {
        await NewUserWithDataAsync();
        var (other, _) = await api.LoginAsNewUserAsync(balance: 50);

        var forecast = await other.GetAsync<ForecastResponse>(ForecastUrl);

        Assert.All(forecast.Days, day => Assert.Equal(50, day.Balance));
        Assert.Empty(forecast.UpcomingPayments);
    }

    [Fact]
    public async Task Simulation_shows_the_impact_and_saves_nothing()
    {
        var (client, userId, _) = await NewUserWithDataAsync();
        var commitmentsBefore = await api.QueryAsync(db => db.PaymentCommitments.CountAsync(c => c.UserId == userId));

        var response = await client.PostAsJsonAsync("/api/forecast/simulate", new
        {
            today = "2027-01-01",
            purchase = new { totalAmount = 900, installmentCount = 3, firstDueDate = "2027-01-10" },
            incomeReductionPercent = 50
        }, _cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.ReadAsync<SimulationResponse>();
        Assert.Equal(1200, simulation.Current.BalanceIn30Days);
        Assert.Equal(-100, simulation.Simulated.BalanceIn30Days);  // 1200 - 1000 (half salary) - 300 (first installment)
        Assert.Equal(1900 - 1000 - 900, simulation.Simulated.BalanceIn90Days);
        Assert.Contains(simulation.Simulated.UpcomingPayments, p => p is { CommitmentId: null, Description: "Compra simulada", Amount: 300 });
        Assert.True(simulation.Simulated.RiskWeeks.Count > simulation.Current.RiskWeeks.Count);

        Assert.Equal(commitmentsBefore, await api.QueryAsync(db => db.PaymentCommitments.CountAsync(c => c.UserId == userId)));
        Assert.Equal(1200, (await client.GetAsync<ForecastResponse>(ForecastUrl)).BalanceIn30Days);
    }

    [Fact]
    public async Task Simulation_rejects_a_purchase_that_would_create_zero_value_installments()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var purchase = await api.NewPaymentAsync(0.05m, installments: 10);

        var simulation = await client.PostAsJsonAsync("/api/forecast/simulate", new { purchase }, _cancel);
        var creation = await client.PostAsJsonAsync("/api/payment-commitments", purchase, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(simulation, "purchase.totalAmount");
        await ProblemAssert.HasFieldErrorsAsync(creation, "totalAmount");
    }

    [Fact]
    public async Task Simulation_accepts_exactly_one_cent_per_installment()
    {
        var (client, _) = await api.LoginAsNewUserAsync(balance: 1);
        var response = await client.PostAsJsonAsync("/api/forecast/simulate", new
        {
            today = "2027-01-01",
            purchase = new { totalAmount = 0.03m, installmentCount = 3, firstDueDate = "2027-01-01" }
        }, _cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.ReadAsync<SimulationResponse>();
        Assert.Equal(0.99m, simulation.Simulated.BalanceIn30Days);
        Assert.Equal(0.97m, simulation.Simulated.BalanceIn90Days);
        Assert.Equal(1m, simulation.Current.BalanceIn90Days);
    }

    [Fact]
    public async Task Invalid_simulation_gets_errors_by_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var empty = await client.PostAsJsonAsync("/api/forecast/simulate", new { }, _cancel);
        var invalid = await client.PostAsJsonAsync("/api/forecast/simulate",
            new { purchase = new { totalAmount = 0, installmentCount = 99 }, incomeReductionPercent = 150 }, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(empty, "purchase");
        await ProblemAssert.HasFieldErrorsAsync(invalid, "purchase.totalAmount", "purchase.installmentCount", "purchase.firstDueDate", "incomeReductionPercent");
    }
}
