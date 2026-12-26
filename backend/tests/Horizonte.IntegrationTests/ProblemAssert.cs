using System.Net;
using Microsoft.AspNetCore.Mvc;

namespace Horizonte.IntegrationTests;

// Checks that an error uses the single format of the API: ProblemDetails, with "errors" by field when it is a 400.
public static class ProblemAssert
{
    private static readonly Dictionary<HttpStatusCode, string> SpanishTitles = new()
    {
        [HttpStatusCode.BadRequest] = "Hay datos no válidos",
        [HttpStatusCode.Unauthorized] = "Necesitas iniciar sesión",
        [HttpStatusCode.Forbidden] = "No tienes permiso para esta acción",
        [HttpStatusCode.NotFound] = "No encontramos lo que buscas",
        [HttpStatusCode.MethodNotAllowed] = "Esa operación no existe para esta dirección",
        [HttpStatusCode.Conflict] = "La operación entra en conflicto con los datos actuales",
        [HttpStatusCode.UnsupportedMediaType] = "El formato de la petición no es válido",
        [HttpStatusCode.ServiceUnavailable] = "El servicio no está disponible"
    };

    public static async Task<ValidationProblemDetails> HasProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.ReadAsync<ValidationProblemDetails>();
        Assert.Equal((int)expected, problem!.Status);
        Assert.Equal(SpanishTitles[expected], problem.Title);
        return problem;
    }

    public static async Task HasFieldErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        var problem = await HasProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(fields.Order(), problem.Errors.Keys.Order());
    }
}
