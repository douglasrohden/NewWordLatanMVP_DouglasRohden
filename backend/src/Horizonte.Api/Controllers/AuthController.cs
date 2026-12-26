using System.ComponentModel.DataAnnotations;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

public class LoginRequest
{
    [Required(ErrorMessage = "Escribe tu correo.")]
    [NoNullCharacter]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Escribe tu contraseña.")]
    public string? Password { get; set; }
}

public record LoginResponse(string Token);

[ApiController]
[Route("api/auth")]
public class AuthController(HorizonteDbContext db, JwtTokens tokens) : ControllerBase
{
    private static readonly PasswordHasher<User> Hasher = new();

    // Compared against when the email is unknown, so that case takes as long as a wrong password.
    private static readonly string NobodyHash = Hasher.HashPassword(new User { Email = "" }, Guid.NewGuid().ToString());

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var email = request.Email!.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email && u.IsActive);

        // Same answer and same work in every case, so nobody can find out which emails exist.
        var check = Hasher.VerifyHashedPassword(user!, user?.PasswordHash ?? NobodyHash, request.Password!);
        if (user is null || check == PasswordVerificationResult.Failed)
            return Problem("Correo o contraseña incorrectos.", statusCode: StatusCodes.Status401Unauthorized);

        return new LoginResponse(tokens.Create(user));
    }
}
