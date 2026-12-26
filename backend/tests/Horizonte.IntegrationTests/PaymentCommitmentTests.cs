using System.Net;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Horizonte.IntegrationTests;

public sealed class PaymentCommitmentTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_saves_the_commitment_and_all_its_installments()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100, installments: 3, firstDueDate: "2027-01-31"), _cancel);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var commitment = await response.ReadAsync<PaymentCommitmentResponse>();
        Assert.Equal(1, commitment.Version);
        Assert.Equal(
            [
                new InstallmentResponse(1, 33.33m, new DateOnly(2027, 1, 31), InstallmentStatus.Pendiente),
                new InstallmentResponse(2, 33.33m, new DateOnly(2027, 2, 28), InstallmentStatus.Pendiente),
                new InstallmentResponse(3, 33.34m, new DateOnly(2027, 3, 31), InstallmentStatus.Pendiente)
            ],
            commitment.Installments);
    }

    // Requirement 1: one transaction over two tables, proven by breaking it halfway.
    [Fact]
    public async Task Failure_while_saving_the_installments_leaves_nothing_saved()
    {
        var (_, user) = await api.LoginAsNewUserAsync();
        var categoryId = await api.PaymentCategoryIdAsync();

        // 0.05 in 10 installments gives installments of 0.00, which the database rejects.
        // The API validation stops this case earlier, so we call the service directly:
        // the commitment row is written first and the failure comes after it, in the second table.
        var invalid = new PaymentCommitment
        {
            UserId = user.Id, CategoryId = categoryId, Description = "Rollback", TotalAmount = 0.05m,
            FirstDueDate = new DateOnly(2027, 1, 10), InstallmentCount = 10, Priority = Priority.Esencial
        };
        var error = await Assert.ThrowsAsync<DbUpdateException>(() =>
            api.QueryAsync(db => new PaymentCommitmentService(db).CreateAsync(invalid)));

        Assert.Equal("CK_Installments_Amount_Positive", ((PostgresException)error.InnerException!).ConstraintName);
        Assert.NotEqual(0, invalid.Id); // the first write did happen: the database gave the commitment an Id
        Assert.False(await api.QueryAsync(db => db.PaymentCommitments.AnyAsync(c => c.UserId == user.Id)));
        Assert.False(await api.QueryAsync(db => db.Installments.AnyAsync(i => i.PaymentCommitmentId == invalid.Id)));
    }

    [Fact]
    public async Task Invalid_data_gets_errors_by_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var incomeCategoryId = await api.QueryAsync(db => db.Categories.Where(c => c.Type == CategoryType.Ingreso).Select(c => c.Id).FirstAsync());

        var empty = await client.PostAsJsonAsync("/api/payment-commitments", new { }, _cancel);
        var tooSmall = await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(0.05m, installments: 10), _cancel);
        var wrongCategory = await client.PostAsJsonAsync("/api/payment-commitments",
            new { description = "x", categoryId = incomeCategoryId, totalAmount = 10, firstDueDate = "2027-01-10", installmentCount = 1, priority = "Esencial" }, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(empty, "description", "categoryId", "totalAmount", "firstDueDate", "installmentCount", "priority");
        await ProblemAssert.HasFieldErrorsAsync(tooSmall, "totalAmount");
        await ProblemAssert.HasFieldErrorsAsync(wrongCategory, "categoryId");
    }

    // Requirement 5: a user only sees and changes their own data.
    [Fact]
    public async Task Another_user_cannot_see_change_pay_or_delete_it()
    {
        var (owner, _) = await api.LoginAsNewUserAsync();
        var (other, _) = await api.LoginAsNewUserAsync();
        var id = (await (await owner.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        await ProblemAssert.HasProblemAsync(await other.GetAsync($"/api/payment-commitments/{id}", _cancel), HttpStatusCode.NotFound);
        var edit = new { description = "Ajeno", categoryId = await api.PaymentCategoryIdAsync(), priority = "NoEsencial", version = 1 };
        await ProblemAssert.HasProblemAsync(await other.PutAsJsonAsync($"/api/payment-commitments/{id}", edit, _cancel), HttpStatusCode.NotFound);
        await ProblemAssert.HasProblemAsync(await other.PostAsync($"/api/payment-commitments/{id}/installments/1/pay", null, _cancel), HttpStatusCode.NotFound);
        Assert.Equal("Pago de prueba", (await owner.GetAsync<PaymentCommitmentResponse>($"/api/payment-commitments/{id}")).Description);
        await ProblemAssert.HasProblemAsync(await other.DeleteAsync($"/api/payment-commitments/{id}?version=1", _cancel), HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/payment-commitments/{id}", _cancel)).StatusCode);
    }

    [Fact]
    public async Task Paying_an_installment_marks_it_and_lowers_the_balance_only_once()
    {
        var (client, user) = await api.LoginAsNewUserAsync(balance: 500);
        var id = (await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(300, installments: 3), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        var first = await client.PostAsync($"/api/payment-commitments/{id}/installments/2/pay", null, _cancel);
        var second = await client.PostAsync($"/api/payment-commitments/{id}/installments/2/pay", null, _cancel);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        await ProblemAssert.HasProblemAsync(second, HttpStatusCode.Conflict);
        var commitment = await client.GetAsync<PaymentCommitmentResponse>($"/api/payment-commitments/{id}");
        Assert.Equal([InstallmentStatus.Pendiente, InstallmentStatus.Pagada, InstallmentStatus.Pendiente], commitment.Installments.Select(i => i.Status));
        Assert.Equal(400m, await api.QueryAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.CurrentBalance).SingleAsync()));
    }

    // Requirement 2: two edits that start from the same version; only the first one wins.
    [Fact]
    public async Task Second_update_with_the_same_version_gets_409()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var created = await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel)).ReadAsync<PaymentCommitmentResponse>();
        object Edit(string description) => new { description, categoryId = created.CategoryId, priority = "NoEsencial", version = created.Version };

        var first = await client.PutAsJsonAsync($"/api/payment-commitments/{created.Id}", Edit("Primera edición"), _cancel);
        var second = await client.PutAsJsonAsync($"/api/payment-commitments/{created.Id}", Edit("Segunda edición"), _cancel);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(created.Version + 1, (await first.ReadAsync<PaymentCommitmentResponse>()).Version);
        var problem = await ProblemAssert.HasProblemAsync(second, HttpStatusCode.Conflict);
        Assert.Contains("Vuelve a cargarlos", problem.Detail);
        var saved = await client.GetAsync<PaymentCommitmentResponse>($"/api/payment-commitments/{created.Id}");
        Assert.Equal("Primera edición", saved.Description);
    }

    [Fact]
    public async Task Update_with_the_current_version_works_again_after_reloading()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var created = await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel)).ReadAsync<PaymentCommitmentResponse>();
        var url = $"/api/payment-commitments/{created.Id}";

        await client.PutAsJsonAsync(url, new { description = "Uno", categoryId = created.CategoryId, priority = "Esencial", version = 1 }, _cancel);
        var reloaded = await client.GetAsync<PaymentCommitmentResponse>(url);
        var again = await client.PutAsJsonAsync(url, new { description = "Dos", categoryId = created.CategoryId, priority = "Esencial", version = reloaded.Version }, _cancel);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(3, (await again.ReadAsync<PaymentCommitmentResponse>()).Version);
    }

    // Two requests can read the same installment as pending. Only one of them may take the money.
    [Fact]
    public async Task A_payment_that_read_the_installment_before_another_one_paid_it_saves_nothing()
    {
        var (client, user) = await api.LoginAsNewUserAsync(balance: 500);
        var id = (await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HorizonteDbContext>();
        await db.Installments.SingleAsync(i => i.PaymentCommitmentId == id, _cancel); // the slow request reads it...
        var fast = await client.PostAsync($"/api/payment-commitments/{id}/installments/1/pay", null, _cancel); // ...the fast one pays it...

        // ...and the slow one goes on with what it had read.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new PaymentCommitmentService(db).PayInstallmentAsync(user.Id, id, 1));

        Assert.Equal(HttpStatusCode.NoContent, fast.StatusCode);
        Assert.Equal(400m, await BalanceOfAsync(user.Id));
    }

    private Task<decimal> BalanceOfAsync(int userId) =>
        api.QueryAsync(db => db.Users.Where(u => u.Id == userId).Select(u => u.CurrentBalance).SingleAsync());

    [Fact]
    public async Task Delete_removes_the_commitment_and_its_installments()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var id = (await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100, installments: 2), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        var response = await client.DeleteAsync($"/api/payment-commitments/{id}?version=1", _cancel);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await api.QueryAsync(db => db.Installments.AnyAsync(i => i.PaymentCommitmentId == id)));
    }

    // Requirement 2 also covers deleting: a payment that changed since the user saw it is not removed.
    [Fact]
    public async Task Delete_with_an_old_version_gets_409_and_keeps_the_payment()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var created = await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100, installments: 2), _cancel)).ReadAsync<PaymentCommitmentResponse>();
        var url = $"/api/payment-commitments/{created.Id}";
        var edit = new { description = "Cambiado en otra pestaña", categoryId = created.CategoryId, priority = "Esencial", version = created.Version };
        await client.PutAsJsonAsync(url, edit, _cancel);

        var stale = await client.DeleteAsync($"{url}?version={created.Version}", _cancel);

        await ProblemAssert.HasProblemAsync(stale, HttpStatusCode.Conflict);
        var saved = await client.GetAsync<PaymentCommitmentResponse>(url);
        Assert.Equal(2, saved.Installments.Count);

        // With the version that was just read, it can be deleted.
        var current = await client.DeleteAsync($"{url}?version={saved.Version}", _cancel);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
    }

    // Paying changes the payment too: a tab that has not seen it cannot delete the payment.
    [Fact]
    public async Task Delete_with_the_version_from_before_a_payment_gets_409()
    {
        var (client, _) = await api.LoginAsNewUserAsync(balance: 500);
        var created = await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100, installments: 2), _cancel)).ReadAsync<PaymentCommitmentResponse>();
        var url = $"/api/payment-commitments/{created.Id}";
        await client.PostAsync($"{url}/installments/1/pay", null, _cancel);

        var stale = await client.DeleteAsync($"{url}?version={created.Version}", _cancel);

        await ProblemAssert.HasProblemAsync(stale, HttpStatusCode.Conflict);
        var saved = await client.GetAsync<PaymentCommitmentResponse>(url);
        Assert.Equal(created.Version + 1, saved.Version);
        Assert.Equal([InstallmentStatus.Pagada, InstallmentStatus.Pendiente], saved.Installments.Select(i => i.Status));
    }

    [Fact]
    public async Task Delete_without_a_version_gets_an_error_on_that_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var id = (await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        var response = await client.DeleteAsync($"/api/payment-commitments/{id}", _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, "version");
        Assert.True(await api.QueryAsync(db => db.PaymentCommitments.AnyAsync(c => c.Id == id)));
    }
}
