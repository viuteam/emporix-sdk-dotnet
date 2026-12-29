using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Viu.Emporix.MixinSync;
using Viu.Emporix.SchemaModels;

namespace Viu.Emporix.Tests;

/// <summary>
/// The mixin generator tool.
/// </summary>
/// <remarks>
/// Tests here cover the pure parts — configuration, the lockfile, the attribute
/// fallback, collision detection. Whether a tenant's Schema Service answers as
/// expected is not testable here and is verified by the smoke test instead.
/// </remarks>
public class MixinSyncTests
{
    [Fact]
    public void A_configuration_file_is_read()
    {
        string path = Path.Combine(Path.GetTempPath(), $"emporix-mixins-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {
              "tenant": "acme",
              "namespace": "Acme.Mixins",
              "out": "src/Acme.Shop/Mixins/Generated",
              "lockFile": "src/Acme.Shop/Mixins/mixins.lock.json"
            }
            """);

        try
        {
            MixinConfig config = MixinConfig.Load(path);

            Assert.Equal("acme", config.Tenant);
            Assert.Equal("Acme.Mixins", config.Namespace);
            Assert.Equal("src/Acme.Shop/Mixins/Generated", config.Out);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_configuration_missing_a_value_is_refused_by_name()
    {
        MixinConfig config = new() { Tenant = "acme", Namespace = "", Out = "out", LockFile = "lock.json" };

        ArgumentException error = Assert.Throws<ArgumentException>(config.Validate);

        Assert.Contains("namespace", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static MixinConfig Config(string? host) => new()
    {
        Tenant = "acme",
        Host = host,
        Namespace = "Acme.Mixins",
        Out = "out",
        LockFile = "lock.json",
    };

    [Fact]
    public void A_configured_host_is_read_from_the_file()
    {
        string path = Path.Combine(Path.GetTempPath(), $"emporix-mixins-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {
              "tenant": "acme",
              "host": "https://api.example.org",
              "namespace": "Acme.Mixins",
              "out": "out",
              "lockFile": "lock.json"
            }
            """);

