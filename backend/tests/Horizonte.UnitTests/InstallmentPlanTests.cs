using Horizonte.Api.Domain;

namespace Horizonte.UnitTests;

public class InstallmentPlanTests
{
    [Theory]
    [InlineData(100, 3)]
    [InlineData(0.05, 3)]
    [InlineData(999.99, 7)]
    [InlineData(1200, 12)]
    [InlineData(50, 1)]
    public void Installments_always_add_up_to_the_total(decimal total, int count)
    {
        var installments = InstallmentPlan.Build(total, new DateOnly(2027, 1, 10), count);

        Assert.Equal(count, installments.Count);
        Assert.Equal(total, installments.Sum(i => i.Amount));
        Assert.Equal(Enumerable.Range(1, count), installments.Select(i => i.Number));
    }

    [Fact]
    public void The_last_installment_absorbs_the_cents_left_by_rounding()
    {
        var installments = InstallmentPlan.Build(100, new DateOnly(2027, 1, 10), 3);

        Assert.Equal([33.33m, 33.33m, 33.34m], installments.Select(i => i.Amount));
    }

    [Fact]
    public void Due_dates_are_monthly_and_respect_short_months()
    {
        var installments = InstallmentPlan.Build(400, new DateOnly(2027, 1, 31), 4);

        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 30)],
            installments.Select(i => i.DueDate));
    }
}
