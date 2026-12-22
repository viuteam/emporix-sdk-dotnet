using System.Text.Json;
using Viu.Emporix.Mixins;

namespace Viu.Emporix.Tests;

/// <summary>
/// Typed access to a tenant's mixins.
/// </summary>
/// <remarks>
/// The descriptor carries a <c>JsonTypeInfo</c> because a generated serializer
/// context has no resolver for an arbitrary runtime type: assigning a POCO to an
/// <c>object?</c> mixin property throws <c>NotSupportedException</c>, and it does
/// so with reflection enabled too. Going through the consumer's own type
/// information is the only path that works, not merely the AOT-safe one.
/// </remarks>
public class MixinRuntimeTests
{
    private static MixinDescriptor<TestDeliveryMixin> Delivery => new()
    {
        Key = "deliveryOptions",
        Entity = "PRODUCT",
        Url = "https://cdn.emporix.io/deliveryOptionsMixIn.v6.json",
        Version = 6,
        TypeInfo = TestMixinContext.Default.TestDeliveryMixin,
        Attributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Packaging"] = "packaging",
            ["Weight"] = "weight",
            ["Note"] = "note",
        },
    };

    [Fact]
    public void A_mixin_is_read_from_the_container()
    {
        JsonElement mixins = JsonSerializer.Deserialize(
            """{"deliveryOptions":{"packaging":"Paper","weight":2.5}}""",
            TestJsonContext.Default.JsonElement);

        TestDeliveryMixin? value = MixinReader.Read(mixins, Delivery);

        Assert.Equal("Paper", value?.Packaging);
        Assert.Equal(2.5, value?.Weight);
    }

    [Fact]
    public void An_absent_mixin_reads_as_null_rather_than_throwing()
    {
        JsonElement mixins = JsonSerializer.Deserialize(
            """{"somethingElse":{}}""", TestJsonContext.Default.JsonElement);

        Assert.Null(MixinReader.Read(mixins, Delivery));
    }

    [Fact]
    public void A_container_that_is_not_an_object_reads_as_null()
    {
        // An entity carrying no mixins at all leaves the property null, and some
        // services have been seen sending an empty string instead of an object.
        Assert.Null(MixinReader.Read(null, Delivery));
        Assert.Null(MixinReader.Read(
            JsonSerializer.Deserialize("\"\"", TestJsonContext.Default.JsonElement), Delivery));
    }

    [Fact]
    public void The_saved_version_is_parsed_from_the_schema_url()
    {
        Dictionary<string, string> metadata = new(StringComparer.Ordinal)
        {
            ["deliveryOptions"] = "https://cdn.emporix.io/deliveryOptionsMixIn.v6.json",
        };

        Assert.Equal(6, MixinReader.SavedVersion(metadata, "deliveryOptions"));
    }

    [Fact]
    public void A_url_without_a_version_marker_yields_no_version()
    {
        Dictionary<string, string> metadata = new(StringComparer.Ordinal)
        {
            ["deliveryOptions"] = "https://cdn.emporix.io/deliveryOptions.json",
        };

        Assert.Null(MixinReader.SavedVersion(metadata, "deliveryOptions"));
        Assert.Null(MixinReader.SavedVersion(metadata, "absentKey"));
        Assert.Null(MixinReader.SavedVersion((IDictionary<string, string>?)null, "deliveryOptions"));
    }

    [Fact]
    public void The_saved_version_is_also_read_from_an_object_typed_metadata_property()
    {
        // Fourteen specifications type metadata.mixins as IDictionary<string,
        // string>; the other hundred-odd type the very same concept as object,
        // which deserializes to a JsonElement. Both must work.
        JsonElement metadata = JsonSerializer.Deserialize(
            """{"deliveryOptions":"https://cdn.emporix.io/deliveryOptionsMixIn.v7.json"}""",
            TestJsonContext.Default.JsonElement);

        Assert.Equal(7, MixinReader.SavedVersion(metadata, "deliveryOptions"));
    }

    [Fact]
    public void The_writer_produces_the_value_and_the_schema_url_separately()
    {
        MixinWriter writer = MixinWriter.Create()
            .Set(Delivery, new TestDeliveryMixin { Packaging = "Paper", Weight = 2.5 });

        Assert.Equal(
            """{"deliveryOptions":{"packaging":"Paper","weight":2.5}}""",
            writer.Values.GetRawText());
        Assert.Equal(
            "https://cdn.emporix.io/deliveryOptionsMixIn.v6.json",
            writer.SchemaUrls["deliveryOptions"]);
    }

    [Fact]
    public void The_writer_omits_null_attributes()
    {
        // A schema declaring additionalProperties:false has no use for an
        // explicit null, and it is payload the tenant did not ask for. The
        // suppression comes from the mixin's own context, which is what the
        // generator emits.
        MixinWriter writer = MixinWriter.Create()
            .Set(Delivery, new TestDeliveryMixin { Packaging = "Paper" });

        Assert.DoesNotContain("null", writer.Values.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_writer_carries_several_mixins_at_once()
    {
        MixinDescriptor<TestLocalizedNote> other = new()
        {
            Key = "banner",
            Entity = "PRODUCT",
            Url = "https://cdn.emporix.io/bannerMixIn.v2.json",
            Version = 2,
            TypeInfo = TestMixinContext.Default.TestLocalizedNote,
            Attributes = new Dictionary<string, string>(StringComparer.Ordinal) { ["En"] = "en" },
        };

        MixinWriter writer = MixinWriter.Create()
            .Set(Delivery, new TestDeliveryMixin { Packaging = "Paper" })
            .Set(other, new TestLocalizedNote { En = "Sale" });

        Assert.Equal(2, writer.SchemaUrls.Count);
        Assert.True(writer.Values.TryGetProperty("banner", out _));
    }

    [Fact]
    public void A_round_trip_through_the_writer_reads_back_typed()
    {
        MixinWriter writer = MixinWriter.Create()
            .Set(Delivery, new TestDeliveryMixin { Packaging = "Plastic", Weight = 1.25 });

        TestDeliveryMixin? read = MixinReader.Read(writer.Values, Delivery);

        Assert.Equal("Plastic", read?.Packaging);
        Assert.Equal(1.25, read?.Weight);
    }

    [Theory]
    [InlineData("https://res.cloudinary.com/saas-ag/raw/upload/schemata2/acme/pageContent_v2.json", 2)]
    [InlineData("https://res.cloudinary.com/saas-ag/raw/upload/v1691386216/schemata2/acme/delivery_options_v13.json", 13)]
    [InlineData("https://cdn.emporix.io/deliveryOptionsMixIn.v6.json", 6)]
    public void The_saved_version_is_read_from_both_spellings_of_the_schema_url(string url, int version)
    {
        // The Schema Service hands out «{id}_v{N}.json»; only «.v{N}.» was
        // recognized, so its URLs read as having no version. The Cloudinary
        // segment «/v1691386216/» is not a schema version and must not win.
        Dictionary<string, string> metadata = new(StringComparer.Ordinal) { ["m"] = url };

        Assert.Equal(version, MixinReader.SavedVersion(metadata, "m"));
    }

    [Fact]
    public void An_undeclared_attribute_survives_a_read_and_a_write()
    {
        // An attribute added to the schema after the types were generated. Read,
        // it lands in AdditionalProperties as a JsonElement; written back, the
        // context has to know JsonElement, as every generated one now does.
        MixinDescriptor<TestOpenMixin> page = OpenMixin(TestOpenMixinContext.Default.TestOpenMixin);
        JsonElement mixins = JsonSerializer.Deserialize(
            """{"pageContent":{"content":{"de":"Alt"},"hours":{"de":"Mo"}}}""",
            TestJsonContext.Default.JsonElement);

        TestOpenMixin value = MixinReader.Read(mixins, page)!;
        value.Content = new Dictionary<string, string?> { ["de"] = "Neu" };

        Assert.Equal(
            """{"pageContent":{"content":{"de":"Neu"},"hours":{"de":"Mo"}}}""",
            MixinWriter.Create().Set(page, value).Values.GetRawText());
    }

    [Fact]
    public void Without_json_element_in_the_context_an_undeclared_attribute_cannot_be_written()
    {
        // Pins why the generator declares JsonElement: the contexts it emitted
        // up to 0.29.0 threw here.
        MixinDescriptor<TestOpenMixin> page = OpenMixin(TestOpenMixinWithoutElementContext.Default.TestOpenMixin);
        JsonElement mixins = JsonSerializer.Deserialize(
            """{"pageContent":{"hours":{"de":"Mo"}}}""", TestJsonContext.Default.JsonElement);

        TestOpenMixin value = MixinReader.Read(mixins, page)!;

        Assert.Throws<NotSupportedException>(() => MixinWriter.Create().Set(page, value));
    }

    private static MixinDescriptor<TestOpenMixin> OpenMixin(System.Text.Json.Serialization.Metadata.JsonTypeInfo<TestOpenMixin> typeInfo) => new()
    {
        Key = "pageContent",
        Entity = "CATEGORY",
        Url = "https://res.cloudinary.com/saas-ag/raw/upload/schemata2/acme/pageContent_v2.json",
        Version = 2,
        TypeInfo = typeInfo,
        Attributes = new Dictionary<string, string>(StringComparer.Ordinal) { ["Content"] = "content" },
    };
}
