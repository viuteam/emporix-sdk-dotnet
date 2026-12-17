using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Viu.Emporix.MixinSync;

namespace Viu.Emporix.Tests;

/// <summary>
/// Localized attributes, which a hosted schema describes by reference.
/// </summary>
/// <remarks>
/// The fixtures are Emporix's own shared definitions, copied byte for byte. They
/// allow boolean, number and string for a value, and NJsonSchema picks number,
/// so every localized text used to generate as a <c>double</c>. A local server
/// hands them out here: the references resolve exactly as they do in production,
/// and every request the generator makes is counted.
/// </remarks>
public sealed class MixinLocalizedTests : IDisposable
{
    private const string Map = "System.Collections.Generic.IDictionary<string, string>";
    private const string NullableMap = "System.Collections.Generic.IDictionary<string, string?>";

    private readonly DefinitionServer _server = new();

    public void Dispose() => _server.Dispose();

    [Theory]
    [InlineData("languageValue_v2.json", Map)]
    [InlineData("languageValueNullable_v2.json", NullableMap)]
    public void A_localized_text_is_a_map_of_strings(string definition, string type)
    {
        string code = Types($$"""
            {"type":"object","additionalProperties":false,"properties":{
              "content":{{Ref(definition)}} } }
            """);

        Assert.Contains($"public {type}? Content {{ get; set; }}", code, StringComparison.Ordinal);
        AssertNoTraceOfTheReference(code);
    }

    [Theory]
    [InlineData("languageValue_v2.json", Map)]
    [InlineData("languageValueNullable_v2.json", NullableMap)]
    public void A_localized_text_is_found_at_any_depth(string definition, string type)
    {
        // The Schema Service allows a localized TEXT inside a plain OBJECT and as
        // an array item.
        string code = Types($$"""
            {"type":"object","additionalProperties":false,"properties":{
              "labels":{"type":"array","items":{{Ref(definition)}} },
              "seo":{"type":"object","additionalProperties":false,"properties":{
                "title":{{Ref(definition)}},
                "keywords":{"type":"array","items":{{Ref(definition)}} } } } } }
            """);

        Assert.Contains($"ICollection<{type}>? Labels {{", code, StringComparison.Ordinal);
        Assert.Contains($"public {type}? Title {{", code, StringComparison.Ordinal);
        Assert.Contains($"ICollection<{type}>? Keywords {{", code, StringComparison.Ordinal);
        AssertNoTraceOfTheReference(code);
    }

