using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Horizonte.Api.Controllers;
using Horizonte.Api.Domain;

namespace Horizonte.IntegrationTests;

public sealed class AuthTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("admin@horizonte.local", "Admin123!", UserRole.Admin)]
    [InlineData("usuario@horizonte.local", "Usuario123!", UserRole.Usuario)]
    public async Task Test_users_can_log_in(string email, string password, UserRole role)
    {
        var client = api.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, _cancel);
        var token = (await login.ReadAsync<LoginResponse>()).Token;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var me = await client.GetStringAsync("/api/me", _cancel);

        Assert.Contains($"\"role\":\"{role}\"", me);
    }

    [Theory]
    [InlineData("usuario@horizonte.local", "wrong")]
    [InlineData("nobody@horizonte.local", "Usuario123!")]
    public async Task Wrong_credentials_get_401(string email, string password)
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password }, _cancel);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Without_a_token_the_answer_is_401()
    {
        var response = await api.CreateClient().GetAsync("/api/me", _cancel);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Deactivated_user_loses_access_even_with_a_valid_token()
    {
        var (admin, _) = await api.LoginAsNewUserAsync(UserRole.Admin);
        var (client, user) = await api.LoginAsNewUserAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me", _cancel)).StatusCode);

        var deactivate = await admin.PostAsync($"/api/users/{user.Id}/deactivate", null, _cancel);

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        await ProblemAssert.HasProblemAsync(await client.GetAsync("/api/me", _cancel), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Reactivated_user_gets_access_back()
    {
        var (admin, _) = await api.LoginAsNewUserAsync(UserRole.Admin);
        var (client, user) = await api.LoginAsNewUserAsync();
        await admin.PostAsync($"/api/users/{user.Id}/deactivate", null, _cancel);

        var activate = await admin.PostAsync($"/api/users/{user.Id}/activate", null, _cancel);

        Assert.Equal(HttpStatusCode.NoContent, activate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/me", _cancel)).StatusCode);
    }

    [Fact]
    public async Task Deactivated_user_cannot_log_in()
    {
        var (admin, _) = await api.LoginAsNewUserAsync(UserRole.Admin);
        var (_, user) = await api.LoginAsNewUserAsync(password: "Secreta123!");
        var credentials = new { email = user.Email, password = "Secreta123!" };
        Assert.Equal(HttpStatusCode.OK, (await api.CreateClient().PostAsJsonAsync("/api/auth/login", credentials, _cancel)).StatusCode);

        await admin.PostAsync($"/api/users/{user.Id}/deactivate", null, _cancel);

        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", credentials, _cancel);
        await ProblemAssert.HasProblemAsync(login, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_stale_balance_form_cannot_undo_a_payment_in_another_tab()
    {
        var (client, _) = await api.LoginAsNewUserAsync(balance: 500);
        var created = await client.PostAsJsonAsync("/api/payment-commitments", await api.NewPaymentAsync(100), _cancel);
        var payment = await created.ReadAsync<PaymentCommitmentResponse>();
        var paid = await client.PostAsync($"/api/payment-commitments/{payment.Id}/installments/1/pay", null, _cancel);
        Assert.Equal(HttpStatusCode.NoContent, paid.StatusCode);

        var stale = await client.PutAsJsonAsync("/api/me/balance", new { previousBalance = 500, currentBalance = 550 }, _cancel);

        await ProblemAssert.HasProblemAsync(stale, HttpStatusCode.Conflict);
        Assert.Equal(400, (await client.GetAsync<MeResponse>("/api/me")).CurrentBalance);
        var retry = await client.PutAsJsonAsync("/api/me/balance", new { previousBalance = 400, currentBalance = 450 }, _cancel);
        Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
        Assert.Equal(450, (await client.GetAsync<MeResponse>("/api/me")).CurrentBalance);
    }

    [Fact]
    public async Task Balance_can_be_updated()
    {
        var (client, _) = await api.LoginAsNewUserAsync();

        await client.PutAsJsonAsync("/api/me/balance", new { currentBalance = 1500.50 }, _cancel);

        Assert.Contains("\"currentBalance\":1500.50", await client.GetStringAsync("/api/me", _cancel));
    }
}
