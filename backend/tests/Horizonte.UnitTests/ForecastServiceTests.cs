using System.Globalization;
using Horizonte.Api.Domain;
using Horizonte.Api.Forecasting;

namespace Horizonte.UnitTests;

public class ForecastServiceTests
{
    private static readonly DateOnly Today = new(2027, 1, 1);
    private readonly ForecastService _service = new();

    private static DateOnly Day(int offset) => Today.AddDays(offset);
    private static DateOnly Date(string iso) => DateOnly.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public void Without_movements_the_balance_stays_flat_for_90_days()
    {
        var forecast = _service.Build(Today, 1000, [], []);

        Assert.Equal(90, forecast.Days.Count);
        Assert.Equal(Today, forecast.Days[0].Date);
        Assert.Equal(new DateOnly(2027, 3, 31), forecast.Days[^1].Date);
        Assert.All(forecast.Days, day => Assert.Equal(1000, day.Balance));
        Assert.Equal(1000, forecast.SafeToSpendToday);
        Assert.Empty(forecast.RiskWeeks);
    }

    [Fact]
    public void Each_day_adds_incomes_and_subtracts_payments()
    {
        var forecast = _service.Build(Today, 100,
            [new ExpectedIncome(500, Day(2), Recurrence.Unica)],
            [new DuePayment("Alquiler", 300, Day(1)), new DuePayment("Luz", 50, Day(2))]);

        Assert.Equal(new ForecastDay(Day(0), 0, 0, 100), forecast.Days[0]);
        Assert.Equal(new ForecastDay(Day(1), 0, 300, -200), forecast.Days[1]);
        Assert.Equal(new ForecastDay(Day(2), 500, 50, 250), forecast.Days[2]);
        Assert.Equal(250, forecast.Days[^1].Balance);
    }

    [Theory]
    [InlineData(Recurrence.Unica, new[] { 5 })]
    [InlineData(Recurrence.Semanal, new[] { 5, 12, 19, 26, 33, 40, 47, 54, 61, 68, 75, 82, 89 })]
    [InlineData(Recurrence.Quincenal, new[] { 5, 20, 35, 50, 65, 80 })]
    [InlineData(Recurrence.Mensual, new[] { 5, 36, 64 })] // 6 Jan, 6 Feb, 6 Mar
    public void Recurring_income_arrives_on_every_expected_day(Recurrence recurrence, int[] expectedDays)
    {
        var forecast = _service.Build(Today, 0, [new ExpectedIncome(100, Day(5), recurrence)], []);

        var daysWithIncome = forecast.Days.Where(d => d.Income > 0).Select(d => d.Date.DayNumber - Today.DayNumber);
        Assert.Equal(expectedDays, daysWithIncome);
    }

