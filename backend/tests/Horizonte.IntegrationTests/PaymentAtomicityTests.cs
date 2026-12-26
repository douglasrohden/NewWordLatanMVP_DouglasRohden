using System.Net;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Horizonte.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Horizonte.IntegrationTests;

// A write that fails halfway must leave nothing saved.
public sealed class PaymentAtomicityTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    // Requirement 1 through the endpoint: the whole request is atomic, not only the service on its own.
    // The API validation rejects every bad input, so the failure is forced inside the database:
    // a trigger that refuses the third installment of one particular payment.
    [Fact]
    public async Task Failure_in_the_middle_of_the_create_request_leaves_nothing_saved()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        await api.QueryAsync(db => db.Database.ExecuteSqlRawAsync("""
            CREATE OR REPLACE FUNCTION refuse_third_installment() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW."Number" = 3 AND EXISTS (SELECT 1 FROM "PaymentCommitments"
                        WHERE "Id" = NEW."PaymentCommitmentId" AND "Description" = 'Falla en la cuota 3') THEN
                    RAISE EXCEPTION 'forced failure';
                END IF;
                RETURN NEW;
            END $$;
            CREATE OR REPLACE TRIGGER refuse_third_installment BEFORE INSERT ON "Installments"
                FOR EACH ROW EXECUTE FUNCTION refuse_third_installment();
            """, _cancel));

        var payment = await api.NewPaymentAsync(100, installments: 6, description: "Falla en la cuota 3");
        var response = await client.PostAsJsonAsync("/api/payment-commitments", payment, _cancel);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        // No payment row means no installment rows either: each one needs its payment (foreign key).
        Assert.False(await api.QueryAsync(db => db.PaymentCommitments.AnyAsync(c => c.UserId == user.Id)));
    }

    // Two different installments paid at the same time: both requests read the same balance.
    // Without the token on CurrentBalance, the second one would erase the discount of the first.
    [Fact]
    public async Task A_payment_that_read_the_balance_before_another_one_changed_it_saves_nothing()
    {
        var (client, user) = await api.LoginAsNewUserAsync(balance: 500);
        var id = (await (await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(200, installments: 2), _cancel)).ReadAsync<PaymentCommitmentResponse>()).Id;

        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HorizonteDbContext>();
        await db.Users.SingleAsync(u => u.Id == user.Id, _cancel); // the slow request reads the balance (500)...
        var fast = await client.PostAsync($"/api/payment-commitments/{id}/installments/1/pay", null, _cancel); // ...the fast one pays installment 1...

        // ...and the slow one pays installment 2 starting from the 500 it had read.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new PaymentCommitmentService(db).PayInstallmentAsync(user.Id, id, 2));

        Assert.Equal(HttpStatusCode.NoContent, fast.StatusCode);
        Assert.Equal(400m, await api.QueryAsync(d => d.Users.Where(u => u.Id == user.Id).Select(u => u.CurrentBalance).SingleAsync()));
        var second = await api.QueryAsync(d => d.Installments.SingleAsync(i => i.PaymentCommitmentId == id && i.Number == 2));
        Assert.Equal(InstallmentStatus.Pendiente, second.Status);
    }
}
