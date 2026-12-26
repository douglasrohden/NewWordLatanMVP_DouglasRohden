using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Horizonte.Api.Errors;

// Every error of the API is a ProblemDetails (RFC 7807). The texts are defined only here.
public static class ApiErrors
{
    public static void SetSpanishTitle(ProblemDetailsContext context) =>
        context.ProblemDetails.Title = context.ProblemDetails.Status switch
        {
            400 => "Hay datos no válidos",
            401 => "Necesitas iniciar sesión",
            403 => "No tienes permiso para esta acción",
            404 => "No encontramos lo que buscas",
            405 => "Esa operación no existe para esta dirección",
            409 => "La operación entra en conflicto con los datos actuales",
            413 => "La petición es demasiado grande",
            415 => "El formato de la petición no es válido",
            500 => "Ocurrió un error inesperado",
            503 => "El servicio no está disponible",
            _ => context.ProblemDetails.Title
        };

    // Messages for values that cannot even be read from the query string, such as "page=abc".
    public static void UseSpanishMessages(DefaultModelBindingMessageProvider messages)
    {
        messages.SetAttemptedValueIsInvalidAccessor((value, _) => $"El valor '{value}' no es válido.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
        messages.SetValueIsInvalidAccessor(value => $"El valor '{value}' no es válido.");
        messages.SetValueMustNotBeNullAccessor(value => $"El valor '{value}' no es válido.");
    }

    // When the JSON body cannot be read (text where a number goes, an unknown option, a broken document),
    // the framework reports it in English under the path "$.field". We report it like any other
    // validation error: under "field" and in Spanish.
    public static void TranslateUnreadableBody(ActionContext context)
    {
        var errors = context.ModelState;
        var jsonPaths = errors.Keys.Where(key => key == "" || key.StartsWith('$')).ToList();
        if (jsonPaths.Count == 0) return;

        // The framework also reports the action parameter itself as "required", which only adds noise.
        foreach (var parameter in context.ActionDescriptor.Parameters) errors.Remove(parameter.Name);

        foreach (var path in jsonPaths)
        {
            errors.Remove(path);
            var field = path.TrimStart('$', '.');
            errors.AddModelError(field, field == "" ? "El cuerpo de la petición no es un JSON válido." : "El valor no tiene el formato esperado.");
        }
    }
}

// Turns the conflicts detected by the database into a 409. Any other exception stays a 500.
public class ConflictExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellation)
    {
        var detail = exception switch
        {
            DbUpdateConcurrencyException =>
                "Otra persona o pestaña cambió estos datos. Vuelve a cargarlos e inténtalo de nuevo.",
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                "Ya existe un registro con esos datos.",
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation } } =>
                "No se puede completar porque otros datos dependen de este registro.",
            _ => null
        };
        if (detail is null) return false;

        context.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status409Conflict, Detail = detail }
        });
    }
}
