using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Horizonte.Api.Auth;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Services;
using Horizonte.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Controllers;

public class CreatePaymentCommitmentRequest
{
    [Required(ErrorMessage = "Escribe una descripción.")]
    [StringLength(120, ErrorMessage = "Usa 120 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Elige una categoría.")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Escribe el monto total.")]
    [Range(0.01, 999_999_999, ErrorMessage = "El monto debe ser mayor que cero.")]
    [TwoDecimals]
    public decimal? TotalAmount { get; set; }

    [Required(ErrorMessage = "Elige la fecha del primer vencimiento.")]
    [ReasonableDate]
    public DateOnly? FirstDueDate { get; set; }

    [Required(ErrorMessage = "Escribe el número de cuotas.")]
    [Range(1, 60, ErrorMessage = "Elige entre 1 y 60 cuotas.")]
    public int? InstallmentCount { get; set; }

    [Required(ErrorMessage = "Elige una prioridad.")]
    public Priority? Priority { get; set; }
}

// The amount, the first due date and the number of installments are fixed once the payment exists.
public class UpdatePaymentCommitmentRequest
{
    [Required(ErrorMessage = "Escribe una descripción.")]
    [StringLength(120, ErrorMessage = "Usa 120 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Elige una categoría.")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Elige una prioridad.")]
    public Priority? Priority { get; set; }

    // The version the user was looking at when they started editing.
    [Required(ErrorMessage = "Falta la versión del registro.")]
    public int? Version { get; set; }
}

public enum PaymentSort { FirstDueDate, Description, TotalAmount, Category, Priority }

public enum SortDirection { Asc, Desc }

// Query string of the list. Every field is optional and has a default.
public class PaymentCommitmentQuery
{
    [FromQuery(Name = "page")]
    [Range(1, 100_000, ErrorMessage = "La página empieza en 1.")]
    public int? Page { get; set; }

    [FromQuery(Name = "pageSize")]
    [Range(1, 100, ErrorMessage = "El tamaño de página va de 1 a 100.")]
    public int? PageSize { get; set; }

    [FromQuery(Name = "search")]
    [StringLength(120, ErrorMessage = "Usa 120 caracteres como máximo.")]
    [NoNullCharacter]
    public string? Search { get; set; }

    [FromQuery(Name = "categoryId")]
    public int? CategoryId { get; set; }

    [FromQuery(Name = "priority")]
    public Priority? Priority { get; set; }

    [FromQuery(Name = "sortBy")]
    public PaymentSort? SortBy { get; set; }

    [FromQuery(Name = "sortDir")]
    public SortDirection? SortDir { get; set; }
}

public record PaymentCommitmentListItem(
    int Id, string Description, int CategoryId, string CategoryName, decimal TotalAmount, DateOnly FirstDueDate,
    int InstallmentCount, int PaidInstallments, Priority Priority, int Version);

public record PagedResponse<T>(List<T> Items, int Total, int Page, int PageSize);

public record InstallmentResponse(int Number, decimal Amount, DateOnly DueDate, InstallmentStatus Status);

public record PaymentCommitmentResponse(
    int Id, string Description, int CategoryId, string CategoryName, decimal TotalAmount, DateOnly FirstDueDate,
    int InstallmentCount, Priority Priority, int Version, List<InstallmentResponse> Installments);

[ApiController]
[Route("api/payment-commitments")]
public class PaymentCommitmentsController(HorizonteDbContext db, PaymentCommitmentService service) : ControllerBase
{
    // Every query starts here, so a user can only reach their own payments.
    private IQueryable<PaymentCommitment> OwnCommitments => db.PaymentCommitments.Where(c => c.UserId == User.GetUserId());

    // Paging, filters and sorting all happen in the database. It always costs two SQL statements:
    // one COUNT and one SELECT that already brings the category name and the paid installments.
    [HttpGet]
    public async Task<PagedResponse<PaymentCommitmentListItem>> List([FromQuery] PaymentCommitmentQuery query)
    {
        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? 10;
        var commitments = OwnCommitments;

        if (!string.IsNullOrWhiteSpace(query.Search))
            commitments = commitments.Where(c => EF.Functions.ILike(c.Description, "%" + EscapeLike(query.Search.Trim()) + "%", "\\"));
        if (query.CategoryId is not null)
            commitments = commitments.Where(c => c.CategoryId == query.CategoryId);
        if (query.Priority is not null)
            commitments = commitments.Where(c => c.Priority == query.Priority);

        var total = await commitments.CountAsync();

        Expression<Func<PaymentCommitment, object>> sortKey = query.SortBy switch
        {
            PaymentSort.Description => c => c.Description,
            PaymentSort.TotalAmount => c => c.TotalAmount,
            PaymentSort.Category => c => c.Category!.Name,
            PaymentSort.Priority => c => c.Priority,
            _ => c => c.FirstDueDate
        };
        var sorted = query.SortDir == SortDirection.Desc ? commitments.OrderByDescending(sortKey) : commitments.OrderBy(sortKey);

        var items = await sorted
            .ThenBy(c => c.Id) // ties always come in the same order, so pages never repeat or skip a row
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new PaymentCommitmentListItem(
                c.Id, c.Description, c.CategoryId, c.Category!.Name, c.TotalAmount, c.FirstDueDate, c.InstallmentCount,
                c.Installments.Count(i => i.Status == InstallmentStatus.Pagada), c.Priority, c.Version))
            .ToListAsync();

