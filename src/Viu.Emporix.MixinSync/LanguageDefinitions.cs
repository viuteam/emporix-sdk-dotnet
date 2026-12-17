using System.Text.Json;
using System.Text.Json.Nodes;

namespace Viu.Emporix.MixinSync;

/// <summary>
/// Replaces references to Emporix's shared language definitions with their
/// meaning.
/// </summary>
/// <remarks>
/// <para>
/// A hosted schema does not describe a localized TEXT itself. It references one
/// of four files on Emporix's CDN, and those allow boolean, number and string
/// for the value. NJsonSchema picks number from such a list, so every localized
/// text generated as a <c>double</c> and failed on the first real value. Only
/// TEXT is ever described this way: the Schema Service localizes TEXT and OBJECT
/// and spells an OBJECT out in place. So the value is always a string.
/// </para>
/// <para>
/// Resolving the reference also meant a download during <c>generate</c>, which
/// promises to read the snapshot and nothing else.
/// </para>
/// <para>
/// This happens while generating and not while pulling: the lockfile hashes the
/// schema text, so rewriting it there would report drift for every mixin.
/// </para>
/// </remarks>
internal static class LanguageDefinitions
{
    /// <summary>Replaces every such reference, at any depth.</summary>
    /// <param name="schema">The schema, as pulled.</param>
    /// <returns>The schema to generate from; the same text when nothing applies.</returns>
    public static string Inline(string schema)
    {
        if (!schema.Contains("languageValue", StringComparison.Ordinal))
        {
            return schema;
        }

        JsonNode? root = JsonNode.Parse(schema, documentOptions: new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        });

        if (root is not JsonObject document)
        {
            return schema;
        }

        Dictionary<string, JsonObject> shared = new(StringComparer.Ordinal);
        Replace(document, document, shared);

        // Added last, so the walk does not descend into them.
        foreach ((string name, JsonObject definition) in shared)
        {
            if (document["definitions"] is not JsonObject definitions)
            {
                document["definitions"] = definitions = [];
            }

            definitions[name] = definition;
        }

        return document.ToJsonString();
    }

    private static void Replace(JsonNode? node, JsonObject document, Dictionary<string, JsonObject> shared)
    {
        if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                Replace(item, document, shared);
            }
        }

        if (node is not JsonObject schema)
        {
            return;
        }

        switch (ReferencedFile(schema))
        {
            case "languageValue_v2.json":
                Become(schema, LanguageMap("string"));
                break;

            case "languageValueNullable_v2.json":
                Become(schema, LanguageMap(new JsonArray("string", "null")));
                break;

            case "languageValue_v1.json":
                Become(schema, SharedPair("LanguageValue", "string", document, shared));
                break;

            case "languageValueNullable_v1.json":
                Become(schema, SharedPair(
                    "LanguageValueNullable", new JsonArray("string", "null"), document, shared));
                break;

            default:
                foreach ((_, JsonNode? child) in schema)
                {
                    Replace(child, document, shared);
                }

                break;
        }
    }

    // Only the file name counts. The path carries a Cloudinary version segment,
    // which changes whenever Emporix uploads the file again.
    private static string? ReferencedFile(JsonObject schema)
        => schema["$ref"] is JsonValue reference
            && reference.TryGetValue(out string? text)
            && Uri.TryCreate(text, UriKind.Absolute, out Uri? url)
            && url.Fragment is "" or "#"
                ? url.Segments[^1]
                : null;

    // JSON Schema ignores whatever stands beside a $ref. The description is the
    // exception, because NJsonSchema turns it into the property's comment.
    private static void Become(JsonObject schema, JsonObject replacement)
    {
        JsonNode? description = schema["description"]?.DeepClone();
        schema.Clear();

        if (description is not null)
        {
            schema["description"] = description;
        }

        foreach ((string keyword, JsonNode? value) in replacement)
        {
            schema[keyword] = value?.DeepClone();
        }
    }

    private static JsonObject LanguageMap(JsonNode valueType) => new()
    {
        ["type"] = "object",
        ["additionalProperties"] = new JsonObject { ["type"] = valueType },
    };

    // A v1 value is a class rather than a dictionary, and NJsonSchema names an
    // inline one after its attribute. An attribute called «value» would then
    // become a class Value with a member Value, which does not compile. One named
    // definition avoids that and gives every attribute the same type.
    private static JsonObject SharedPair(
        string name,
        JsonNode valueType,
        JsonObject document,
        Dictionary<string, JsonObject> shared)
    {
        while ((document["definitions"] as JsonObject)?.ContainsKey(name) == true)
        {
            name += "V1";
        }

        shared[name] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["language"] = new JsonObject { ["type"] = "string" },
                ["value"] = new JsonObject { ["type"] = valueType },
            },
            ["required"] = new JsonArray("language", "value"),
        };

        return new JsonObject { ["$ref"] = $"#/definitions/{name}" };
    }
}