    [Fact]
    public void A_description_beside_the_reference_is_kept()
    {
        string code = Types($$"""
            {"type":"object","properties":{"content":{
              "description":"Shown on the detail page.",
              "$ref":"{{_server.Url("languageValue_v2.json")}}" } } }
            """);

        Assert.Contains("Shown on the detail page.", code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("languageValue_v1.json", "string", "LanguageValue")]
    [InlineData("languageValueNullable_v1.json", "string?", "LanguageValueNullable")]
    public void A_v1_localized_text_is_a_list_of_language_and_value(string definition, string type, string name)
    {
        string code = Types($$"""
            {"type":"object","additionalProperties":false,"properties":{
              "content":{"type":"array","items":{{Ref(definition)}} },
              "teaser":{"type":"array","items":{{Ref(definition)}} } } }
            """);

        Assert.Contains($"ICollection<{name}>? Content {{", code, StringComparison.Ordinal);
        Assert.Contains($"ICollection<{name}>? Teaser {{", code, StringComparison.Ordinal);
        Assert.Contains($"public {type} Value {{", code, StringComparison.Ordinal);
        AssertNoTraceOfTheReference(code);
    }

    [Fact]
    public void A_v2_text_survives_a_round_trip_and_can_be_queried()
    {
        const string mixins = """{"texts":{"content":{"de":"<p>Text</p>","en":null},"labels":[{"de":"Neu"}]}}""";

        Assembly assembly = CompileWithProbe(
            $$"""
            {"type":"object","additionalProperties":false,"properties":{
              "content":{{Ref("languageValueNullable_v2.json")}},
              "labels":{"type":"array","items":{{Ref("languageValue_v2.json")}} } } }
            """,
            """
            // Typed on purpose: it does not compile unless the property is this map.
            System.Collections.Generic.IDictionary<string, string?> content = value.Content!;
            return content["de"] + "|" + (content["en"] ?? "null");
            """);

        Assert.Equal("<p>Text</p>|null", Call(assembly, "Inspect", mixins));
        AssertSameJson(mixins, Call(assembly, "RoundTrip", mixins));
        Assert.Equal("mixins.texts.content.de:Text", Call(assembly, "Query", mixins));
    }

    [Fact]
    public void A_v1_text_survives_a_round_trip()
    {
        // «value» and «language» are attribute names a tenant may well use. Were
        // the item type named after its attribute, they would become classes with
        // a member of their own name, which is CS0542.
        const string mixins = """
            {"texts":{
              "content":[{"language":"de","value":"<p>Text</p>"},{"language":"en","value":"Text"}],
              "value":[{"language":"de","value":"Wert"}],
              "language":[{"language":"de","value":"Sprache"}]}}
            """;

        Assembly assembly = CompileWithProbe(
            $$"""
            {"type":"object","additionalProperties":false,"properties":{
              "content":{"type":"array","items":{{Ref("languageValueNullable_v1.json")}} },
              "value":{"type":"array","items":{{Ref("languageValue_v1.json")}} },
              "language":{"type":"array","items":{{Ref("languageValue_v1.json")}} } } }
            """,
            """return System.Linq.Enumerable.First(value.Content!).Value!;""");

        Assert.Equal("<p>Text</p>", Call(assembly, "Inspect", mixins));
        AssertSameJson(mixins, Call(assembly, "RoundTrip", mixins));
    }

    [Fact]
    public void A_definition_the_schema_declares_itself_is_not_overwritten()
    {
        string code = Types($$"""
            {"type":"object","additionalProperties":false,
             "definitions":{"LanguageValue":{"type":"object","properties":{"own":{"type":"string"} } } },
             "properties":{
              "mine":{"$ref":"#/definitions/LanguageValue"},
              "content":{"type":"array","items":{{Ref("languageValue_v1.json")}} } } }
            """);

        Assert.Contains("string? Own {", code, StringComparison.Ordinal);
        Assert.Contains("string Language {", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_registry_binds_the_mixin_and_not_a_type_it_references()
    {
        // A referenced type is emitted ahead of the mixin's own, and the registry
        // took whichever class came first: the descriptor was then bound to the
        // referenced type, and reading the mixin returned that instead.
        IReadOnlyDictionary<string, string> files = Generate("""
            {"type":"object","additionalProperties":false,
             "definitions":{"Size":{"type":"object","properties":{"width":{"type":"number"}}}},
             "properties":{"size":{"$ref":"#/definitions/Size"}}}
            """);

        Assert.Contains("MixinDescriptor<Acme.Mixins.Texts.TextsMixinV1>", files["Registry.g.cs"], StringComparison.Ordinal);
    }

    private string Ref(string definition) => $$"""{"$ref":"{{_server.Url(definition)}}"}""";

    private static IReadOnlyDictionary<string, string> Generate(string schema) => Generator.Generate(
    [
        new RawMixin
        {
            Key = "texts", Entity = "PRODUCT", Version = 1, Url = "https://example.org/texts.v1.json", Schema = schema,
        },
    ], "Acme.Mixins");

    private static string Types(string schema) => Generate(schema)["Texts.g.cs"];

    private void AssertNoTraceOfTheReference(string code)
    {
        Assert.DoesNotMatch(@"class Json\d*\b", code);
        Assert.DoesNotContain("double", code, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    private static void AssertSameJson(string expected, string actual)
        => Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}{Environment.NewLine}but got {actual}");

    // Compiles everything the generator wrote, the registry and the contexts
    // included, together with a typed probe. The probe keeps the reflection down
    // to one call with strings, and makes the compiler check the property types.
    private Assembly CompileWithProbe(string schema, string inspect)
    {
        string probe = $$"""
            #nullable enable
            using Viu.Emporix.Mixins;
            using Tenant = Acme.Mixins.Mixins;
            public static class Probe
            {
                private static Acme.Mixins.Texts.TextsMixinV1 Read(string mixins)
                    => MixinReader.Read(System.Text.Json.JsonDocument.Parse(mixins).RootElement, Tenant.Texts)!;

                public static string Inspect(string mixins)
                {
                    var value = Read(mixins);
                    {{inspect}}
                }

                public static string RoundTrip(string mixins)
                    => MixinWriter.Create().Set(Tenant.Texts, Read(mixins)).Values.GetRawText();

                public static string Query(string mixins)
                    => MixinQuery.For(Tenant.Texts)
                        .WhereLocalized(t => t.Content, "de", Condition.EqualTo("Text"))
                        .Build()
                        .Build();
            }
            """;

        CSharpCompilation compilation = CSharpCompilation.Create(
            "GeneratedLocalizedMixins",
            Generate(schema).Values.Append(probe).Select(source => CSharpSyntaxTree.ParseText(source)),
            MixinGeneratorCompilationTests.ReferenceAssemblies(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create(JsonSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out Compilation complete, out _);

        using MemoryStream image = new();
        Assert.Empty(complete.Emit(image).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(_server.Requests);
        image.Position = 0;

        return Load(image);
    }

    private const string TestOnly = "Tests are never trimmed or published ahead of time.";

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    private static Assembly Load(Stream image)
        => new AssemblyLoadContext("generated mixins", isCollectible: true).LoadFromStream(image);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = TestOnly)]
    private static ISourceGenerator JsonSourceGenerator()
    {
        string path = typeof(MixinLocalizedTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => string.Equals(a.Key, "JsonSourceGeneratorPath", StringComparison.Ordinal))
            .Value!;

        Type generator = Assembly.LoadFrom(path)
            .GetType("System.Text.Json.SourceGeneration.JsonSourceGenerator", throwOnError: true)!;

        return ((IIncrementalGenerator)Activator.CreateInstance(generator)!).AsSourceGenerator();
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = TestOnly)]
    private static string Call(Assembly assembly, string method, string argument)
        => (string)assembly.GetType("Probe")!.GetMethod(method)!.Invoke(null, [argument])!;

    /// <summary>Serves the fixtures over HTTP and records what was asked for.</summary>
    private sealed class DefinitionServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _requests = new();

        // Read up front and looked up by name, so a request never becomes a path.
        private readonly Dictionary<string, byte[]> _definitions = Directory
            .EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "LanguageDefinitions"))
            .ToDictionary(file => Path.GetFileName(file), File.ReadAllBytes, StringComparer.Ordinal);

        public DefinitionServer()
        {
            _listener.Start();
            _ = ServeAsync();
        }

        public IReadOnlyCollection<string> Requests => _requests;

        public string Url(string definition)
            => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/raw/upload/v1691386216/schemata2/{definition}";

        public void Dispose() => _listener.Dispose();

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    using TcpClient client = await _listener.AcceptTcpClientAsync();
                    await using NetworkStream stream = client.GetStream();
                    using StreamReader reader = new(stream, leaveOpen: true);

                    string path = (await reader.ReadLineAsync() ?? string.Empty).Split(' ').ElementAtOrDefault(1) ?? "/";
                    _requests.Enqueue(path);

                    while (!string.IsNullOrEmpty(await reader.ReadLineAsync()))
                    {
                        // Skip the headers.
                    }

                    byte[] body = _definitions[path[(path.LastIndexOf('/') + 1)..]];

                    await stream.WriteAsync(Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));
                    await stream.WriteAsync(body);
                }
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                // The test is over.
            }
        }
    }
}
