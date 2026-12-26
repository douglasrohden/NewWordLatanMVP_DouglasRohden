using System.ComponentModel.DataAnnotations;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

public class CategoryRequest
{
    [Required(ErrorMessage = "Escribe un nombre.")]
    [StringLength(60, ErrorMessage = "Usa 60 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Elige un tipo.")]
    public CategoryType? Type { get; set; }
}

// Only the name can change. The type is fixed, because payments and incomes already rely on it.
public class RenameCategoryRequest
{
    [Required(ErrorMessage = "Escribe un nombre.")]
    [StringLength(60, ErrorMessage = "Usa 60 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Name { get; set; }
}

[ApiController]
[Route("api/categories")]
public class CategoriesController(HorizonteDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<Category>> List() => db.Categories.OrderBy(c => c.Type).ThenBy(c => c.Name).ToListAsync();

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<ActionResult<Category>> Create(CategoryRequest request)
    {
        var category = new Category { Name = request.Name!.Trim(), Type = request.Type!.Value };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, category);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Rename(int id, RenameCategoryRequest request)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null) return NotFound();

        category.Name = request.Name!.Trim();
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null) return NotFound();

        db.Categories.Remove(category);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
