namespace Horizonte.Api.Domain;

public class Income
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public required string Description { get; set; }

    // Optional. When present it is a category of type Ingreso.
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public decimal Amount { get; set; }

    // Date of the first payment; the next ones follow the recurrence.
    public DateOnly Date { get; set; }
    public Recurrence Recurrence { get; set; }
}
