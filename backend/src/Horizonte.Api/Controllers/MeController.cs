using System.ComponentModel.DataAnnotations;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

public record MeResponse(string Email, UserRole Role, decimal CurrentBalance);

public class BalanceRequest
{
    [Required(ErrorMessage = "Escribe tu saldo.")]
    [Range(-999_999_999.0, 999_999_999.0, ErrorMessage = "El saldo está fuera del rango permitido.")]
    [TwoDecimals]
    public decimal? CurrentBalance { get; set; }

    // The web sends the balance shown when editing started. Older clients may omit it.
    [TwoDecimals]
    public decimal? PreviousBalance { get; set; }
}

[ApiController]
[Route("api/me")]
public class MeController(HorizonteDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<MeResponse> Get()
    {
        var user = await db.Users.SingleAsync(u => u.Id == User.GetUserId());
        return new MeResponse(user.Email, user.Role, user.CurrentBalance);
    }

    [HttpPut("balance")]
    public async Task<IActionResult> UpdateBalance(BalanceRequest request)
    {
        var user = await db.Users.SingleAsync(u => u.Id == User.GetUserId());
        if (request.PreviousBalance is decimal previous && previous != user.CurrentBalance)
            return Problem("El saldo cambió mientras lo editabas. Vuelve a cargarlo antes de guardar.", statusCode: StatusCodes.Status409Conflict);

        // CurrentBalance is also a concurrency token for changes between this read and the UPDATE.
        user.CurrentBalance = request.CurrentBalance!.Value;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
