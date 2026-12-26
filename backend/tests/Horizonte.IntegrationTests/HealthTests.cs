using System.Net;

namespace Horizonte.IntegrationTests;

public sealed class HealthTests(ApiFactory api)
{
    [Fact]
    public async Task Returns_200_when_the_database_is_up()
    {
        var response = await api.CreateClient().GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"status":"Healthy"}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Returns_503_when_the_database_goes_down()
    {
        // Its own API and container, because the other tests still need the shared one.
        await using var ownApi = new ApiFactory();
        await ownApi.InitializeAsync();
        var client = ownApi.CreateClient();
        await ownApi.StopDatabaseAsync();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.ServiceUnavailable);
    }
}
