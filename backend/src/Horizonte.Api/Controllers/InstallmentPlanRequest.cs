using System.ComponentModel.DataAnnotations;
using Horizonte.Api.Validation;

namespace Horizonte.Api.Controllers;

// A simulated purchase must be possible to save with the same amount, count and due date.
public class InstallmentPlanRequest : IValidatableObject
{
    [Required(ErrorMessage = "Escribe el monto total.")]
    [Range(0.01, 999_999_999, ErrorMessage = "El monto debe estar entre 0,01 y 999 999 999.")]
    [TwoDecimals]
    public decimal? TotalAmount { get; set; }

    [Required(ErrorMessage = "Escribe el número de cuotas.")]
    [Range(1, 60, ErrorMessage = "Elige entre 1 y 60 cuotas.")]
    public int? InstallmentCount { get; set; }

    [Required(ErrorMessage = "Elige la fecha del primer vencimiento.")]
    [ReasonableDate]
    public DateOnly? FirstDueDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TotalAmount < InstallmentCount * 0.01m)
            yield return new ValidationResult("El monto es demasiado pequeño para ese número de cuotas.", ["totalAmount"]);
    }
}
