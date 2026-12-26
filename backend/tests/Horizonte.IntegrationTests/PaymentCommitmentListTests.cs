using System.Data.Common;
using System.Net;
using Horizonte.Api.Controllers;
using Horizonte.Api.Data;
using Horizonte.Api.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Horizonte.IntegrationTests;

// Requirement 3: paging, filters and sorting on the server, without N+1 queries.
public sealed class PaymentCommitmentListTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runs_the_same_number_of_sql_statements_with_1_and_with_50_records()
    {
        // A copy of the API whose database access is counted. Only this test uses it.
        var counter = new SqlCounter();
        await using var countedApi = api.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<HorizonteDbContext>(options => options.AddInterceptors(counter))));
        var (login, user) = await api.LoginAsNewUserAsync();
        var client = countedApi.CreateClient();
        client.DefaultRequestHeaders.Authorization = login.DefaultRequestHeaders.Authorization;

        async Task<int> CountSqlOfOneListAsync(int expectedItems)
        {
            counter.Count = 0;
            var page = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?pageSize=50");
            Assert.Equal(expectedItems, page.Items.Count);
            Assert.All(page.Items, item => Assert.Equal(1, item.PaidInstallments)); // data from the three tables is there
            return counter.Count;
        }

        await AddPaymentsAsync(user.Id, 1);
        var withOneRecord = await CountSqlOfOneListAsync(1);
        await AddPaymentsAsync(user.Id, 49);
        var withFiftyRecords = await CountSqlOfOneListAsync(50);

        // 3 = the "is this user still active?" check of every request + COUNT + the page.
        Assert.Equal(3, withOneRecord);
        Assert.Equal(withOneRecord, withFiftyRecords);
    }

    [Fact]
    public async Task Returns_the_requested_page_and_the_total()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        await AddPaymentsAsync(user.Id, 25);

        var page = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?page=3&pageSize=10&sortBy=description");

        Assert.Equal((25, 3, 10), (page.Total, page.Page, page.PageSize));
        Assert.Equal(["Pago 21", "Pago 22", "Pago 23", "Pago 24", "Pago 25"], page.Items.Select(i => i.Description));
    }

    [Fact]
    public async Task Filters_by_text_category_and_priority()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        var categories = await api.QueryAsync(db => db.Categories.Where(c => c.Type == CategoryType.Pago).OrderBy(c => c.Id).Take(2).ToListAsync());
        await api.QueryAsync(db =>
        {
            db.PaymentCommitments.AddRange(
                NewPayment(user.Id, categories[0].Id, "Alquiler", 900, Priority.Esencial),
                NewPayment(user.Id, categories[1].Id, "Internet 100%", 40, Priority.Esencial),
                NewPayment(user.Id, categories[1].Id, "Streaming", 15, Priority.NoEsencial));
            return db.SaveChangesAsync();
        });

        async Task<IEnumerable<string>> ListAsync(string query) =>
            (await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?" + query)).Items.Select(i => i.Description);

        Assert.Equal(["Alquiler"], await ListAsync("search=ALQUI"));
        Assert.Equal(["Internet 100%"], await ListAsync("search=100%25")); // "%" is searched as text, not as a wildcard
        Assert.Equal(["Internet 100%", "Streaming"], await ListAsync($"categoryId={categories[1].Id}&sortBy=description"));
        Assert.Equal(["Streaming"], await ListAsync("priority=NoEsencial"));
        Assert.Equal(["Internet 100%"], await ListAsync($"categoryId={categories[1].Id}&priority=Esencial"));
    }

    [Fact]
    public async Task Sorts_on_the_server_in_both_directions()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        var categoryId = await api.PaymentCategoryIdAsync();
        await api.QueryAsync(db =>
        {
            db.PaymentCommitments.AddRange(
                NewPayment(user.Id, categoryId, "B", 300, Priority.Esencial),
                NewPayment(user.Id, categoryId, "A", 100, Priority.Esencial),
                NewPayment(user.Id, categoryId, "C", 200, Priority.Esencial));
            return db.SaveChangesAsync();
        });

        var byAmountDesc = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?sortBy=totalAmount&sortDir=desc");
        var byDescription = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?sortBy=description&sortDir=asc");

        Assert.Equal(["B", "C", "A"], byAmountDesc.Items.Select(i => i.Description));
        Assert.Equal(["A", "B", "C"], byDescription.Items.Select(i => i.Description));
    }

    [Fact]
    public async Task Sorts_text_the_way_a_person_expects()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        var categoryId = await api.PaymentCategoryIdAsync();
        await api.QueryAsync(db =>
        {
            db.PaymentCommitments.AddRange(new[] { "Zapatos", "agua", "Útiles", "Alquiler" }
                .Select(name => NewPayment(user.Id, categoryId, name, 100, Priority.Esencial)));
            return db.SaveChangesAsync();
        });

        var page = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments?sortBy=description");

        Assert.Equal(["agua", "Alquiler", "Útiles", "Zapatos"], page.Items.Select(i => i.Description));
    }

    [Fact]
    public async Task Blank_parameters_use_the_defaults()
    {
        var (client, user) = await api.LoginAsNewUserAsync();
        await AddPaymentsAsync(user.Id, 12);

        var page = await client.GetAsync<PagedResponse<PaymentCommitmentListItem>>(
            "/api/payment-commitments?page=&pageSize=&search=&categoryId=&priority=&sortBy=&sortDir=");

        Assert.Equal((12, 1, 10, 10), (page.Total, page.Page, page.PageSize, page.Items.Count));
    }

    [Fact]
    public async Task Invalid_query_gets_errors_by_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.GetAsync("/api/payment-commitments?page=0&pageSize=500&sortBy=nothing", _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, "page", "pageSize", "sortBy");
    }

    // Requirement 5: a user only sees their own data.
    [Fact]
    public async Task Does_not_show_payments_of_other_users()
    {
        var (_, owner) = await api.LoginAsNewUserAsync();
        var (other, _) = await api.LoginAsNewUserAsync();
        await AddPaymentsAsync(owner.Id, 3);

        var page = await other.GetAsync<PagedResponse<PaymentCommitmentListItem>>("/api/payment-commitments");

        Assert.Equal(0, page.Total);
        Assert.Empty(page.Items);
    }

    private async Task AddPaymentsAsync(int userId, int count)
    {
        var categoryId = await api.PaymentCategoryIdAsync();
        var existing = await api.QueryAsync(db => db.PaymentCommitments.CountAsync(c => c.UserId == userId));
        await api.QueryAsync(db =>
        {
            db.PaymentCommitments.AddRange(Enumerable.Range(existing + 1, count)
                .Select(n => NewPayment(userId, categoryId, $"Pago {n:00}", 100 + n, Priority.Esencial)));
            return db.SaveChangesAsync();
        });
    }

    // Two installments, the first one already paid.
    private static PaymentCommitment NewPayment(int userId, int categoryId, string description, decimal total, Priority priority)
    {
        var commitment = new PaymentCommitment
        {
            UserId = userId, CategoryId = categoryId, Description = description, TotalAmount = total,
            FirstDueDate = new DateOnly(2027, 1, 10), InstallmentCount = 2, Priority = priority
        };
        commitment.Installments = InstallmentPlan.Build(total, commitment.FirstDueDate, 2);
        commitment.Installments[0].Status = InstallmentStatus.Pagada;
        return commitment;
    }

    // Counts every SQL statement that EF Core sends to the database.
    private sealed class SqlCounter : DbCommandInterceptor
    {
        public int Count;

        // Both kinds are counted: a lazy N+1 would run through the synchronous ones.
        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Interlocked.Increment(ref Count);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
        {
            Interlocked.Increment(ref Count);
            return base.ScalarExecuting(command, eventData, result);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            Interlocked.Increment(ref Count);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
