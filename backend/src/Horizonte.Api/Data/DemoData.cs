using Horizonte.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.Api.Data;

// Test users and sample data. The passwords are public (see README), so this is only for local use.
// Every date is relative to "today", so the 90-day forecast always has something to show.
public static class DemoData
{
    public static async Task SeedAsync(HorizonteDbContext db, DateOnly today)
    {
        if (await db.Users.AnyAsync()) return;

        // All or nothing: a half-written seed would never be completed, because the next start finds users and stops.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var admin = NewUser("admin@horizonte.local", "Admin123!", UserRole.Admin, balance: 2500);
        var user = NewUser("usuario@horizonte.local", "Usuario123!", UserRole.Usuario, balance: 640);

        var salary = new Category { Name = "Salario", Type = CategoryType.Ingreso };
        var freelance = new Category { Name = "Trabajo independiente", Type = CategoryType.Ingreso };
        var housing = new Category { Name = "Vivienda", Type = CategoryType.Pago };
        var services = new Category { Name = "Servicios", Type = CategoryType.Pago };
        var education = new Category { Name = "Educación", Type = CategoryType.Pago };
        var subscriptions = new Category { Name = "Suscripciones", Type = CategoryType.Pago };
        var purchases = new Category { Name = "Compras en cuotas", Type = CategoryType.Pago };

        db.AddRange(admin, user, salary, freelance, housing, services, education, subscriptions, purchases);
        await db.SaveChangesAsync(); // users and categories now have their Ids

        // The regular user: the rent and an installment are due before the salary arrives,
        // so the balance is below zero from day 7 to day 9. That is the risk week the panel shows.
        db.Incomes.AddRange(
            new Income { UserId = user.Id, Description = "Sueldo", Category = salary, Amount = 1800, Date = today.AddDays(10), Recurrence = Recurrence.Mensual },
            new Income { UserId = user.Id, Description = "Clases particulares", Category = freelance, Amount = 120, Date = today.AddDays(3), Recurrence = Recurrence.Semanal },
            new Income { UserId = user.Id, Description = "Proyecto de diseño", Category = freelance, Amount = 600, Date = today.AddDays(38), Recurrence = Recurrence.Unica });

        db.PaymentCommitments.AddRange(
            NewPayment(user, housing, "Alquiler", total: 8400, installments: 12, today.AddDays(5), Priority.Esencial),
            NewPayment(user, services, "Luz e internet", total: 570, installments: 6, today.AddDays(12), Priority.Esencial),
            NewPayment(user, education, "Curso de inglés", total: 600, installments: 4, today.AddDays(20), Priority.NoEsencial),
            NewPayment(user, subscriptions, "Streaming", total: 179.88m, installments: 12, today.AddDays(2), Priority.NoEsencial),
            NewPayment(user, purchases, "Notebook en cuotas", total: 1260, installments: 6, today.AddDays(7), Priority.NoEsencial),
            NewPayment(user, education, "Matrícula del curso", total: 180, installments: 1, today.AddDays(-20), Priority.Esencial, paidInstallments: 1),
            NewPayment(user, services, "Seguro del celular", total: 45, installments: 1, today.AddDays(-2), Priority.NoEsencial)); // overdue

        // The administrator has other data, which makes it easy to see that each user only sees their own.
        db.Incomes.Add(
            new Income { UserId = admin.Id, Description = "Sueldo", Category = salary, Amount = 3200, Date = today.AddDays(15), Recurrence = Recurrence.Mensual });

        db.PaymentCommitments.AddRange(
            NewPayment(admin, housing, "Hipoteca", total: 11400, installments: 12, today.AddDays(8), Priority.Esencial),
            NewPayment(admin, subscriptions, "Gimnasio", total: 210, installments: 6, today.AddDays(4), Priority.NoEsencial));

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static User NewUser(string email, string password, UserRole role, decimal balance)
    {
        var user = new User { Email = email, Role = role, CurrentBalance = balance };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        return user;
    }

    private static PaymentCommitment NewPayment(User owner, Category category, string description, decimal total,
        int installments, DateOnly firstDueDate, Priority priority, int paidInstallments = 0)
    {
        var commitment = new PaymentCommitment
        {
            UserId = owner.Id, Category = category, Description = description, TotalAmount = total,
            FirstDueDate = firstDueDate, InstallmentCount = installments, Priority = priority,
            Installments = InstallmentPlan.Build(total, firstDueDate, installments)
        };

        foreach (var installment in commitment.Installments.Take(paidInstallments)) installment.Status = InstallmentStatus.Pagada;
        return commitment;
    }
}
