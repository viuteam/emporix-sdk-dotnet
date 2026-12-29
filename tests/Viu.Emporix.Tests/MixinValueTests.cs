using System.Reflection;
using System.Text.Json;
using Viu.Emporix.MixinSync;

namespace Viu.Emporix.Tests;

/// <summary>
/// What the generated types make of a stored value: enums, and attributes the
/// schema requires.
/// </summary>
/// <remarks>
/// These compile and run the generated code. Every defect here compiled without
/// a warning, and showed only when a value was read or written.
/// </remarks>
public class MixinValueTests
{
    private const string Steps = """
        {"type":"object","required":["status","name","owner"],"properties":{
          "status":{"type":"string","enum":["PENDING","ACTIVE"]},
          "name":{"type":"string"},
          "round":{"type":"integer"},
          "owner":{"type":"object","additionalProperties":false,"required":["id"],"properties":{
            "id":{"type":"string"},"label":{"type":"string"}}},
          "votes":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["outcome"],"properties":{
            "outcome":{"type":"string","enum":["APPROVE","DECLINE"]},"comment":{"type":"string"}}}}}}
        """;

    [Fact]
    public void A_list_of_enum_values_survives_a_round_trip()
    {
        // NJsonSchema puts a converter on a property that is an enum, and leaves
        // a TODO on one that is a list of them. Such a list was read as numbers,
        // so one attribute made the whole mixin unreadable.
        const string mixins = """
            {"values":{"sizes":["M","S"],"parts":[{"colors":["RED"]}],"bySite":{"main":"S"}}}
            """;

        Assembly assembly = Compile("""
            {"type":"object","additionalProperties":false,"properties":{
              "sizes":{"type":"array","items":{"type":"string","enum":["S","M"]}},
              "parts":{"type":"array","items":{"type":"object","additionalProperties":false,"properties":{
                "colors":{"type":"array","items":{"type":"string","enum":["RED","BLUE"]}}}}},
              "bySite":{"type":"object","additionalProperties":{"type":"string","enum":["S","M"]}}}}
            """);

        GeneratedMixins.AssertSameJson(mixins, GeneratedMixins.Call(assembly, "RoundTrip", mixins));
    }

