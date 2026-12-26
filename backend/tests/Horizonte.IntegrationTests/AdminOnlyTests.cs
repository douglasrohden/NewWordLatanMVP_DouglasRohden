using System.Net;
using System.Net.Http.Json;
using Horizonte.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Horizonte.IntegrationTests;

// Requirement 5: the server decides who can do what, no matter what the web shows.
public sealed class AdminOnlyTests(ApiFactory api)
{
    private readonly CancellationToken _cancel = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("POST", "/api/categories")]
    [InlineData("PUT", "/api/categories/1")]
    [InlineData("DELETE", "/api/categories/1")]
    [InlineData("GET", "/api/users")]
    [InlineData("POST", "/api/users/1/deactivate")]
    [InlineData("POST", "/api/users/1/activate")]
    public async Task Regular_user_gets_403(string method, string url)
    {
        var (client, _) = await api.LoginAsNewUserAsync();
        var request = new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = JsonContent.Create(new { name = "Prohibida", type = "Pago" })
        };

        var response = await client.SendAsync(request, _cancel);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_can_create_rename_and_delete_a_category()
    {
        var (admin, _) = await api.LoginAsNewUserAsync(UserRole.Admin);
        var name = $"Categoría {Guid.NewGuid()}";

        var created = await admin.PostAsJsonAsync("/api/categories", new { name, type = "Pago" }, _cancel);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = await api.QueryAsync(db => db.Categories.Where(c => c.Name == name).Select(c => c.Id).SingleAsync());

        var renamed = await admin.PutAsJsonAsync($"/api/categories/{id}", new { name = name + " 2" }, _cancel);
        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.True(await api.QueryAsync(db => db.Categories.AnyAsync(c => c.Name == name + " 2")));

        var deleted = await admin.DeleteAsync($"/api/categories/{id}", _cancel);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(await api.QueryAsync(db => db.Categories.AnyAsync(c => c.Id == id)));
    }

    [Fact]
    public async Task Repeated_category_gets_409()
    {
        var (admin, _) = await api.LoginAsNewUserAsync(UserRole.Admin);

        var response = await admin.PostAsJsonAsync("/api/categories", new { name = "Vivienda", type = "Pago" }, _cancel);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Admin_sees_the_users_and_an_unknown_one_gets_404()
    {
        var (admin, adminUser) = await api.LoginAsNewUserAsync(UserRole.Admin);

        var users = await admin.GetAsync<List<Horizonte.Api.Controllers.UserResponse>>("/api/users");
        var unknown = await admin.PostAsync("/api/users/999999/deactivate", null, _cancel);

        Assert.Contains(users, u => u.Id == adminUser.Id && u is { Role: UserRole.Admin, IsActive: true });
        await ProblemAssert.HasProblemAsync(unknown, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_cannot_deactivate_their_own_account()
    {
        var (admin, user) = await api.LoginAsNewUserAsync(UserRole.Admin);

        var response = await admin.PostAsync($"/api/users/{user.Id}/deactivate", null, _cancel);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict);
    }
}
