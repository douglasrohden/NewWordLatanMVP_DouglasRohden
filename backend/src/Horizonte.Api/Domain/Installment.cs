namespace Horizonte.Api.Domain;

public class Installment
{
    public int Id { get; set; }
    public int PaymentCommitmentId { get; set; }
    public PaymentCommitment? PaymentCommitment { get; set; }
    public int Number { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public InstallmentStatus Status { get; set; }
}
