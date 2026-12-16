using System.Net;
using System.Text.Json;

namespace ExtendFile.Noctua.Tests.Support;

public static class ApiAssertions
{
    public static async Task<JsonDocument> ReadJsonAsync(this HttpResponseMessage response)
        => JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    public static async Task<string> ReadTokenAsync(this HttpResponseMessage response)
    {
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("token").GetString()!;
    }

    /// <summary>Confere status, tipo <c>application/problem+json</c> e o campo <c>code</c>.</summary>
    public static async Task AssertProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = await response.ReadJsonAsync();
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
    }
}