        try
        {
            Assert.Equal("https://api.example.org", MixinConfig.Load(path).Host);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(null, "https://api.emporix.io")]
    [InlineData("https://api.example.org", "https://api.example.org")]
    public void The_client_uses_the_configured_host_or_the_default(string? configured, string expected)
    {
        MixinConfig config = Config(configured);
        config.Validate();

        EmporixOptions options = config.ToOptions(
            new EmporixServiceCredentials { ClientId = "id", Secret = "secret" });

        Assert.Equal(expected, options.Host);
        Assert.Equal("acme", options.Tenant);
        Assert.Equal("id", options.Credentials.Backend?.ClientId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("api.example.org")]
    [InlineData("/schema")]
    [InlineData("http://api.example.org")]
    public void A_host_that_is_not_an_absolute_https_url_is_refused(string host)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(Config(host).Validate);

        Assert.Contains("\"host\"", error.Message, StringComparison.Ordinal);
        Assert.Contains("absolute https URL", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_configuration_file_names_the_path()
    {
        string path = Path.Combine(Path.GetTempPath(), $"absent-{Guid.NewGuid():N}.json");

        FileNotFoundException error = Assert.Throws<FileNotFoundException>(() => MixinConfig.Load(path));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    private static RawMixin Delivery(int version = 6, string schema = """{"type":"object"}""") => new()
    {
        Key = "deliveryOptions",
        Entity = "PRODUCT",
        Version = version,
        Url = $"https://cdn.emporix.io/deliveryOptionsMixIn.v{version}.json",
        Schema = schema,
    };

    [Fact]
    public void A_lockfile_records_version_url_and_a_content_hash()
    {
        Lockfile recorded = Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch);

        LockEntry entry = recorded.Mixins["deliveryOptions"];
        Assert.Equal(6, entry.Version);
        Assert.Equal("PRODUCT", entry.Entity);
        Assert.Equal(64, entry.Sha256.Length);
    }

    [Fact]
    public void A_raised_version_is_drift()
    {
        Lockfile before = Lockfile.Build([Delivery(6)], DateTimeOffset.UnixEpoch);
        Lockfile after = Lockfile.Build([Delivery(7)], DateTimeOffset.UnixEpoch);

        IReadOnlyList<string> drift = Lockfile.Diff(before, after);

        Assert.Single(drift);
        Assert.Contains("deliveryOptions", drift[0], StringComparison.Ordinal);
        Assert.Contains("6", drift[0], StringComparison.Ordinal);
        Assert.Contains("7", drift[0], StringComparison.Ordinal);
    }

    [Fact]
    public void A_changed_schema_at_the_same_version_is_also_drift()
    {
        // Emporix can change a schema without raising the version, and then the
        // content hash is the only signal there is.
        Lockfile before = Lockfile.Build([Delivery(6, """{"type":"object"}""")], DateTimeOffset.UnixEpoch);
        Lockfile after = Lockfile.Build([Delivery(6, """{"type":"object","title":"x"}""")], DateTimeOffset.UnixEpoch);

        Assert.Single(Lockfile.Diff(before, after));
    }

    [Fact]
    public void An_added_or_removed_mixin_is_drift()
    {
        Lockfile one = Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch);
        Lockfile none = Lockfile.Build([], DateTimeOffset.UnixEpoch);

        Assert.Single(Lockfile.Diff(none, one));
        Assert.Single(Lockfile.Diff(one, none));
    }

    [Fact]
    public void An_identical_lockfile_is_not_drift()
    {
        Lockfile first = Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch);
        Lockfile second = Lockfile.Build([Delivery()], DateTimeOffset.UtcNow);

        // The timestamp differs on purpose: it must not count as drift, or every
        // check would fail.
        Assert.Empty(Lockfile.Diff(first, second));
    }

    [Fact]
    public void A_missing_lockfile_reports_every_mixin_as_drift()
    {
        Lockfile live = Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch);