    [Theory]
    [InlineData("in-progress")]
    [InlineData("2XL")]
    [InlineData("paper")]
    [InlineData("role,resource")]
    [InlineData("/status")]
    [InlineData("a \"quoted\" \\ value")]
    public void An_enum_value_keeps_the_spelling_of_the_schema(string value)
    {
        // The C# member has another name: «paper» becomes Paper, which Emporix
        // refuses on the way back, and «in-progress» could not be read at all.
        string json = $"\"{JsonEncodedText.Encode(value)}\"";
        string mixins = $$"""{"values":{"one":{{json}},"many":[{{json}},"OTHER"] } }""";

        Assembly assembly = Compile($$"""
            {"type":"object","additionalProperties":false,"properties":{
              "one":{"type":"string","enum":[{{json}},"OTHER"]},
              "many":{"type":"array","items":{"type":"string","enum":[{{json}},"OTHER"]} } } }
            """);

        GeneratedMixins.AssertSameJson(mixins, GeneratedMixins.Call(assembly, "RoundTrip", mixins));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\" padded \"")]
    [InlineData("null")]
    public void An_enum_value_without_a_usable_name_does_not_break_the_others(string value)
    {
        // The converter accepts no such name. It says so when the type is first
        // used, and the registry holds every mixin of the tenant.
        const string mixins = """{"values":{"one":"S","many":["S"]}}""";

        foreach (bool enforceRequired in new[] { false, true })
        {
            Assembly assembly = Compile($$"""
                {"type":"object","additionalProperties":false,"properties":{
                  "one":{"type":["string","null"],"enum":["S",{{value}}]},
                  "many":{"type":"array","items":{"type":["string","null"],"enum":["S",{{value}}]} } } }
                """, enforceRequired);

            GeneratedMixins.AssertSameJson(mixins, GeneratedMixins.Call(assembly, "RoundTrip", mixins));
        }
    }

    [Fact]
    public void Generated_code_carries_no_open_task()
        => Assert.DoesNotContain("TODO", Generate("""
            {"type":"object","properties":{"sizes":{"type":"array","items":{"type":"string","enum":["S","M"]}}}}
            """)["Values.g.cs"], StringComparison.Ordinal);

    [Theory]
    [InlineData("""{"name":"n","owner":{"id":"o"}}""", "status")]
    [InlineData("""{"status":"ACTIVE","owner":{"id":"o"}}""", "name")]
    [InlineData("""{"status":"ACTIVE","name":"n"}""", "owner")]
    [InlineData("""{"status":"ACTIVE","name":"n","owner":{"label":"l"}}""", "id")]
    [InlineData("""{"status":"ACTIVE","name":"n","owner":{"id":"o"},"votes":[{"comment":"c"}]}""", "outcome")]
    [InlineData("""{"status":"ACTIVE","name":null,"owner":{"id":"o"}}""", "name")]
    [InlineData("""{"status":"ACTIVE","name":"n","owner":null}""", "owner")]
    [InlineData("""{"status":null,"name":"n","owner":{"id":"o"}}""", "status")]
    public void With_enforceRequired_a_value_without_a_required_attribute_is_refused(string value, string attribute)
    {
        Assembly assembly = Compile(Steps, enforceRequired: true);

        TargetInvocationException error = Assert.Throws<TargetInvocationException>(
            () => GeneratedMixins.Call(assembly, "RoundTrip", $$"""{"values":{{value}} }"""));

        Assert.Contains(attribute, Assert.IsType<JsonException>(error.InnerException).Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void With_enforceRequired_a_complete_value_survives_a_round_trip_and_can_be_queried()
    {
        const string mixins = """
            {"values":{"status":"ACTIVE","name":"n","owner":{"id":"o"},"votes":[{"outcome":"DECLINE"}],"later":1}}
            """;

        Assembly assembly = Compile(Steps, enforceRequired: true, """
                public static string Query(string mixins)
                    => MixinQuery.For(Tenant.Values).Where(v => v.Name, Condition.EqualTo("n")).Build().Build();
            """);

        GeneratedMixins.AssertSameJson(mixins, GeneratedMixins.Call(assembly, "RoundTrip", mixins));
        Assert.Equal("mixins.values.name:n", GeneratedMixins.Call(assembly, "Query", mixins));
    }

    [Fact]
    public void An_optional_attribute_may_be_missing_or_null_either_way()
    {
        const string mixins = """{"values":{"status":"ACTIVE","name":"n","owner":{"id":"o","label":null},"votes":null}}""";
        const string expected = """{"values":{"status":"ACTIVE","name":"n","owner":{"id":"o"}}}""";

        GeneratedMixins.AssertSameJson(expected, GeneratedMixins.Call(Compile(Steps), "RoundTrip", mixins));
        GeneratedMixins.AssertSameJson(expected, GeneratedMixins.Call(Compile(Steps, enforceRequired: true), "RoundTrip", mixins));
    }

    [Fact]
    public void Without_enforceRequired_an_incomplete_value_is_still_read()
    {
        // The default on purpose: an entity saved before an attribute became
        // required stays valid in Emporix, and a shop has to go on showing it.
        string value = GeneratedMixins.Call(Compile(Steps), "RoundTrip", """{"values":{"name":"n"}}""");

        Assert.Contains("\"name\":\"n\"", value, StringComparison.Ordinal);
    }

    private static IReadOnlyDictionary<string, string> Generate(string schema, bool enforceRequired = false) => Generator.Generate(
    [
        new RawMixin
        {
            Key = "values", Entity = "PRODUCT", Version = 1, Url = "https://example.org/values_v1.json", Schema = schema,
        },
    ], "Acme.Mixins", enforceRequired);

    private static Assembly Compile(string schema, bool enforceRequired = false, string probe = "")
        => GeneratedMixins.Compile(Generate(schema, enforceRequired).Values.Append($$"""
            #nullable enable
            using Viu.Emporix.Mixins;
            using Tenant = Acme.Mixins.Mixins;
            public static class Probe
            {
                public static string RoundTrip(string mixins)
                    => MixinWriter.Create().Set(Tenant.Values,
                        MixinReader.Read(System.Text.Json.JsonDocument.Parse(mixins).RootElement, Tenant.Values)!).Values.GetRawText();
            {{probe}}
            }
            """));
}