    [Fact]
    public void Monthly_income_on_day_31_uses_the_last_day_of_short_months()
    {
        var forecast = _service.Build(Today, 0, [new ExpectedIncome(100, new DateOnly(2026, 12, 31), Recurrence.Mensual)], []);

        var dates = forecast.Days.Where(d => d.Income > 0).Select(d => d.Date);
        Assert.Equal([new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)], dates);
    }

    [Fact]
    public void Income_dates_before_today_are_ignored_but_the_recurrence_continues()
    {
        // Weekly since 20 December: only the dates from today on count.
        var forecast = _service.Build(Today, 0, [new ExpectedIncome(100, new DateOnly(2026, 12, 20), Recurrence.Semanal)], []);

        Assert.Equal(new DateOnly(2027, 1, 3), forecast.Days.First(d => d.Income > 0).Date);
        Assert.Equal(1300, forecast.Days[^1].Balance); // 13 weekly dates inside the 90 days
    }

    [Fact]
    public void A_one_time_income_in_the_past_does_not_count()
    {
        var forecast = _service.Build(Today, 0, [new ExpectedIncome(100, Day(-1), Recurrence.Unica)], []);

        Assert.Equal(0, forecast.Days[^1].Balance);
    }

    [Fact]
    public void Irregular_income_is_the_sum_of_one_time_incomes_on_their_own_dates()
    {
        var forecast = _service.Build(Today, 0,
            [
                new ExpectedIncome(800, Day(3), Recurrence.Unica),
                new ExpectedIncome(150, Day(3), Recurrence.Unica),
                new ExpectedIncome(1200, Day(40), Recurrence.Unica)
            ], []);

        Assert.Equal(950, forecast.Days[3].Income);
        Assert.Equal(950, forecast.Days[39].Balance);
        Assert.Equal(2150, forecast.Days[40].Balance);
    }

    [Fact]
    public void An_overdue_payment_counts_today()
    {
        var forecast = _service.Build(Today, 500, [], [new DuePayment("Atrasado", 200, Day(-10))]);

        Assert.Equal(200, forecast.Days[0].Payments);
        Assert.Equal(300, forecast.Days[0].Balance);
    }

    [Fact]
    public void Payments_after_the_90_days_are_left_out()
    {
        var forecast = _service.Build(Today, 500, [], [new DuePayment("Último día", 100, Day(89)), new DuePayment("Fuera", 100, Day(90))]);

        Assert.Equal(400, forecast.Days[^1].Balance);
    }

    [Fact]
    public void Installments_of_a_purchase_lower_the_balance_month_by_month()
    {
        var installments = InstallmentPlan.Build(300, Day(9), 3)
            .Select(i => new DuePayment("Televisor", i.Amount, i.DueDate));

        var forecast = _service.Build(Today, 1000, [], installments);

        Assert.Equal(1000, forecast.Days[8].Balance);
        Assert.Equal(900, forecast.Days[9].Balance);  // 10 Jan
        Assert.Equal(800, forecast.Days[40].Balance); // 10 Feb
        Assert.Equal(700, forecast.Days[68].Balance); // 10 Mar
    }

    [Fact]
    public void Safe_amount_is_the_lowest_balance_of_the_period()
    {
        // 1000 today, 700 goes out on day 10 and 2000 comes in on day 20: the tight moment is day 10.
        var forecast = _service.Build(Today, 1000,
            [new ExpectedIncome(2000, Day(20), Recurrence.Unica)],
            [new DuePayment("Alquiler", 700, Day(10))]);

        Assert.Equal(300, forecast.SafeToSpendToday);
        Assert.Equal(2300, forecast.Days[^1].Balance);
    }

    [Fact]
    public void Spending_the_safe_amount_today_never_leaves_a_negative_day()
    {
        var incomes = new[] { new ExpectedIncome(900, Day(14), Recurrence.Quincenal) };
        var payments = new[] { new DuePayment("Alquiler", 600, Day(4)), new DuePayment("Cuota", 250, Day(33)) };
        var safe = _service.Build(Today, 1000, incomes, payments).SafeToSpendToday;

        var afterSpendingIt = _service.Build(Today, 1000 - safe, incomes, payments);
        var afterSpendingOneCentMore = _service.Build(Today, 1000 - safe - 0.01m, incomes, payments);

        Assert.Equal(0, afterSpendingIt.Days.Min(d => d.Balance));
        Assert.Empty(afterSpendingIt.RiskWeeks);
        Assert.NotEmpty(afterSpendingOneCentMore.RiskWeeks);
    }

    [Fact]
    public void Safe_amount_is_zero_when_some_day_goes_negative()
    {
        var forecast = _service.Build(Today, 100, [], [new DuePayment("Alquiler", 500, Day(10))]);

        Assert.Equal(0, forecast.SafeToSpendToday);
    }

    [Fact]
    public void A_negative_balance_today_is_already_a_risk()
    {
        var forecast = _service.Build(Today, -50, [], []);

        Assert.Equal(0, forecast.SafeToSpendToday);
        Assert.Equal(13, forecast.RiskWeeks.Count); // 12 full weeks and the last 6 days
        Assert.Equal(new RiskWeek(Day(0), Day(6), Day(0), -50), forecast.RiskWeeks[0]);
        Assert.Equal(new RiskWeek(Day(84), Day(89), Day(84), -50), forecast.RiskWeeks[^1]);
    }

    [Fact]
    public void Only_the_weeks_with_a_negative_day_are_reported()
    {
        // Negative from day 10 (second week) until the income of day 16 (third week).
        var forecast = _service.Build(Today, 100,
            [new ExpectedIncome(1000, Day(16), Recurrence.Unica)],
            [new DuePayment("Alquiler", 400, Day(10)), new DuePayment("Luz", 50, Day(15))]);

        Assert.Equal(
            [
                new RiskWeek(Day(7), Day(13), Day(10), -300),
                new RiskWeek(Day(14), Day(20), Day(14), -350)
            ],
            forecast.RiskWeeks);
    }

    [Fact]
    public void Income_reduction_only_affects_the_next_30_days()
    {
        var incomes = new[] { new ExpectedIncome(1000, Day(0), Recurrence.Quincenal) }; // days 0, 15, 30, 45, 60, 75

        var forecast = _service.Build(Today, 0, incomes, [], incomeReductionPercent: 40);

        Assert.Equal(600, forecast.Days[0].Income);
        Assert.Equal(600, forecast.Days[15].Income);
        Assert.Equal(1000, forecast.Days[30].Income);
        Assert.Equal(5200, forecast.Days[^1].Balance);
    }

    [Theory]
    [InlineData("2027-04-01", "2027-04-01")] // payday today in a 30-day month: May 1 stays whole
    [InlineData("2027-05-02", "2027-06-01")] // the day after payday: the next one is 30 days away
    [InlineData("2027-02-01", "2027-02-01")] // February: March 1, only 28 days later, stays whole
    public void Earning_less_changes_a_monthly_salary_exactly_once(string today, string reducedPayday)
    {
        var salary = new ExpectedIncome(1000, new DateOnly(2027, 1, 1), Recurrence.Mensual);

        var forecast = _service.Build(Date(today), 0, [salary], [], incomeReductionPercent: 40);

        var reduced = Assert.Single(forecast.Days, day => day.Income == 600);
        Assert.Equal(Date(reducedPayday), reduced.Date);
        var nextPayday = reduced.Date.AddMonths(1);
        Assert.Equal(1000, forecast.Days.Single(day => day.Date == nextPayday).Income);
    }

    [Fact]
    public void Earning_less_does_not_touch_a_salary_that_starts_after_30_days()
    {
        var salary = new ExpectedIncome(1000, Day(45), Recurrence.Mensual);

        var forecast = _service.Build(Today, 0, [salary], [], incomeReductionPercent: 40);

        Assert.Equal(1000, forecast.Days[45].Income);
    }

    [Fact]
    public void Earning_less_can_turn_a_safe_month_into_a_risk()
    {
        // The second income arrives two days after the rent and brings the balance back above zero.
        var incomes = new[] { new ExpectedIncome(1000, Day(5), Recurrence.Unica), new ExpectedIncome(400, Day(12), Recurrence.Unica) };
        var payments = new[] { new DuePayment("Alquiler", 900, Day(10)) };

        var normal = _service.Build(Today, 0, incomes, payments);
        var earningLess = _service.Build(Today, 0, incomes, payments, incomeReductionPercent: 25);

        Assert.Empty(normal.RiskWeeks);
        Assert.Equal(new RiskWeek(Day(7), Day(13), Day(10), -150), Assert.Single(earningLess.RiskWeeks));
    }

    [Fact]
    public void A_balance_of_exactly_zero_is_not_a_risk()
    {
        var forecast = _service.Build(Today, 100, [], [new DuePayment("Justo", 100, Day(3))]);

        Assert.Empty(forecast.RiskWeeks);
        Assert.Equal(0, forecast.SafeToSpendToday);
    }
}
