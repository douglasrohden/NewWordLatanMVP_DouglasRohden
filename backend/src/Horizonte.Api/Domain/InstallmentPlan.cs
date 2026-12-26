namespace Horizonte.Api.Domain;

public static class InstallmentPlan
{
    // Splits the total into equal monthly installments. The last one absorbs the cents left by rounding,
    // so the installments always add up to the total.
    public static List<Installment> Build(decimal totalAmount, DateOnly firstDueDate, int count)
    {
        var regularAmount = Math.Floor(totalAmount / count * 100) / 100;

        return Enumerable.Range(1, count)
            .Select(number => new Installment
            {
                Number = number,
                Amount = number < count ? regularAmount : totalAmount - regularAmount * (count - 1),
                DueDate = firstDueDate.AddMonths(number - 1), // AddMonths keeps the day or uses the last day of a shorter month
                Status = InstallmentStatus.Pendiente
            })
            .ToList();
    }
}
