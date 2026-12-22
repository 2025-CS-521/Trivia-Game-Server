using System.Text.Json;

namespace MultiArena.Tests;

internal static class T
{
    public static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
    public static JsonElement Obj(object o) => JsonSerializer.SerializeToElement(o);
}
