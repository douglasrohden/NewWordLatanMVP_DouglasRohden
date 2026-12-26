using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Services;

public enum PayResult { Paid, NotFound, AlreadyPaid }

public class PaymentCommitmentService(HorizonteDbContext db)
{
    // Writes two tables inside one transaction: if any installment fails, the commitment is undone too.
    public async Task<PaymentCommitment> CreateAsync(PaymentCommitment commitment)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        db.PaymentCommitments.Add(commitment);
        await db.SaveChangesAsync(); // first write: the commitment, which now has its Id

        var installments = InstallmentPlan.Build(commitment.TotalAmount, commitment.FirstDueDate, commitment.InstallmentCount);
        foreach (var installment in installments) installment.PaymentCommitmentId = commitment.Id;
        db.Installments.AddRange(installments);
        await db.SaveChangesAsync(); // second write: every installment

        // Without this line nothing is kept: leaving the method early rolls everything back.
        await transaction.CommitAsync();
        return commitment;
    }

    // Marks the installment, takes the money out of the balance and raises the payment's version in a
    // single save (one transaction). Status, balance and version are concurrency tokens: if another
    // request changed one of them in the meantime, nothing is saved and the API answers 409.
    public async Task<PayResult> PayInstallmentAsync(int userId, int commitmentId, int number)
    {
        var installment = await db.Installments.Include(i => i.PaymentCommitment).SingleOrDefaultAsync(i =>
            i.PaymentCommitmentId == commitmentId && i.Number == number && i.PaymentCommitment!.UserId == userId);
        if (installment is null) return PayResult.NotFound;
        if (installment.Status == InstallmentStatus.Pagada) return PayResult.AlreadyPaid;

        var user = await db.Users.SingleAsync(u => u.Id == userId);
        installment.Status = InstallmentStatus.Pagada;
        installment.PaymentCommitment!.Version++; // a tab that has not seen this can no longer edit or delete it
        user.CurrentBalance -= installment.Amount;
        await db.SaveChangesAsync();
        return PayResult.Paid;
    }
}