        return new PagedResponse<PaymentCommitmentListItem>(items, total, page, pageSize);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentCommitmentResponse>> Get(int id)
    {
        var commitment = await OwnCommitments.Where(c => c.Id == id)
            .Select(c => new PaymentCommitmentResponse(
                c.Id, c.Description, c.CategoryId, c.Category!.Name, c.TotalAmount, c.FirstDueDate,
                c.InstallmentCount, c.Priority, c.Version,
                c.Installments.OrderBy(i => i.Number)
                    .Select(i => new InstallmentResponse(i.Number, i.Amount, i.DueDate, i.Status)).ToList()))
            .SingleOrDefaultAsync();

        return commitment is null ? NotFound() : commitment;
    }

    [HttpPost]
    public async Task<ActionResult<PaymentCommitmentResponse>> Create(CreatePaymentCommitmentRequest request)
    {
        if (request.TotalAmount < request.InstallmentCount * 0.01m)
            ModelState.AddModelError("totalAmount", "El monto es demasiado pequeño para ese número de cuotas.");
        if (!await IsPaymentCategoryAsync(request.CategoryId!.Value))
            ModelState.AddModelError("categoryId", "Elige una categoría de pago.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var commitment = await service.CreateAsync(new PaymentCommitment
        {
            UserId = User.GetUserId(),
            Description = request.Description!.Trim(),
            CategoryId = request.CategoryId.Value,
            TotalAmount = request.TotalAmount!.Value,
            FirstDueDate = request.FirstDueDate!.Value,
            InstallmentCount = request.InstallmentCount!.Value,
            Priority = request.Priority!.Value
        });

        var created = await Get(commitment.Id);
        return StatusCode(StatusCodes.Status201Created, created.Value);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PaymentCommitmentResponse>> Update(int id, UpdatePaymentCommitmentRequest request)
    {
        var commitment = await OwnCommitments.SingleOrDefaultAsync(c => c.Id == id);
        if (commitment is null) return NotFound();

        if (!await IsPaymentCategoryAsync(request.CategoryId!.Value))
        {
            ModelState.AddModelError("categoryId", "Elige una categoría de pago.");
            return ValidationProblem(ModelState);
        }

        commitment.Description = request.Description!.Trim();
        commitment.CategoryId = request.CategoryId.Value;
        commitment.Priority = request.Priority!.Value;

        // Optimistic concurrency: the UPDATE only matches the row if it still has the version the user saw
        // ("... WHERE Id = @id AND Version = @seen"). If someone changed it first, no row matches,
        // EF Core throws DbUpdateConcurrencyException and ConflictExceptionHandler answers 409.
        db.Entry(commitment).Property(c => c.Version).OriginalValue = request.Version!.Value;
        commitment.Version = request.Version.Value + 1;
        await db.SaveChangesAsync();

        return await Get(id);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var commitment = await OwnCommitments.SingleOrDefaultAsync(c => c.Id == id);
        if (commitment is null) return NotFound();

        db.PaymentCommitments.Remove(commitment); // the database deletes its installments too (cascade)
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/installments/{number:int}/pay")]
    public async Task<IActionResult> PayInstallment(int id, int number) =>
        await service.PayInstallmentAsync(User.GetUserId(), id, number) switch
        {
            PayResult.NotFound => NotFound(),
            PayResult.AlreadyPaid => Problem("Esta cuota ya está pagada.", statusCode: StatusCodes.Status409Conflict),
            _ => NoContent()
        };

    // In a LIKE pattern "%" and "_" are wildcards; escaped, they are searched as plain text.
    private static string EscapeLike(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private Task<bool> IsPaymentCategoryAsync(int categoryId) =>
        db.Categories.AnyAsync(c => c.Id == categoryId && c.Type == CategoryType.Pago);
}
