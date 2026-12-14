using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using Soenneker.OpenApi.Converters.Meta.Abstract;
using Soenneker.OpenApi.Converters.Meta.Models;

namespace Soenneker.Threads.Runners.OpenApiClient.Profiles;

internal static class ThreadsSpecificationProfile
{
    internal static MetaOpenApiConversionResult Convert(IMetaOpenApiConverter converter,
        IReadOnlyDictionary<string, string> input, MetaOpenApiConverterOptions options, string sourceRevision,
        CancellationToken token = default)
    {
        var responses = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        int expected = 0;
        foreach ((string key, string json) in input)
        {
            token.ThrowIfCancellationRequested();
            string name = Path.GetFileNameWithoutExtension(key);
            using JsonDocument document = JsonDocument.Parse(json);
            foreach (JsonElement api in document.RootElement.GetProperty("apis").EnumerateArray())
            {
                if (api.ValueKind != JsonValueKind.Object) continue;
                expected++;
                string? endpoint = api.TryGetProperty("endpoint", out JsonElement value) ? value.GetString() : null;
                string operation = $"{name} {api.GetProperty("method").GetString()} {endpoint}".TrimEnd();
                responses[operation] = new JsonObject { ["$ref"] = "#/components/schemas/" + api.GetProperty("return").GetString() };
            }
        }
        foreach (var entry in options.ResponseSchemaOverrides) responses[entry.Key] = entry.Value;
        MetaOpenApiConversionResult result = converter.Convert(input, new MetaOpenApiConverterOptions
        {
            GraphApiVersion = options.GraphApiVersion, Title = options.Title, ServerUrl = options.ServerUrl,
            NormalizeForKiota = true, PruneUnusedSchemas = true,
            ThrowOnUnknownTypes = true, ResponseSchemaOverrides = responses
        });
        int actual = 0;
        foreach ((_, JsonNode? path) in result.Document["paths"]!.AsObject())
            foreach ((_, JsonNode? operation) in path!.AsObject())
                actual += operation?["x-meta-operations"]?.AsArray().Count ?? 0;
        if (actual != expected) throw new InvalidOperationException($"Threads coverage mismatch: expected {expected} operations, emitted {actual}.");
        result.Document["x-meta-source"] = new JsonObject
        {
            ["repository"] = "https://github.com/fbsamples/threads_api",
            ["sampleRevision"] = "854fc140a37e20f6a7086cf3ee0065f99d41f646",
            ["documentation"] = "https://www.postman.com/meta/threads/documentation/dht3nzz/threads-api",
            ["revision"] = sourceRevision, ["profile"] = "Threads", ["includedOperationCount"] = expected
        };
        return result;
    }
}
