using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Horizonte.IntegrationTests;

// Reads the API answers the same way the API writes them: camelCase and enums as text.
public static class HttpJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Options, TestContext.Current.CancellationToken))!;

    public static async Task<T> GetAsync<T>(this HttpClient client, string url) =>
        (await client.GetFromJsonAsync<T>(url, Options, TestContext.Current.CancellationToken))!;
}
