using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace FeatureHub.Api.Tests;

internal static class TestHelpers
{
    public const string Password = "P@ssw0rd!";

    public static StringContent Json(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    public static async Task<string> LoginAsync(HttpClient client, string username = "administrator")
    {
        var response = await client.PostAsync("/api/auth/login", Json(new { username, password = Password }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    public static void Authenticate(HttpClient client, string token) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    public static async Task<int> CreateProjectAsync(HttpClient client, string name)
    {
        var response = await client.PostAsync("/api/projects", Json(new { name }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return IdFromLocation(response);
    }

    public static int IdFromLocation(HttpResponseMessage response)
    {
        var location = response.Headers.Location?.ToString()
            ?? throw new InvalidOperationException("Response is missing a Location header.");
        return int.Parse(location.Split('/').Last());
    }
}
