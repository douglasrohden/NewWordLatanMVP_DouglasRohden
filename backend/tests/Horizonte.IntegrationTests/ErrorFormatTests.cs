using System.Net;
using System.Net.Http.Json;
using System.Text;
using Horizonte.Api.Domain;

namespace Horizonte.IntegrationTests;

// Requirement 4: one error format for the whole API, also for the cases the framework answers by itself.
public sealed class ErrorFormatTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("""{"description":"x","amount":"mucho","date":"2027-01-05","recurrence":"Mensual"}""", "amount")]
    [InlineData("""{"description":"x","amount":10,"date":"2027-13-45","recurrence":"Mensual"}""", "date")]
    [InlineData("""{"description":"x","amount":10,"date":"2027-01-05","recurrence":"Diario"}""", "recurrence")]
    [InlineData("""{"description":"x","amount":10,"date":"2027-01-05","recurrence":3}""", "recurrence")]
    [InlineData("""{"description":"x","amount":10.999,"date":"2027-01-05","recurrence":"Mensual"}""", "amount")]
    [InlineData("""{"description":"x","amount":10,"date":"9999-12-31","recurrence":"Mensual"}""", "date")]
    [InlineData("""{"description":"x","amount":1e30,"date":"2027-01-05","recurrence":"Mensual"}""", "amount")]
    [InlineData("""{ this is not json""", "")]
    [InlineData("", "")]
    public async Task A_value_that_cannot_be_read_gets_an_error_on_its_field(string body, string field)
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.PostAsync("/api/incomes", new StringContent(body, Encoding.UTF8, "application/json"), _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, field);
    }

    [Fact]
    public async Task Error_messages_are_in_spanish()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var badBody = await client.PostAsJsonAsync("/api/incomes", new { description = "x", amount = "mucho", date = "2027-01-05", recurrence = "Mensual" }, _cancel);
        var badQuery = await client.GetAsync("/api/payment-commitments?page=abc", _cancel);

        Assert.Equal(["El valor no tiene el formato esperado."], (await ProblemAssert.HasProblemAsync(badBody, HttpStatusCode.BadRequest)).Errors["amount"]);
        Assert.Equal(["El valor 'abc' no es válido."], (await ProblemAssert.HasProblemAsync(badQuery, HttpStatusCode.BadRequest)).Errors["page"]);
    }

    // A number between quotes is a wrong type like any other: it is not converted in silence.
    [Fact]
    public async Task A_number_written_as_text_gets_400_on_its_field()
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var categoryId = await api.PaymentCategoryIdAsync();
        object Payment(object totalAmount, object installmentCount) =>
            new { description = "x", categoryId, totalAmount, firstDueDate = "2027-01-10", installmentCount, priority = "Esencial" };

        var simulation = await client.PostAsJsonAsync("/api/forecast/simulate", new { incomeReductionPercent = "50" }, _cancel);
        var amount = await client.PostAsJsonAsync("/api/payment-commitments", Payment("10", 1), _cancel);
        var count = await client.PostAsJsonAsync("/api/payment-commitments", Payment(10, "1"), _cancel);

        await ProblemAssert.HasFieldErrorsAsync(simulation, "incomeReductionPercent");
        await ProblemAssert.HasFieldErrorsAsync(amount, "totalAmount");
        await ProblemAssert.HasFieldErrorsAsync(count, "installmentCount");
    }

    [Theory]
    [InlineData("1000000000000000")]
    [InlineData("10.555")]
    public async Task Balance_out_of_range_or_with_too_many_decimals_gets_400(string balance)
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.PutAsync("/api/me/balance", new StringContent($$"""{"currentBalance":{{balance}}}""", Encoding.UTF8, "application/json"), _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, "currentBalance");
    }

    [Theory]
    [InlineData("/api/forecast?today=9999-12-31", "today")]
    [InlineData("/api/forecast?today=mañana", "today")]
    public async Task Invalid_date_in_the_forecast_gets_400(string url, string field)
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.GetAsync(url, _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, field);
    }

    [Theory]
    [InlineData("/api/incomes", """{"description":"a\u0000b","amount":10,"date":"2027-01-05","recurrence":"Mensual"}""", "description")]
    [InlineData("/api/auth/login", """{"email":"a\u0000@b.com","password":"x"}""", "email")]
    public async Task A_nul_character_in_a_text_gets_400_instead_of_500(string url, string body, string field)
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var response = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"), _cancel);

        await ProblemAssert.HasFieldErrorsAsync(response, field);
    }

    [Fact]
    public async Task A_nul_character_in_the_search_gets_400()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        await ProblemAssert.HasFieldErrorsAsync(await client.GetAsync("/api/payment-commitments?search=a%00b", _cancel), "search");
    }

    [Fact]
    public async Task Wrong_method_and_unsupported_body_use_the_same_problem_format()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        var wrongMethod = await client.DeleteAsync("/api/forecast", _cancel);
        var unsupported = await client.PostAsync("/api/incomes", new StringContent("texto"), _cancel);

        await ProblemAssert.HasProblemAsync(wrongMethod, HttpStatusCode.MethodNotAllowed);
        await ProblemAssert.HasProblemAsync(unsupported, HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Unknown_route_gets_404_in_the_same_format()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        await ProblemAssert.HasProblemAsync(await client.GetAsync("/api/no-existe", _cancel), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_a_category_in_use_gets_409()
    {
        var (admin, user) = await api.LoginAsNewUserAsync(UserRole.Admin);
        var created = await admin.PostAsJsonAsync("/api/categories", new { name = $"En uso {Guid.NewGuid()}", type = "Pago" }, _cancel);
        var category = await created.ReadAsync<Category>();
        await admin.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100, categoryId: category.Id), _cancel);

        var response = await admin.DeleteAsync($"/api/categories/{category.Id}", _cancel);

        var problem = await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Contains("dependen de este registro", problem.Detail);
    }
}
