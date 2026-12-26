using System.Security.Claims;
using System.Text;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Horizonte.Api.Auth;

// Creates the tokens and defines how they are validated, side by side so both always agree.
public class JwtTokens
{
    private const string Issuer = "horizonte";
    private readonly SymmetricSecurityKey _key;

    public JwtTokens(string secret)
    {
        // HS256 needs a key of at least 256 bits. Failing at startup is clearer than failing at the first login.
        if (Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("Setting 'Jwt:Secret' must have at least 32 characters.");

        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }

    public string Create(User user) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = Issuer,
        Audience = Issuer,
        Subject = new ClaimsIdentity([new Claim("sub", user.Id.ToString()), new Claim("role", user.Role.ToString())]),
        Expires = DateTime.UtcNow.AddHours(8),
        SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
    });

    public void ConfigureValidation(JwtBearerOptions options)
    {
        options.MapInboundClaims = false; // keep the short claim names: "sub" and "role"
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Issuer,
            IssuerSigningKey = _key,
            RoleClaimType = "role"
        };
        options.Events = new JwtBearerEvents { OnTokenValidated = RejectInactiveUserAsync };
    }

    // A token lasts 8 hours, but a deactivated user must lose access right away.
    private static async Task RejectInactiveUserAsync(TokenValidatedContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<HorizonteDbContext>();
        var userId = context.Principal!.GetUserId();

        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive)) context.Fail("Inactive user.");
    }
}

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal) => int.Parse(principal.FindFirstValue("sub")!);
}
