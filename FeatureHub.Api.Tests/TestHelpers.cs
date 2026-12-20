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
}
