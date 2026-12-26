using System.Net;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.IntegrationTests;

public sealed class IncomeTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;
    private static readonly object ValidIncome = new { description = "Salario", amount = 2500.75, date = "2027-01-05", recurrence = "Mensual" };

    [Fact]
    public async Task Create_update_list_and_delete()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var created = await client.PostAsJsonAsync("/api/incomes", ValidIncome, _cancel);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var income = await created.ReadAsync<IncomeResponse>();

        var updated = await client.PutAsJsonAsync($"/api/incomes/{income.Id}",
            new { description = "Salario nuevo", amount = 3000, date = "2027-01-10", recurrence = "Quincenal" }, _cancel);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var listed = Assert.Single(await client.GetAsync<List<IncomeResponse>>("/api/incomes"));
        Assert.Equal(new IncomeResponse(income.Id, "Salario nuevo", null, null, 3000m, new DateOnly(2027, 1, 10), Recurrence.Quincenal), listed);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/incomes/{income.Id}", _cancel)).StatusCode);
        Assert.Empty(await client.GetAsync<List<IncomeResponse>>("/api/incomes"));
    }

    [Fact]
    public async Task Category_is_optional_but_must_be_an_income_category()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var salary = await api.QueryAsync(db => db.Categories.FirstAsync(c => c.Type == CategoryType.Ingreso));
        object WithCategory(int id) => new { description = "Salario", categoryId = id, amount = 100, date = "2027-01-05", recurrence = "Unica" };

        var withIncomeCategory = await client.PostAsJsonAsync("/api/incomes", WithCategory(salary.Id), _cancel);
        var withPaymentCategory = await client.PostAsJsonAsync("/api/incomes", WithCategory(await api.PaymentCategoryIdAsync()), _cancel);

        var income = await withIncomeCategory.ReadAsync<IncomeResponse>();
        Assert.Equal((salary.Id, salary.Name), (income.CategoryId, income.CategoryName));
        await ProblemAssert.HasFieldErrorsAsync(withPaymentCategory, "categoryId");
    }

    // Requirement 4: a 400 lists the errors by field.
    [Fact]
    public async Task Empty_form_gets_one_error_per_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.PostAsJsonAsync("/api/incomes", new { }, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, "description", "amount", "date", "recurrence");
    }

    [Fact]
    public async Task Invalid_values_get_an_error_on_their_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var invalid = new { description = new string('x', 121), amount = 0, date = "2027-01-05", recurrence = "Mensual" };

        var response = await client.PostAsJsonAsync("/api/incomes", invalid, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, "description", "amount");
    }

    // Requirement 5: a user only sees and changes their own data.
    [Fact]
    public async Task Another_user_cannot_see_change_or_delete_it()
    {
        var (owner, _) = await api.LoginAsNewUserAsync();
        var (other, _) = await api.LoginAsNewUserAsync();
        var created = await owner.PostAsJsonAsync("/api/incomes", ValidIncome, _cancel);
        var income = await created.ReadAsync<IncomeResponse>();

        Assert.Empty(await other.GetAsync<List<IncomeResponse>>("/api/incomes"));
        await ProblemAssert.HasProblemAsync(await other.PutAsJsonAsync($"/api/incomes/{income.Id}", ValidIncome, _cancel), HttpStatusCode.NotFound);
        await ProblemAssert.HasProblemAsync(await other.DeleteAsync($"/api/incomes/{income.Id}", _cancel), HttpStatusCode.NotFound);
        Assert.Single(await owner.GetAsync<List<IncomeResponse>>("/api/incomes"));
    }
}
