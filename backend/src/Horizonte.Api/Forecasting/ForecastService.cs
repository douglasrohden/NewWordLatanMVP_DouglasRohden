using Horizonte.Api.Domain;

namespace Horizonte.Api.Forecasting;

public record ExpectedIncome(decimal Amount, DateOnly Date, Recurrence Recurrence);

public record DuePayment(string Description, decimal Amount, DateOnly DueDate);

public record ForecastDay(DateOnly Date, decimal Income, decimal Payments, decimal Balance);

// A week (7 days counted from today) in which the balance goes below zero on at least one day.
public record RiskWeek(DateOnly From, DateOnly To, DateOnly FirstNegativeDay, decimal LowestBalance);

public record Forecast(decimal SafeToSpendToday, List<ForecastDay> Days, List<RiskWeek> RiskWeeks);

// The central rule of Horizonte. Pure code: it receives data and returns data, with no database and no clock.
public class ForecastService
{
    public const int HorizonDays = 90;
    // "What if I earn less?" changes the next 30 days. A monthly income changes exactly once, on its next
    // date: a fixed number of days would sometimes miss the salary and sometimes cut it twice.
    public const int IncomeReductionDays = 30;

    // incomeReductionPercent is only for simulations (see IncomeReductionDays).
    public Forecast Build(DateOnly today, decimal currentBalance, IEnumerable<ExpectedIncome> incomes,
        IEnumerable<DuePayment> pendingPayments, decimal incomeReductionPercent = 0)
    {
        var lastDay = today.AddDays(HorizonDays - 1);
        var incomeByDay = new Dictionary<DateOnly, decimal>();
        var paymentsByDay = new Dictionary<DateOnly, decimal>();

        foreach (var income in incomes)
        {
            var isNext = true; // the first date from today on
            foreach (var date in Occurrences(income, today, lastDay))
            {
                var reduced = income.Recurrence == Recurrence.Mensual
                    ? isNext && date <= today.AddDays(IncomeReductionDays) // the next payday can be 30 days away
                    : date < today.AddDays(IncomeReductionDays);
                var amount = reduced ? Math.Round(income.Amount * (100 - incomeReductionPercent) / 100, 2) : income.Amount;
                incomeByDay[date] = incomeByDay.GetValueOrDefault(date) + amount;
                isNext = false;
            }
        }

        foreach (var payment in pendingPayments.Where(p => p.DueDate <= lastDay))
        {
            // An overdue payment is still owed, so it counts today.
            var date = payment.DueDate < today ? today : payment.DueDate;
            paymentsByDay[date] = paymentsByDay.GetValueOrDefault(date) + payment.Amount;
        }

        var days = new List<ForecastDay>();
        var balance = currentBalance;
        for (var date = today; date <= lastDay; date = date.AddDays(1))
        {
            var income = incomeByDay.GetValueOrDefault(date);
            var payments = paymentsByDay.GetValueOrDefault(date);
            balance += income - payments;
            days.Add(new ForecastDay(date, income, payments, balance));
        }

        // Spending X today lowers every future balance by X. So the most that can be spent
        // without any day going below zero is the lowest balance of the whole period.
        var safeToSpendToday = Math.Max(0, days.Min(d => d.Balance));

        var riskWeeks = days.Chunk(7)
            .Where(week => week.Any(d => d.Balance < 0))
            .Select(week => new RiskWeek(week[0].Date, week[^1].Date, week.First(d => d.Balance < 0).Date, week.Min(d => d.Balance)))
            .ToList();

        return new Forecast(safeToSpendToday, days, riskWeeks);
    }

    // The dates on which an income arrives between today and the last day.
    // Earlier dates are ignored: that money is already part of the current balance.
    private static IEnumerable<DateOnly> Occurrences(ExpectedIncome income, DateOnly today, DateOnly lastDay)
    {
        for (var n = 0; ; n++)
        {
            var date = income.Recurrence switch
            {
                Recurrence.Semanal => income.Date.AddDays(7 * n),
                Recurrence.Quincenal => income.Date.AddDays(15 * n),
                Recurrence.Mensual => income.Date.AddMonths(n), // from the original date, so "day 31" comes back after a short month
                _ => income.Date
            };

            if (date > lastDay) yield break;
            if (date >= today) yield return date;
            if (income.Recurrence == Recurrence.Unica) yield break;
        }
    }
}