        Assert.Single(Lockfile.Diff(null, live));
    }

    [Fact]
    public void A_lockfile_round_trips_through_disk()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mixins-{Guid.NewGuid():N}.lock.json");

        try
        {
            Lockfile.Write(path, Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch));

            Assert.Empty(Lockfile.Diff(
                Lockfile.Read(path), Lockfile.Build([Delivery()], DateTimeOffset.UnixEpoch)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Scalar_attributes_convert_to_json_schema_types()
    {
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute { Key = "title", Type = SchemaAttributeType.TEXT },
            new SchemaAttribute { Key = "weight", Type = SchemaAttributeType.DECIMAL },
            new SchemaAttribute { Key = "count", Type = SchemaAttributeType.NUMBER },
            new SchemaAttribute { Key = "active", Type = SchemaAttributeType.BOOLEAN },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement properties = parsed.RootElement.GetProperty("properties");

        Assert.Equal("string", properties.GetProperty("title").GetProperty("type").GetString());
        Assert.Equal("number", properties.GetProperty("weight").GetProperty("type").GetString());
        Assert.Equal("boolean", properties.GetProperty("active").GetProperty("type").GetString());
        Assert.False(parsed.RootElement.GetProperty("additionalProperties").GetBoolean());
    }

    [Fact]
    public void Date_and_time_attributes_carry_a_format()
    {
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute { Key = "from", Type = SchemaAttributeType.DATE },
            new SchemaAttribute { Key = "at", Type = SchemaAttributeType.DATE_TIME },
            new SchemaAttribute { Key = "clock", Type = SchemaAttributeType.TIME },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement properties = parsed.RootElement.GetProperty("properties");

        Assert.Equal("date", properties.GetProperty("from").GetProperty("format").GetString());
        Assert.Equal("date-time", properties.GetProperty("at").GetProperty("format").GetString());
        Assert.Equal("time", properties.GetProperty("clock").GetProperty("format").GetString());
    }

    [Fact]
    public void An_enum_attribute_carries_its_values()
    {
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute
            {
                Key = "packaging",
                Type = SchemaAttributeType.ENUM,
                Values = [new SchemaAttributeValue { Value = "Paper" }, new SchemaAttributeValue { Value = "Plastic" }],
            },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement values = parsed.RootElement
            .GetProperty("properties").GetProperty("packaging").GetProperty("enum");

        Assert.Equal(["Paper", "Plastic"], values.EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public void An_enum_without_values_stays_a_plain_string()
    {
        // An empty enum would generate an unusable type.
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute { Key = "packaging", Type = SchemaAttributeType.ENUM },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement property = parsed.RootElement.GetProperty("properties").GetProperty("packaging");

        Assert.Equal("string", property.GetProperty("type").GetString());
        Assert.False(property.TryGetProperty("enum", out _));
    }

    [Fact]
    public void An_array_of_enums_keeps_its_element_values()
    {
        // ArrayType carries its own type and values, so this need not degrade to
        // an array of strings.
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute
            {
                Key = "sizes",
                Type = SchemaAttributeType.ARRAY,
                ArrayType = new ArrayType
                {
                    Type = SchemaAttributeType.ENUM,
                    Values = [new SchemaAttributeValue { Value = "S" }, new SchemaAttributeValue { Value = "M" }],
                },
            },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement items = parsed.RootElement
            .GetProperty("properties").GetProperty("sizes").GetProperty("items");

        Assert.Equal(["S", "M"], items.GetProperty("enum").EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public void A_localized_attribute_becomes_a_map_of_languages()
    {
        // What makes MixinQuery.WhereLocalized's path valid: the value is keyed
        // by language rather than being the scalar the type names.
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute
            {
                Key = "title",
                Type = SchemaAttributeType.TEXT,
                Metadata = new SchemaAttributeMetadata { Localized = true },
            },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);
        JsonElement property = parsed.RootElement.GetProperty("properties").GetProperty("title");

        Assert.Equal("object", property.GetProperty("type").GetString());
        Assert.Equal("string", property.GetProperty("additionalProperties").GetProperty("type").GetString());
    }

    [Fact]
    public void A_nested_object_attribute_recurses()
    {
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute
            {
                Key = "note",
                Type = SchemaAttributeType.OBJECT,
                Attributes = [new SchemaAttribute { Key = "en", Type = SchemaAttributeType.TEXT }],
            },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);

        Assert.Equal("string", parsed.RootElement
            .GetProperty("properties").GetProperty("note")
            .GetProperty("properties").GetProperty("en")
            .GetProperty("type").GetString());
    }

    [Fact]
    public void A_required_attribute_is_listed_as_required()
    {
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute
            {
                Key = "title",
                Type = SchemaAttributeType.TEXT,
                Metadata = new SchemaAttributeMetadata { Required = true },
            },
            new SchemaAttribute { Key = "subtitle", Type = SchemaAttributeType.TEXT },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);

        Assert.Equal(["title"], parsed.RootElement.GetProperty("required")
            .EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public void A_reference_attribute_becomes_a_string()
    {
        // A reference is an id, and the tool has nothing to resolve it against.
        string schema = AttributeSchema.FromAttributes([
            new SchemaAttribute { Key = "parent", Type = SchemaAttributeType.REFERENCE },
        ]);

        using JsonDocument parsed = JsonDocument.Parse(schema);

        Assert.Equal("string", parsed.RootElement
            .GetProperty("properties").GetProperty("parent").GetProperty("type").GetString());
    }

    [Fact]
    public void Every_attribute_type_produces_something_parseable()
    {
        // The guard against a new enum value arriving unhandled: eleven values
        // exist today, all must convert into a schema NJsonSchema can read.
        foreach (SchemaAttributeType type in Enum.GetValues<SchemaAttributeType>())
        {
            string schema = AttributeSchema.FromAttributes([
                new SchemaAttribute { Key = "field", Type = type },
            ]);

            using JsonDocument parsed = JsonDocument.Parse(schema);
            Assert.True(
                parsed.RootElement.GetProperty("properties").TryGetProperty("field", out _),
                $"{type} produced no property");
        }
    }

    [Fact]
    public async Task The_schema_listing_sends_paging_parameters()
    {
        // specs/schema.yml declares trait_paged_pageNumber, trait_paged_pageSize,
        // trait_sort and trait_q_param on GET-schema-retrieve-schemas. The facade
        // sent none of them, so a tenant with more schemas than one page reported
        // a partial list with nothing to signal it — and the generator would then
        // have emitted too few mixins in silence.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        IOptions<EmporixOptions> options = Options.Create(new EmporixOptions { Tenant = "acme" });
        SchemaService schemas = new(new EmporixHttpClient(new HttpClient(handler), options), options);

        await schemas.ListAsync(pageNumber: 3, pageSize: 200);

        string query = handler.RequestUris[0].PathAndQuery;
        Assert.Contains("pageNumber=3", query, StringComparison.Ordinal);
        Assert.Contains("pageSize=200", query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_schema_of_a_custom_entity_type_does_not_break_the_listing()
    {
        // Custom entities have schemas too, assigned to their own type id. With
        // SchemaType a closed enum the whole page failed to parse, so pull and
        // check stopped on any tenant that used custom entities.
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, """
            [
              {"id":"note","types":["DOCUMENT"],"metadata":{"version":1,"url":"https://cdn/note_v1.json"}},
              {"id":"delivery","types":["PRODUCT"],"metadata":{"version":6,"url":"https://cdn/delivery_v6.json"}}
            ]
            """);
        IOptions<EmporixOptions> options = Options.Create(new EmporixOptions { Tenant = "acme" });
        SchemaService schemas = new(new EmporixHttpClient(new HttpClient(handler), options), options);

        PaginatedItems<SchemaResponse> page = await schemas.ListAsync();

        Assert.Equal(["DOCUMENT", "PRODUCT"], page.Items.SelectMany(schema => schema.Types!).ToArray());
    }

    [Fact]
    public async Task A_custom_entity_type_becomes_a_raw_mixin_like_a_predefined_one()
    {
        // Custom instances carry mixins as well, so their schemas are not skipped.
        SchemaResponse schema = new()
        {
            Id = "note",
            Types = ["DOCUMENT", ""],
            Metadata = new SchemaMetadata { Version = 1, Url = "https://cdn/note_v1.json" },
        };

        IReadOnlyList<RawMixin> mixins = await SchemaSource.ToRawMixins(
            [schema], _ => Task.FromResult<string?>("""{"type":"object"}"""));

        Assert.Equal("DOCUMENT", Assert.Single(mixins).Entity);
    }

    [Fact]
    public async Task The_schema_listing_passes_a_q_filter_when_given_one()
    {
        StubHttpMessageHandler handler = new(HttpStatusCode.OK, "[]");
        IOptions<EmporixOptions> options = Options.Create(new EmporixOptions { Tenant = "acme" });
        SchemaService schemas = new(new EmporixHttpClient(new HttpClient(handler), options), options);

        await schemas.ListAsync("types:PRODUCT");

        Assert.Contains("q=types", handler.RequestUris[0].PathAndQuery, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_schema_becomes_one_raw_mixin_per_entity_type()
    {
        // One schema assigned to PRODUCT and CATEGORY is two descriptors, as in
        // the Node SDK: the entity is part of a mixin's identity for the caller.
        SchemaResponse schema = new()
        {
            Id = "deliveryOptions",
            Types = ["PRODUCT", "CATEGORY"],
            Metadata = new SchemaMetadata { Version = 6, Url = "https://cdn/d.v6.json" },
        };

        IReadOnlyList<RawMixin> mixins = await SchemaSource.ToRawMixins(
            [schema], _ => Task.FromResult<string?>("""{"type":"object"}"""));

        Assert.Equal(2, mixins.Count);
        Assert.Equal(["CATEGORY", "PRODUCT"], mixins.Select(m => m.Entity).Order().ToArray());
        Assert.All(mixins, m => Assert.Equal(6, m.Version));
    }

    [Fact]
    public async Task A_schema_without_an_id_version_or_url_is_skipped()
    {
        SchemaResponse[] unusable =
        [
            new() { Id = null, Types = ["PRODUCT"], Metadata = new SchemaMetadata { Version = 1, Url = "u" } },
            new() { Id = "a", Types = ["PRODUCT"], Metadata = new SchemaMetadata { Version = null, Url = "u" } },
            new() { Id = "b", Types = ["PRODUCT"], Metadata = new SchemaMetadata { Version = 1, Url = null } },
        ];

        Assert.Empty(await SchemaSource.ToRawMixins(unusable, _ => Task.FromResult<string?>("{}")));
    }

    [Fact]
    public async Task A_schema_whose_url_cannot_be_fetched_falls_back_to_its_attributes()
    {
        SchemaResponse schema = new()
        {
            Id = "deliveryOptions",
            Types = ["PRODUCT"],
            Metadata = new SchemaMetadata { Version = 6, Url = "https://cdn/gone.v6.json" },
            Attributes = [new SchemaAttribute { Key = "packaging", Type = SchemaAttributeType.TEXT }],
        };

        IReadOnlyList<RawMixin> mixins = await SchemaSource.ToRawMixins(
            [schema], _ => Task.FromResult<string?>(null));

        Assert.Single(mixins);
        Assert.Contains("packaging", mixins[0].Schema, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_schema_assigned_to_no_entity_type_yields_nothing()
    {
        SchemaResponse schema = new()
        {
            Id = "orphan",
            Types = [],
            Metadata = new SchemaMetadata { Version = 1, Url = "https://cdn/o.v1.json" },
        };

        Assert.Empty(await SchemaSource.ToRawMixins([schema], _ => Task.FromResult<string?>("{}")));
    }

    [Fact]
    public void Each_mixin_gets_its_own_namespace_and_context()
    {
        // Two mixins both declaring «note» would otherwise emit two Note classes
        // into one namespace, which is CS0101.
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "delivery", Entity = "PRODUCT", Version = 6, Url = "https://cdn/d.v6.json",
                Schema = """{"type":"object","properties":{"note":{"type":"object","properties":{"en":{"type":"string"}}}}}""" },
            new RawMixin { Key = "warranty", Entity = "PRODUCT", Version = 2, Url = "https://cdn/w.v2.json",
                Schema = """{"type":"object","properties":{"note":{"type":"object","properties":{"en":{"type":"string"}}}}}""" },
        ], "Acme.Mixins");

        Assert.Contains("namespace Acme.Mixins.Delivery", files["Delivery.g.cs"], StringComparison.Ordinal);
        Assert.Contains("namespace Acme.Mixins.Warranty", files["Warranty.g.cs"], StringComparison.Ordinal);

        // The context sits in its own file: it is the one part that needs the
        // System.Text.Json generator to have run, so separating it lets the
        // compilation test check the types on their own.
        Assert.Contains("DeliveryContext", files["Delivery.Context.g.cs"], StringComparison.Ordinal);
        Assert.Contains("WarrantyContext", files["Warranty.Context.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void The_registry_binds_every_mixin_to_a_descriptor()
    {
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "delivery", Entity = "PRODUCT", Version = 6, Url = "https://cdn/d.v6.json",
                Schema = """{"type":"object","properties":{"packaging":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        string registry = files["Registry.g.cs"];

        Assert.Contains("MixinDescriptor<", registry, StringComparison.Ordinal);
        Assert.Contains("\"delivery\"", registry, StringComparison.Ordinal);
        Assert.Contains("\"PRODUCT\"", registry, StringComparison.Ordinal);
        Assert.Contains("Version = 6", registry, StringComparison.Ordinal);
        Assert.Contains("[\"Packaging\"] = \"packaging\"", registry, StringComparison.Ordinal);
    }

    [Fact]
    public void A_mixin_with_only_a_language_map_lists_it_as_an_attribute()
    {
        // IDictionary<string, string> contains a space, which the parser read as
        // the end of the type. The table came out empty and WhereLocalized threw
        // for the one attribute shape it exists for.
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "texts", Entity = "PRODUCT", Version = 1, Url = "https://example.org/t.v1.json",
                Schema = """{"type":"object","properties":{"content":{"type":"object","additionalProperties":{"type":"string"}}}}""" },
        ], "Acme.Mixins");

        Assert.Contains("[\"Content\"] = \"content\"", files["Registry.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void Two_attributes_normalising_to_one_name_are_refused_by_name()
    {
        // NJsonSchema appends no disambiguating suffix, so both emit XCustom and
        // the consumer receives code that does not compile, with a diagnostic
        // naming nothing about Emporix.
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Generator.Generate(
        [
            new RawMixin { Key = "attrs", Entity = "PRODUCT", Version = 1, Url = "https://cdn/a.v1.json",
                Schema = """{"type":"object","properties":{"x-custom":{"type":"string"},"xCustom":{"type":"string"}}}""" },
        ], "Acme.Mixins"));

        Assert.Contains("x-custom", error.Message, StringComparison.Ordinal);
        Assert.Contains("xCustom", error.Message, StringComparison.Ordinal);
        Assert.Contains("attrs", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_that_is_not_an_identifier_still_produces_a_valid_type()
    {
        // Emporix schema ids can be object ids, which cannot start a C# name.
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "68e27d7a68ce91215abc0f23", Entity = "PRODUCT", Version = 1, Url = "https://cdn/x.v1.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        // One type file plus one context file plus the registry.
        Assert.Equal(3, files.Count);
        Assert.Contains("\"68e27d7a68ce91215abc0f23\"", files["Registry.g.cs"], StringComparison.Ordinal);
        Assert.Contains("class Mixin68", files["Mixin68e27d7a68ce91215abc0f23.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_contexts_skip_null_attributes()
    {
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "delivery", Entity = "PRODUCT", Version = 6, Url = "https://cdn/d.v6.json",
                Schema = """{"type":"object","properties":{"packaging":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        Assert.Contains("WhenWritingNull", files["Delivery.Context.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void A_mixin_on_two_entities_emits_one_type_and_two_descriptors()
    {
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "shared", Entity = "PRODUCT", Version = 3, Url = "https://cdn/s.v3.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
            new RawMixin { Key = "shared", Entity = "CATEGORY", Version = 3, Url = "https://cdn/s.v3.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        // One type file and one context file for the shared schema, plus the
        // registry — the entity is not part of the generated shape.
        Assert.Equal(3, files.Count);
        Assert.Contains("Shared =", files["Registry.g.cs"], StringComparison.Ordinal);
        Assert.Contains("SharedOnCategory =", files["Registry.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void An_entity_name_with_an_underscore_becomes_one_pascal_case_member()
    {
        // Predefined entity types are SCREAMING_SNAKE. Reusing the schema-key
        // conversion here produced SharedOnCUSTOMERADDRESS, because that one
        // preserves interior capitals so deliveryOptions stays DeliveryOptions.
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "shared", Entity = "CUSTOMER_ADDRESS", Version = 1, Url = "https://cdn/s.v1.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        Assert.Contains("SharedOnCustomerAddress =", files["Registry.g.cs"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("DOCUMENT", "SharedOnDocument =")]
    [InlineData("approval-request", "SharedOnApprovalRequest =")]
    [InlineData("2fa.device", "SharedOnEntity2faDevice =")]
    public void A_custom_entity_type_id_becomes_a_valid_member_name(string entity, string member)
    {
        // Custom entity type ids are the tenant's choice. Split on underscores
        // only, «approval-request» became «SharedOnApproval-request», which does
        // not compile; a leading digit cannot start a member either.
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "shared", Entity = "PRODUCT", Version = 1, Url = "https://cdn/s_v1.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
            new RawMixin { Key = "shared", Entity = entity, Version = 1, Url = "https://cdn/s_v1.json",
                Schema = """{"type":"object","properties":{"a":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        Assert.Contains(member, files["Registry.g.cs"], StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_contexts_declare_json_element_for_undeclared_attributes()
    {
        IReadOnlyDictionary<string, string> files = Generator.Generate(
        [
            new RawMixin { Key = "delivery", Entity = "PRODUCT", Version = 6, Url = "https://cdn/d.v6.json",
                Schema = """{"type":"object","properties":{"packaging":{"type":"string"}}}""" },
        ], "Acme.Mixins");

        Assert.Contains(
            "JsonSerializable(typeof(System.Text.Json.JsonElement))",
            files["Delivery.Context.g.cs"],
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_configuration_without_mixins_selects_every_mixin()
    {
        RawMixin[] all = [Raw("a"), Raw("b")];

        IReadOnlyList<RawMixin> selected = Config(host: null).Select(all, out IReadOnlyList<string> missing);

        Assert.Equal(["a", "b"], selected.Select(m => m.Key).ToArray());
        Assert.Empty(missing);
    }

    [Fact]
    public void A_configuration_with_mixins_selects_those_and_names_the_ones_the_tenant_lacks()
    {
        MixinConfig config = Config(host: null);
        config.Mixins = ["b", "typo"];

        IReadOnlyList<RawMixin> selected = config.Select([Raw("a"), Raw("b"), Raw("b", "CATEGORY")], out IReadOnlyList<string> missing);

        Assert.Equal(["PRODUCT", "CATEGORY"], selected.Select(m => m.Entity).ToArray());
        Assert.All(selected, m => Assert.Equal("b", m.Key));
        Assert.Equal(["typo"], missing);
    }

    [Fact]
    public void An_empty_mixin_list_or_key_is_refused_by_name()
    {
        // An empty list would pull and lock nothing without a word.
        string[][] refused = [[], ["a", " "]];

        Assert.All(refused, keys =>
        {
            MixinConfig config = Config(host: null);
            config.Mixins = keys;

            ArgumentException error = Assert.Throws<ArgumentException>(config.Validate);

            Assert.Contains("mixins", error.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void The_mixin_list_is_read_from_the_configuration_file()
    {
        string path = Path.Combine(Path.GetTempPath(), $"emporix-mixins-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            {
              "tenant": "acme",
              "namespace": "Acme.Mixins",
              "out": "out",
              "lockFile": "mixins.lock.json",
              "mixins": ["pageContent"]
            }
            """);

        try
        {
            Assert.Equal(["pageContent"], MixinConfig.Load(path).Mixins);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(""", "enforceRequired": true""", true)]
    public void Required_attributes_are_enforced_only_when_the_configuration_says_so(string setting, bool expected)
    {
        string path = Path.Combine(Path.GetTempPath(), $"emporix-mixins-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, $$"""{"tenant":"acme","namespace":"Acme.Mixins","out":"out","lockFile":"lock.json"{{setting}} }""");

        try
        {
            Assert.Equal(expected, MixinConfig.Load(path).EnforceRequired);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static RawMixin Raw(string key, string entity = "PRODUCT") => new()
    {
        Key = key,
        Entity = entity,
        Version = 1,
        Url = $"https://cdn/{key}_v1.json",
        Schema = """{"type":"object"}""",
    };
}
