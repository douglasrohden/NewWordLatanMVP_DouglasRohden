using System.ComponentModel.DataAnnotations;

namespace Horizonte.Api.Validation;

// Money is stored with two decimals. A third one would be rounded silently by the database, so we reject it.
public class TwoDecimalsAttribute : ValidationAttribute
{
    public TwoDecimalsAttribute() => ErrorMessage = "Usa como máximo dos decimales.";

    public override bool IsValid(object? value) => value is not decimal amount || decimal.Round(amount, 2) == amount;
}
