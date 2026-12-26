namespace Horizonte.Api.Domain;

public class PaymentCommitment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public required string Description { get; set; }
    public decimal TotalAmount { get; set; }
    public DateOnly FirstDueDate { get; set; }
    public int InstallmentCount { get; set; }
    public Priority Priority { get; set; }

    // Optimistic concurrency: goes up by one on every change.
    public int Version { get; set; } = 1;

    public List<Installment> Installments { get; set; } = [];
}
