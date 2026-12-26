using System.ComponentModel.DataAnnotations;

namespace Horizonte.Api.Validation;

// Keeps dates in a sensible range, so adding days or months to them can never overflow.
public class ReasonableDateAttribute : ValidationAttribute
{
    public ReasonableDateAttribute() => ErrorMessage = "Elige una fecha entre los años 2000 y 2100.";

    public override bool IsValid(object? value) => value is not DateOnly date || date.Year is >= 2000 and <= 2100;
}
