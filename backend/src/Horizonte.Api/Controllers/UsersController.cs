using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

public record UserResponse(int Id, string Email, UserRole Role, bool IsActive);

[ApiController]
[Route("api/users")]
[Authorize(Roles = nameof(UserRole.Admin))]
public class UsersController(HorizonteDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<UserResponse>> List() =>
        db.Users.OrderBy(u => u.Email).Select(u => new UserResponse(u.Id, u.Email, u.Role, u.IsActive)).ToListAsync();

    // A deactivated user cannot log in and their current token stops working (see JwtTokens).
    [HttpPost("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (id == User.GetUserId())
            return Problem("No puedes desactivar tu propia cuenta.", statusCode: StatusCodes.Status409Conflict);

        return await SetActiveAsync(id, false);
    }

    [HttpPost("{id:int}/activate")]
    public Task<IActionResult> Activate(int id) => SetActiveAsync(id, true);

    private async Task<IActionResult> SetActiveAsync(int id, bool isActive)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();

        user.IsActive = isActive;
        await db.SaveChangesAsync();
        return NoContent();
    }
}
