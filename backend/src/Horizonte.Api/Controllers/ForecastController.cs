using System.ComponentModel.DataAnnotations;
using System.Data;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Forecasting;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

// CommitmentId is null for the installments of a simulated purchase: they do not exist in the database.
public record UpcomingPayment(int? CommitmentId, string Description, int Number, int InstallmentCount, decimal Amount, DateOnly DueDate);

public record ForecastResponse(
    DateOnly Today, decimal CurrentBalance, decimal SafeToSpendToday,
    decimal BalanceIn30Days, decimal BalanceIn60Days, decimal BalanceIn90Days,
    List<ForecastDay> Days, List<RiskWeek> RiskWeeks, List<UpcomingPayment> UpcomingPayments);

public record SimulationResponse(ForecastResponse Current, ForecastResponse Simulated);

public class SimulationRequest
{
    [ReasonableDate]
    public DateOnly? Today { get; set; }

    public InstallmentPlanRequest? Purchase { get; set; }

    [Range(0.0, 100.0, ErrorMessage = "Escribe un porcentaje entre 0 y 100.")]
    public decimal? IncomeReductionPercent { get; set; }
}

[ApiController]
[Route("api/forecast")]
public class ForecastController(HorizonteDbContext db, ForecastService forecasts) : ControllerBase
{
    // "today" comes from the browser, because the day changes at a different moment in each time zone.
    [HttpGet]
    public async Task<ForecastResponse> Get([FromQuery(Name = "today")] [ReasonableDate] DateOnly? today)
    {
        var data = await LoadAsync(today);
        return Build(data);
    }

    // Answers "what if...?" with the same calculation. Nothing is saved.
    [HttpPost("simulate")]
    public async Task<ActionResult<SimulationResponse>> Simulate(SimulationRequest request)
    {
        if (request.Purchase is null && request.IncomeReductionPercent is null)
        {
            ModelState.AddModelError("purchase", "Indica una compra en cuotas, una reducción de ingresos o ambas.");
            return ValidationProblem(ModelState);
        }

        var data = await LoadAsync(request.Today);
        var current = Build(data);

        if (request.Purchase is { } purchase)
        {
            var count = purchase.InstallmentCount!.Value;
            data.Pending.AddRange(InstallmentPlan.Build(purchase.TotalAmount!.Value, purchase.FirstDueDate!.Value, count)
                .Select(i => new UpcomingPayment(null, "Compra simulada", i.Number, count, i.Amount, i.DueDate)));
        }

        return new SimulationResponse(current, Build(data, request.IncomeReductionPercent ?? 0));
    }

    private record ForecastData(DateOnly Today, decimal Balance, List<ExpectedIncome> Incomes, List<UpcomingPayment> Pending);

    // Three short queries: the balance, the incomes and the installments still to be paid.
    private async Task<ForecastData> LoadAsync(DateOnly? today)
    {
        var userId = User.GetUserId();
        var start = today ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var lastDay = start.AddDays(ForecastService.HorizonDays - 1);

        // A payment changes both balance and pending installments. Read all three queries at
        // the same point in time, even if another request pays an installment between them.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var balance = await db.Users.Where(u => u.Id == userId).Select(u => u.CurrentBalance).SingleAsync();

        var incomes = await db.Incomes.Where(i => i.UserId == userId)
            .Select(i => new ExpectedIncome(i.Amount, i.Date, i.Recurrence))
            .ToListAsync();

        var pending = await db.Installments
            .Where(i => i.PaymentCommitment!.UserId == userId && i.Status == InstallmentStatus.Pendiente && i.DueDate <= lastDay)
            .OrderBy(i => i.DueDate).ThenBy(i => i.Id)
            .Select(i => new UpcomingPayment(
                i.PaymentCommitmentId, i.PaymentCommitment!.Description, i.Number, i.PaymentCommitment.InstallmentCount, i.Amount, i.DueDate))
            .ToListAsync();

        await snapshot.CommitAsync();
        return new ForecastData(start, balance, incomes, pending);
    }

    private ForecastResponse Build(ForecastData data, decimal incomeReductionPercent = 0)
    {
        var forecast = forecasts.Build(data.Today, data.Balance, data.Incomes,
            data.Pending.Select(p => new DuePayment(p.Description, p.Amount, p.DueDate)), incomeReductionPercent);

        // "N days" always counts today as the first one. The 30-day balance and the panel's list of upcoming
        // payments end on the same day (today + 29). Overdue installments are in the list too.
        var endOfThirtyDays = forecast.Days[29].Date;
        var upcoming = data.Pending.Where(p => p.DueDate <= endOfThirtyDays).OrderBy(p => p.DueDate).ToList();

        return new ForecastResponse(
            data.Today, data.Balance, forecast.SafeToSpendToday,
            forecast.Days[29].Balance, forecast.Days[59].Balance, forecast.Days[89].Balance,
            forecast.Days, forecast.RiskWeeks, upcoming);
    }
}
