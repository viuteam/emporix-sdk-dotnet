using Viu.Emporix.SpecSync;

namespace Viu.Emporix.Tests;

/// <summary>
/// Checks the generation pipeline. The repairs are the delicate part: one that
/// reaches too far damages hundreds of types at once.
/// </summary>
public class SpecSyncTests
{
    // ---------- Specification repairs ----------

    [Fact]
    public void Every_service_specific_patch_names_a_known_service()
    {
        // An entry for a service that does not exist would never run and would
        // quietly do nothing.
        HashSet<string> known = [.. SpecCatalog.All.Select(spec => spec.Name)];

        Assert.All(SpecPatches.ByService.Keys, name => Assert.Contains(name, known));
    }

    [Fact]
    public void Whitespace_only_lines_become_truly_empty()
    {
        // The trigger: a line of nothing but spaces right after »|«.
        const string yaml = "description: |\n        \n        Ein Text.\n";

        PatchOutcome outcome = SpecPatches.Apply("anything", yaml);

        Assert.Equal("description: |\n\n        Ein Text.\n", outcome.Yaml);
    }

    [Fact]
    public void Regex_escapes_in_patterns_are_left_alone()
    {
        // The dangerous case: \d and \s appear in search patterns and must not be
        // treated like the YAML escapes \_ and \L.
        const string yaml = "pattern: \"^[\\\\d]+$\"\nother: \"a\\\\sb\"\n";

        PatchOutcome outcome = SpecPatches.Apply("anything", yaml);

        Assert.Contains(@"\d", outcome.Yaml, StringComparison.Ordinal);
        Assert.Contains(@"\s", outcome.Yaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Yaml_only_escapes_are_replaced()
    {
        const string yaml = "description: \"a\\_b\\L\"\n";

        PatchOutcome outcome = SpecPatches.Apply("anything", yaml);

        Assert.Equal("description: \"a b\"\n", outcome.Yaml);
    }

    [Fact]
    public void A_patch_that_changes_nothing_is_reported_as_stale()
    {
        // The report is the only sign that Emporix fixed a defect and the repair
        // can go.
        PatchOutcome outcome = SpecPatches.Apply("media", "harmless content\n");

        Assert.NotEmpty(outcome.Stale);
        Assert.Empty(outcome.Applied);
    }

    [Fact]
    public void Patches_are_repeatable()
    {
        const string yaml = "description: |\n    \n    Text mit a\\_b\n";

        PatchOutcome once = SpecPatches.Apply("anything", yaml);
        PatchOutcome twice = SpecPatches.Apply("anything", once.Yaml);

        Assert.Equal(once.Yaml, twice.Yaml);
    }

    // ---------- Specification state ----------

    [Fact]
    public void The_digest_reacts_to_any_change()
    {
        Assert.NotEqual(SyncManifest.Hash("a"), SyncManifest.Hash("b"));
        Assert.Equal(SyncManifest.Hash("a"), SyncManifest.Hash("a"));
    }

    [Theory]
    [InlineData("info:\n  version: 1.2.3\n", "1.2.3")]
    [InlineData("info:\n  version: '4.5'\n", "4.5")]
    [InlineData("info:\n  version:\n", "")]
    [InlineData("kein info-Block\n", "")]
    public void The_version_is_read_from_the_info_block(string yaml, string expected)
    {
        Assert.Equal(expected, SyncManifest.ReadSpecVersion(yaml));
    }

    [Fact]
    public void Only_changed_digests_are_reported()
    {
        SyncManifest before = Manifest(("a", "1"), ("b", "2"));
        SyncManifest after = Manifest(("a", "1"), ("b", "GEÄNDERT"), ("c", "3"));

        Assert.Equal(["b", "c"], SyncManifest.Diff(before, after));
    }

    [Fact]
    public void A_first_run_reports_nothing_as_changed()
    {
        Assert.Empty(SyncManifest.Diff(null, Manifest(("a", "1"))));
    }

    [Fact]
    public async Task A_cached_fetch_downloads_once_and_then_reads_offline()
    {
        // The CI skill run fetches with no network once Claude starts, from raw
        // copies an earlier step left behind.
        string cache = Path.Combine(Path.GetTempPath(), $"spec-cache-{Guid.NewGuid():N}");
        SpecSource spec = new("media", "https://example.test/media.yml");
        StubHttpMessageHandler handler = new(System.Net.HttpStatusCode.OK, "openapi: 3.0.0\n");
        using HttpClient http = new(handler);

        try
        {
            string first = await SpecDownload.ReadAsync(http, spec, cache, CancellationToken.None);
            string second = await SpecDownload.ReadAsync(http, spec, cache, CancellationToken.None);

            Assert.Equal("openapi: 3.0.0\n", first);
            Assert.Equal(first, second);
            Assert.Equal(1, handler.CallCount);
            Assert.Equal(first, await File.ReadAllTextAsync(Path.Combine(cache, "media.yml")));
        }
        finally
        {
            Directory.Delete(cache, recursive: true);
        }
    }

    // ---------- Post-processing the generated code ----------

    [Fact]
    public void An_empty_class_deriving_from_string_is_dissolved()
    {
        string source = Wrap("""
                [System.CodeDom.Compiler.GeneratedCode("NJsonSchema", "x")]
                public partial class Name : string
                {

                }

                public partial class Catalog
                {
                    public Name? Name { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> resolved) =
            GeneratedCodeFixer.ResolveEmptyAliasClasses(source);

        Assert.Contains("Name → string", resolved);
        Assert.DoesNotContain("class Name : string", result, StringComparison.Ordinal);
        Assert.Contains("public string? Name { get; set; }", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_class_with_members_is_never_dissolved()
    {
        // The expensive mistake would be taking a class with content for a mere
        // alias.
        string source = Wrap("""
                [System.CodeDom.Compiler.GeneratedCode("NJsonSchema", "x")]
                public partial class Price : BasePrice
                {
                    public string? Currency { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> resolved) =
            GeneratedCodeFixer.ResolveEmptyAliasClasses(source);

        Assert.Empty(resolved);
        Assert.Contains("class Price : BasePrice", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_declared_type_is_never_replaced_by_raw_json()
    {
        // This is exactly where an earlier version went wrong: it replaced
        // hundreds of valid types because it failed to find their declaration.
        string source = Wrap("""
                public partial class CalculatedPrice
                {
                    public string? Currency { get; set; } = default!;
                }

                public partial class Cart
                {
                    public CalculatedPrice? CalculatedPrice { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> replaced) =
            GeneratedCodeFixer.ResolveDanglingTypeReferences(source);

        Assert.Empty(replaced);
        Assert.Contains("public CalculatedPrice? CalculatedPrice", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_reference_to_a_missing_type_becomes_raw_json()
    {
        string source = Wrap("""
                public partial class Config
                {
                    public Token? Token { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> replaced) =
            GeneratedCodeFixer.ResolveDanglingTypeReferences(source);

        Assert.Equal(["Token"], replaced);
        Assert.Contains("System.Text.Json.JsonElement? Token", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_generic_type_parameter_is_never_replaced()
    {
        string source = Wrap("""
                public partial class Wrapper<TResult>
                {
                    public TResult? Result { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> replaced) =
            GeneratedCodeFixer.ResolveDanglingTypeReferences(source);

        Assert.Empty(replaced);
        Assert.Contains("public TResult? Result", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_type_inside_a_collection_becomes_raw_json()
    {
        string source = Wrap("""
                public partial class Agent
                {
                    public System.Collections.Generic.ICollection<Conditions> Conditions { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> replaced) =
            GeneratedCodeFixer.ResolveDanglingTypeReferences(source);

        Assert.Equal(["Conditions"], replaced);
        Assert.Contains("ICollection<System.Text.Json.JsonElement>", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_declared_type_inside_a_collection_is_left_alone()
    {
        string source = Wrap("""
                public partial class Item
                {
                    public string? Code { get; set; } = default!;
                }

                public partial class Cart
                {
                    public System.Collections.Generic.ICollection<Item> Items { get; set; } = default!;
                }
            """);

        (string _, IReadOnlyList<string> replaced) =
            GeneratedCodeFixer.ResolveDanglingTypeReferences(source);

        Assert.Empty(replaced);
    }

    [Fact]
    public void A_pinned_type_takes_its_name_back_and_the_newcomer_gets_another()
    {
        // The schema specification on 2026-11-09: a second inline arrayType,
        // earlier in the file, took the name and pushed SchemaAttribute's to
        // ArrayType2. The property names must stay as they are.
        string source = Wrap("""
                public partial class SchemaFileAttributeResponse
                {
                    public ArrayType? ArrayType { get; set; } = default!;
                }

                public partial class SchemaAttribute
                {
                    public ArrayType2? ArrayType { get; set; } = default!;
                }

                public partial class ArrayType
                {
                    public System.Collections.Generic.ICollection<SchemaFileAttributeResponse>? Attributes { get; set; } = default!;
                }

                public partial class ArrayType2
                {
                    public System.Collections.Generic.ICollection<SchemaAttribute>? Attributes { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> pinned, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.PinTypeNames(
                source,
                [new("SchemaAttribute.ArrayType", "ArrayType", "SchemaFileArrayType")]);

        Assert.Single(pinned);
        Assert.Empty(missed);
        Assert.Contains("public SchemaFileArrayType? ArrayType { get;", result, StringComparison.Ordinal);
        Assert.Contains("public ArrayType? ArrayType { get;", result, StringComparison.Ordinal);
        Assert.Matches(@"class SchemaFileArrayType\s*\{\s*public System\.Collections\.Generic\.ICollection<SchemaFileAttributeResponse>\?", result);
        Assert.Matches(@"class ArrayType\s*\{\s*public System\.Collections\.Generic\.ICollection<SchemaAttribute>\?", result);
        Assert.DoesNotContain("ArrayType2", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pin_already_in_place_changes_nothing_and_a_lost_one_is_reported()
    {
        string source = Wrap("""
                public partial class SchemaAttribute
                {
                    public ArrayType? ArrayType { get; set; } = default!;
                }
            """);

        (string result, IReadOnlyList<string> pinned, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.PinTypeNames(
                source,
                [
                    new("SchemaAttribute.ArrayType", "ArrayType", "SchemaFileArrayType"),
                    new("SchemaAttribute.Gone", "Gone", "GoneElsewhere"),
                ]);

        Assert.Empty(pinned);
        Assert.Equal(["SchemaAttribute.Gone"], missed);
        Assert.Equal(source, result);
    }

    [Fact]
    public void Every_type_name_pin_names_a_known_service()
    {
        HashSet<string> known = [.. SpecCatalog.All.Select(spec => spec.Name)];

        Assert.All(GeneratedCodeFixer.PinnedTypeNames.Keys, name => Assert.Contains(name, known));
    }

    private static string Wrap(string body) => $"namespace X;\n\n{body}\n";

    private static SyncManifest Manifest(params (string Name, string Digest)[] services)
        => new()
        {
            GeneratedAt = DateTimeOffset.UnixEpoch,
            Services = new SortedDictionary<string, SpecManifestEntry>(
                services.ToDictionary(
                    service => service.Name,
                    service => new SpecManifestEntry
                    {
                        Url = "https://example.test",
                        SpecVersion = string.Empty,
                        FetchedAt = DateTimeOffset.UnixEpoch,
                        Sha256 = service.Digest,
                    },
                    StringComparer.Ordinal),
                StringComparer.Ordinal),
        };

    // ---------- Localized and union properties ----------
    //
    // Every case below is one a live call found. Unit tests could not have:
    // the specification and the generated code agreed with each other, and both
    // disagreed with the API.

    [Fact]
    public void A_union_spelled_out_on_the_property_is_recognised()
    {
        // The tax service does this. Only the $ref form was handled at first,
        // so taxClass.name shipped typed as a map and reading a tax
        // configuration threw on a tenant that stores a plain string.
        const string yaml = """
            components:
              schemas:
                taxClass:
                  type: object
                  properties:
                    name:
                      description: |-
                        A long description that pushes the union well past any
                        fixed look-ahead window.

                        Another paragraph, for good measure.
                      oneOf:
                        - type: object
                          additionalProperties:
                            type: string
                        - type: string
            """;

        Assert.Contains("TaxClass.Name", LocalizedProperties.Read(yaml));
    }

    [Fact]
    public void A_union_nested_deeper_is_not_attributed_to_the_property_above_it()
    {
        // A oneOf three levels down inside an array's items belongs to the
        // property it is on, not to the outermost one. Attributing it upwards
        // flagged «AggregateFee.Elements» as localized text.
        const string yaml = """
            components:
              schemas:
                aggregateFee:
                  type: object
                  properties:
                    elements:
                      type: array
                      items:
                        type: object
                        properties:
                          name:
                            oneOf:
                              - type: string
                              - type: object
                                additionalProperties:
                                  type: string
            """;

        IReadOnlyCollection<string> found = LocalizedProperties.Read(yaml);

        Assert.Contains("AggregateFee.Elements.Name", found);
        Assert.DoesNotContain("AggregateFee.Elements", found);
    }

    [Fact]
    public void A_path_operation_is_not_mistaken_for_a_schema()
    {
        // «post:» sits at a schema's indentation, and its requestBody has a
        // «content» property whose media type holds a schema — which is how
        // «Post.Content» reached the list of localized properties.
        const string yaml = """
            paths:
              /thing:
                post:
                  requestBody:
                    content:
                      application/json:
                        schema:
                          oneOf:
                            - type: string
                            - type: object
                              additionalProperties:
                                type: string
            """;

        Assert.DoesNotContain("Post.Content", LocalizedProperties.Read(yaml));
    }

    [Fact]
    public void A_union_of_named_object_types_is_read_separately()
    {
        // Not a localized value: three provider shapes with no discriminator.
        const string yaml = """
            components:
              schemas:
                agent:
                  type: object
                  properties:
                    llmConfig:
                      oneOf:
                        - $ref: '#/components/schemas/EmporixLlm'
                        - $ref: '#/components/schemas/ApiKeyLlm'
                        - $ref: '#/components/schemas/SelfHostedLlm'
            """;

        Assert.Contains("Agent.LlmConfig", LocalizedProperties.ReadUnions(yaml));
        Assert.Empty(LocalizedProperties.Read(yaml));
    }

    [Fact]
    public void A_property_pointing_at_a_named_union_is_read_as_a_union()
    {
        // The webhook write's configuration since 2026-12-09: the union moved
        // into a schema of its own, which NSwag emits as an empty class.
        const string yaml = """
            components:
              schemas:
                WebhookProviderConfiguration:
                  description: Configuration for the chosen provider.
                  anyOf:
                    - $ref: '#/components/schemas/EmptyConfiguration'
                    - $ref: '#/components/schemas/SvixConfig'
                    - $ref: '#/components/schemas/HttpConfig'
                WebhookConfigUpdate:
                  type: object
                  properties:
                    configuration:
                      $ref: '#/components/schemas/WebhookProviderConfiguration'
                    provider:
                      $ref: '#/components/schemas/Provider'
                AgentMcpServerResponse:
                  type: object
                  properties:
                    mcpServer:
                      allOf:
                        - $ref: '#/components/schemas/WebhookProviderConfiguration'
                        - description: Wrapped to carry a description.
            """;

        IReadOnlyCollection<string> unions = LocalizedProperties.ReadUnions(yaml);

        Assert.Contains("WebhookConfigUpdate.Configuration", unions);
        Assert.Contains("AgentMcpServerResponse.McpServer", unions);
        Assert.DoesNotContain("WebhookConfigUpdate.Provider", unions);
    }

    [Fact]
    public void A_named_schema_with_properties_beside_its_union_is_not_a_named_union()
    {
        // NSwag generates the properties; retyping the reference would lose them.
        const string yaml = """
            components:
              schemas:
                SearchRequest:
                  type: object
                  properties:
                    index:
                      type: string
                  anyOf:
                    - $ref: '#/components/schemas/WithQueries'
                    - $ref: '#/components/schemas/WithFilters'
                SavedSearch:
                  type: object
                  properties:
                    request:
                      $ref: '#/components/schemas/SearchRequest'
            """;

        Assert.Empty(LocalizedProperties.ReadUnions(yaml));
    }

    [Theory]
    [InlineData("ai-service")]
    [InlineData("webhook")]
    public void A_discriminator_is_removed_and_its_property_kept(string service)
    {
        // The shape upstream adopted on 2026-12-09. Kept, the discriminator
        // becomes a reflection-based converter and the provider property vanishes.
        const string yaml = """
            components:
              schemas:
                LlmConfigRequest:
                  type: object
                  properties:
                    provider:
                      $ref: '#/components/schemas/LlmProvider'
                  required:
                    - provider
                  discriminator:
                    propertyName: provider
                    mapping:
                      openai: '#/components/schemas/OpenAiLlmRequest'
                      google: '#/components/schemas/GoogleLlmRequest'
                OpenAiLlmRequest:
                  allOf:
                    - $ref: '#/components/schemas/LlmConfigRequest'

            """;

        PatchOutcome outcome = SpecPatches.Apply(service, yaml);

        Assert.DoesNotContain("discriminator", outcome.Yaml, StringComparison.Ordinal);
        Assert.DoesNotContain("mapping", outcome.Yaml, StringComparison.Ordinal);
        Assert.Contains(
            "      required:\n        - provider\n    OpenAiLlmRequest:",
            outcome.Yaml,
            StringComparison.Ordinal);
        Assert.Contains("$ref: '#/components/schemas/LlmProvider'", outcome.Yaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_closed_schema_type_enum_becomes_a_plain_string()
    {
        // The description allows any custom schema type id, the enum did not:
        // GET /schemas failed to parse on a tenant with custom entities.
        const string yaml = """
            components:
              schemas:
                SchemaType:
                  type: string
                  description: Type which the schema should be assigned to. Can be one of the predefined values or any custom schema type id.
                  enum: [AVAILABILITY, CART, CATEGORY, PRODUCT, CLASSIFICATION]
                SchemaTypes:
                  type: array
                  items:
                    $ref: '#/components/schemas/SchemaType'

            """;

        PatchOutcome outcome = SpecPatches.Apply("schema", yaml);

        Assert.DoesNotContain("enum:", outcome.Yaml, StringComparison.Ordinal);
        Assert.Contains(
            "    SchemaType:\n      type: string\n      description: Type which the schema should be assigned to.",
            outcome.Yaml,
            StringComparison.Ordinal);
        Assert.Contains("    SchemaTypes:\n      type: array\n", outcome.Yaml, StringComparison.Ordinal);
        Assert.Empty(outcome.Stale);
    }

    [Fact]
    public void The_vendored_schema_specification_has_no_schema_type_enum()
    {
        // The repair runs on fetch; the vendored file has to carry its result,
        // or the next generate brings the enum back.
        string yaml = File.ReadAllText(Path.Combine(SpecPathTests.FindRepositoryRoot().FullName, "specs", "schema.yml"));

        Assert.Null(SpecPatches.ByService["schema"][0].Apply(yaml));
        Assert.Contains("    SchemaType:\n      type: string\n      description:", yaml, StringComparison.Ordinal);
    }

    [Fact]
    public void A_union_with_an_array_branch_is_read_as_a_union()
    {
        // The configuration service's value. Generated as «object», it threw on
        // the first object or array a caller tried to write.
        const string yaml = """
            components:
              schemas:
                BaseConfiguration:
                  type: object
                  properties:
                    value:
                      description: Configuration value.
                      oneOf:
                        - type: object
                        - type: string
                        - type: array
                          items:
                            type: object
                        - type: boolean
            """;

        Assert.Contains("BaseConfiguration.Value", LocalizedProperties.ReadUnions(yaml));
        Assert.Empty(LocalizedProperties.Read(yaml));
    }

    [Fact]
    public void A_localized_property_is_retyped_from_either_branch()
    {
        // NSwag picks whichever branch the specification listed first, and both
        // have been seen: products came back as a map typed as string, a tax
        // class as a string typed as a map.
        const string source = """
                public partial class Product
                {
                    public string? Name { get; set; }
                }

                public partial class TaxClass
                {
                    public System.Collections.Generic.IDictionary<string, string> Name { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.RetypeLocalizedProperties(source, ["Product.Name", "TaxClass.Name"]);

        Assert.Equal(2, retyped.Count);
        Assert.Empty(missed);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(
            result, @"Viu\.Emporix\.LocalizedString\? Name"));
    }

    [Fact]
    public void A_localized_property_left_as_raw_json_is_retyped_in_its_own_class()
    {
        // order-v2's ExternalFee.Name reaches localizedValue through allOf and
        // arrives as JsonElement. The rule did not match that, ran on, and
        // retyped TaxValues.Name — a plain string — instead.
        const string source = """
                public partial class ExternalFee
                {
                    public System.Text.Json.JsonElement? Name { get; set; }
                }

                public partial class TaxValues
                {
                    public string? Name { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.RetypeLocalizedProperties(source, ["ExternalFee.Name"]);

        Assert.Single(retyped);
        Assert.Empty(missed);
        Assert.Contains("public Viu.Emporix.LocalizedString? Name", result, StringComparison.Ordinal);
        Assert.Contains("public string? Name", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_localized_property_that_cannot_be_found_is_reported()
    {
        // Previously a silent no-op, which is how taxClass.name shipped broken:
        // the specification was read correctly and the replacement found
        // nothing to replace.
        const string source = "public partial class Product { public int Age { get; set; } }";

        (_, IReadOnlyList<string> retyped, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.RetypeLocalizedProperties(source, ["Product.Name"]);

        Assert.Empty(retyped);
        Assert.Equal(["Product.Name"], missed);
    }

    [Fact]
    public void A_nested_path_is_resolved_through_the_generated_code()
    {
        // «QuoteResponseItem.Zone.Name» has to become «Zone2.Name», and only the
        // generated code knows the nested class ended up called Zone2.
        const string source = """
                public partial class QuoteResponseItem
                {
                    public Zone2? Zone { get; set; }
                }

                public partial class Zone2
                {
                    public string? Id { get; set; }
                    public string? Name { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, _) =
            GeneratedCodeFixer.RetypeLocalizedProperties(source, ["QuoteResponseItem.Zone.Name"]);

        Assert.Equal(["QuoteResponseItem.Zone.Name"], retyped);
        Assert.Contains("Viu.Emporix.LocalizedString? Name", result, StringComparison.Ordinal);
        Assert.Contains("string? Id", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_collection_wrapper_is_stepped_through_on_the_way_down()
    {
        // «AggregateFee.Elements.Name»: Elements is ICollection<Elements>, and
        // the localized field is on the item class.
        const string source = """
                public partial class AggregateFee
                {
                    public System.Collections.Generic.ICollection<Elements>? Elements { get; set; }
                }

                public partial class Elements
                {
                    public string? Name { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, _) =
            GeneratedCodeFixer.RetypeLocalizedProperties(source, ["AggregateFee.Elements.Name"]);

        Assert.Single(retyped);
        Assert.Contains("Viu.Emporix.LocalizedString? Name", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_union_property_becomes_raw_json()
    {
        const string source = """
                public partial class AgentResponse
                {
                    public EmporixLlm? LlmConfig { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, _) =
            GeneratedCodeFixer.RetypeUnionProperties(source, ["AgentResponse.LlmConfig"]);

        Assert.Single(retyped);
        Assert.Contains("System.Text.Json.JsonElement? LlmConfig", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_union_retype_stays_inside_its_class()
    {
        // The search service's queries: the first branch of the union is a
        // list, which the pattern did not match, so the search ran on into
        // the next class and retyped SavedQuery.Queries instead.
        const string source = """
                public partial class SearchRequest
                {
                    public System.Collections.Generic.ICollection<QueryNode>? Queries { get; set; }
                }

                public partial class SavedQuery
                {
                    public QueryNode? Queries { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.RetypeUnionProperties(source, ["SearchRequest.Queries"]);

        Assert.Single(retyped);
        Assert.Empty(missed);
        Assert.Contains("public System.Text.Json.JsonElement? Queries", result, StringComparison.Ordinal);
        Assert.Contains("public QueryNode? Queries", result, StringComparison.Ordinal);
    }

    [Fact]
    public void A_union_property_missing_from_its_class_is_reported_not_retyped_elsewhere()
    {
        const string source = """
                public partial class First
                {
                    public string? Other { get; set; }
                }

                public partial class Second
                {
                    public Thing? Value { get; set; }
                }
            """;

        (string result, IReadOnlyList<string> retyped, IReadOnlyList<string> missed) =
            GeneratedCodeFixer.RetypeUnionProperties(source, ["First.Value"]);

        Assert.Empty(retyped);
        Assert.Equal(["First.Value"], missed);
        Assert.Equal(source, result);
    }

    // ---------- Enum serialization ----------

    [Fact]
    public void Enums_are_annotated_for_string_serialization()
    {
        // NSwag annotates a property whose type is an enum but not one that is a
        // collection of enums — it leaves a TODO. Deserialising ["customer"]
        // into ICollection<RequiredScopes> threw and took the whole agent list
        // with it.
        const string source = """
            namespace X
            {
                [System.CodeDom.Compiler.GeneratedCode("NJsonSchema", "14.7.1.0")]
                public enum RequiredScopes
                {
                    Anonymous = 0,
                }
            }
            """;

        (string result, IReadOnlyList<string> annotated) = GeneratedCodeFixer.AnnotateEnums(source);

        Assert.Equal(["RequiredScopes"], annotated);
        Assert.Contains(
            "JsonStringEnumConverter<RequiredScopes>",
            result,
            StringComparison.Ordinal);

        // The attribute has to land above the declaration, not above the
        // [GeneratedCode] attribute that documents where the type came from.
        Assert.True(
            result.IndexOf("GeneratedCode", StringComparison.Ordinal)
            < result.IndexOf("JsonStringEnumConverter", StringComparison.Ordinal));
    }

    [Fact]
    public void An_enum_member_is_named_as_the_specification_declares_it()
    {
        // NSwag records the declared value in [EnumMember] and then renames the
        // member in its own style. JsonStringEnumConverter ignores
        // [EnumMember], so a JSON Patch built from the generated types sent
        // "op":"Add" where RFC-6902 and the specification both say "add".
        const string source = """
            namespace X
            {
                public enum PatchOperationOp
                {
                    [System.Runtime.Serialization.EnumMember(Value = @"add")]
                    Add = 0,

                    [System.Runtime.Serialization.EnumMember(Value = @"replace")]
                    Replace = 1,
                }
            }
            """;

        (string result, IReadOnlyList<string> named) =
            GeneratedCodeFixer.NameEnumMembersOnTheWire(source);

        Assert.Equal(["Add → add", "Replace → replace"], named);
        Assert.Contains(
            "[System.Text.Json.Serialization.JsonStringEnumMemberName(\"add\")]",
            result,
            StringComparison.Ordinal);

        // Above the member, below the value it carries.
        Assert.True(
            result.IndexOf("EnumMember(Value = @\"add\")", StringComparison.Ordinal)
            < result.IndexOf("JsonStringEnumMemberName", StringComparison.Ordinal));
    }

    [Fact]
    public void A_member_that_already_matches_its_declared_value_is_left_alone()
    {
        // 570 of 753 members are in this case. An attribute there would be
        // noise in every diff and would say nothing.
        const string source = """
            namespace X
            {
                public enum ProductType
                {
                    [System.Runtime.Serialization.EnumMember(Value = @"BASIC")]
                    BASIC = 0,
                }
            }
            """;

        (string result, IReadOnlyList<string> named) =
            GeneratedCodeFixer.NameEnumMembersOnTheWire(source);

        Assert.Empty(named);
        Assert.Equal(source, result);
    }

    [Fact]
    public void Naming_enum_members_twice_changes_nothing_the_second_time()
    {
        // The sync runs on a schedule; stacked attributes would not compile.
        const string source = """
            namespace X
            {
                public enum Op
                {
                    [System.Runtime.Serialization.EnumMember(Value = @"/status")]
                    _status = 0,
                }
            }
            """;

        (string once, _) = GeneratedCodeFixer.NameEnumMembersOnTheWire(source);
        (string twice, IReadOnlyList<string> again) =
            GeneratedCodeFixer.NameEnumMembersOnTheWire(once);

        Assert.Equal(once, twice);
        Assert.Empty(again);
    }

    [Fact]
    public void Annotating_enums_twice_changes_nothing_the_second_time()
    {
        // Every repair in this pipeline has to be repeatable: the sync runs on a
        // schedule and stacked attributes would not compile.
        const string source = "    public enum Colour\n    {\n        Red = 0,\n    }\n";

        (string once, _) = GeneratedCodeFixer.AnnotateEnums(source);
        (string twice, IReadOnlyList<string> again) = GeneratedCodeFixer.AnnotateEnums(once);

        Assert.Equal(once, twice);
        Assert.Empty(again);
    }

    [Fact]
    public void The_stale_element_converter_note_is_removed()
    {
        const string source =
            "        // TODO(system.text.json): Add ItemConverterType with enum converter when supported\n"
            + "        public System.Collections.Generic.ICollection<X>? Y { get; set; }\n";

        (string result, _) = GeneratedCodeFixer.AnnotateEnums(source);

        Assert.DoesNotContain("TODO(system.text.json)", result, StringComparison.Ordinal);
        Assert.Contains("ICollection<X>? Y", result, StringComparison.Ordinal);
    }
}
