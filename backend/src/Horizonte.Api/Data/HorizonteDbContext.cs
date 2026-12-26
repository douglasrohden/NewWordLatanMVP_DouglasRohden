using Horizonte.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Data;

public class HorizonteDbContext(DbContextOptions<HorizonteDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Income> Incomes => Set<Income>();
    public DbSet<PaymentCommitment> PaymentCommitments => Set<PaymentCommitment>();
    public DbSet<Installment> Installments => Set<Installment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<decimal>().HavePrecision(18, 2);
        configuration.Properties<string>().HaveMaxLength(200);

        // Enums are stored as text, so the tables can be read without the code at hand.
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(user =>
        {
            user.HasIndex(u => u.Email).IsUnique();

            // Paying two installments at the same time must not lose one of the two deductions.
            user.Property(u => u.CurrentBalance).IsConcurrencyToken();
        });

        model.Entity<Category>().HasIndex(c => new { c.Type, c.Name }).IsUnique();

        model.Entity<Income>(income =>
        {
            income.HasOne<User>().WithMany().HasForeignKey(i => i.UserId);
            income.HasOne(i => i.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PaymentCommitment>(commitment =>
        {
            commitment.HasOne<User>().WithMany().HasForeignKey(c => c.UserId);
            commitment.HasOne(c => c.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            commitment.Property(c => c.Version).IsConcurrencyToken();
        });

        model.Entity<Installment>(installment =>
        {
            installment.HasIndex(i => new { i.PaymentCommitmentId, i.Number }).IsUnique();

            // Two requests can read the same installment as pending: only one of them may pay it.
            installment.Property(i => i.Status).IsConcurrencyToken();

            // Last line of defense: the database itself refuses an installment without a positive amount.
            installment.ToTable(t => t.HasCheckConstraint("CK_Installments_Amount_Positive", "\"Amount\" > 0"));
        });
    }
}
