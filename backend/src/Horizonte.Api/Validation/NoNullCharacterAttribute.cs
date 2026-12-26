using System.ComponentModel.DataAnnotations;

namespace Horizonte.Api.Validation;

// PostgreSQL cannot store the NUL character: without this check the request would end in a 500.
public class NoNullCharacterAttribute : ValidationAttribute
{
    public NoNullCharacterAttribute() => ErrorMessage = "El texto contiene caracteres no válidos.";

    public override bool IsValid(object? value) => value is not string text || !text.Contains('\0');
}
