using System.ComponentModel.DataAnnotations;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

// The fields are nullable so that a missing value gets our own "required" message.
public class IncomeRequest
{
    [Required(ErrorMessage = "Escribe una descripción.")]
    [StringLength(120, ErrorMessage = "Usa 120 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Description { get; set; }

    // Optional: an income can have no category.
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Escribe un monto.")]
    [Range(0.01, 999_999_999, ErrorMessage = "El monto debe ser mayor que cero.")]
    [TwoDecimals]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Elige una fecha.")]
    [ReasonableDate]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Elige cada cuánto se repite.")]
    public Recurrence? Recurrence { get; set; }
}

public record IncomeResponse(
    int Id, string Description, int? CategoryId, string? CategoryName, decimal Amount, DateOnly Date, Recurrence Recurrence);

[ApiController]
[Route("api/incomes")]
public class IncomesController(HorizonteDbContext db) : ControllerBase
{
    // Every query starts here, so a user can only reach their own incomes.
    private IQueryable<Income> OwnIncomes => db.Incomes.Where(i => i.UserId == User.GetUserId());

    [HttpGet]
    public Task<List<IncomeResponse>> List() => ToResponses(OwnIncomes.OrderBy(i => i.Date).ThenBy(i => i.Id)).ToListAsync();

    [HttpPost]
    public async Task<ActionResult<IncomeResponse>> Create(IncomeRequest request)
    {
        if (!await IsValidCategoryAsync(request.CategoryId)) return InvalidCategory();

        var income = new Income { UserId = User.GetUserId(), Description = "" };
        Apply(request, income);
        db.Incomes.Add(income);
        await db.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, await ToResponses(OwnIncomes.Where(i => i.Id == income.Id)).SingleAsync());
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<IncomeResponse>> Update(int id, IncomeRequest request)
    {
        var income = await OwnIncomes.SingleOrDefaultAsync(i => i.Id == id);
        if (income is null) return NotFound();
        if (!await IsValidCategoryAsync(request.CategoryId)) return InvalidCategory();

        Apply(request, income);
        await db.SaveChangesAsync();

        return await ToResponses(OwnIncomes.Where(i => i.Id == id)).SingleAsync();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var income = await OwnIncomes.SingleOrDefaultAsync(i => i.Id == id);
        if (income is null) return NotFound();

        db.Incomes.Remove(income);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static void Apply(IncomeRequest request, Income income)
    {
        income.Description = request.Description!.Trim();
        income.CategoryId = request.CategoryId;
        income.Amount = request.Amount!.Value;
        income.Date = request.Date!.Value;
        income.Recurrence = request.Recurrence!.Value;
    }

    // The category name comes in the same SQL statement (a LEFT JOIN), and is null when there is no category.
    private static IQueryable<IncomeResponse> ToResponses(IQueryable<Income> incomes) =>
        incomes.Select(i => new IncomeResponse(i.Id, i.Description, i.CategoryId, i.Category!.Name, i.Amount, i.Date, i.Recurrence));

    private async Task<bool> IsValidCategoryAsync(int? categoryId) =>
        categoryId is null || await db.Categories.AnyAsync(c => c.Id == categoryId && c.Type == CategoryType.Ingreso);

    private ActionResult InvalidCategory()
    {
        ModelState.AddModelError("categoryId", "Elige una categoría de ingreso.");
        return ValidationProblem(ModelState);
    }
}
