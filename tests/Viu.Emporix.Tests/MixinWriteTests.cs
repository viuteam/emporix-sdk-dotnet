using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Viu.Emporix.Tests;

/// <summary>
/// Every model whose <c>mixins</c> is typed <c>object</c> can be written with
/// the raw JSON a caller has.
/// </summary>
/// <remarks>
/// NSwag types a free-form <c>mixins</c> as <c>object</c>, so the serializer
/// looks up the value's runtime type in the service's context. A context without
/// <see cref="JsonElement"/> threw <c>NotSupportedException</c> before the
/// request left, for every service but the few that happened to register it:
/// <c>MixinWriter.Values</c> could be read back but never sent. The tests walk
/// the assembly rather than a list, so a context added later is covered too.
/// That reflection trips the trimming analysers, which run on this project as
/// well; the package stays reflection-free (ADR-0004), and a test is never
/// trimmed.
/// </remarks>
[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = NeverTrimmed)]
[UnconditionalSuppressMessage("Trimming", "IL2067", Justification = NeverTrimmed)]
[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = NeverTrimmed)]
[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = NeverTrimmed)]
public class MixinWriteTests
{
    private const string NeverTrimmed = "A test assembly is never trimmed.";

    private const string Mixins = """{"deliveryOptions":{"title":[{"language":"de","value":"Papier"}]}}""";

    public static TheoryData<string> Contexts()
    {
        TheoryData<string> data = [];
        foreach (Type context in ContextTypes())
        {
            data.Add(context.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Contexts))]
    public void Every_model_with_object_mixins_writes_a_json_element(string context)
    {
        foreach ((Type model, JsonTypeInfo typeInfo) in ModelsWithObjectMixins(Default(context)))
        {
            Assert.Equal(Mixins, WrittenMixins(model, typeInfo, Parse(Mixins)));
        }
    }

    [Theory]
    [MemberData(nameof(Contexts))]
    public void Every_model_with_object_mixins_writes_a_json_object(string context)
    {
        foreach ((Type model, JsonTypeInfo typeInfo) in ModelsWithObjectMixins(Default(context)))
        {
            Assert.Equal(Mixins, WrittenMixins(model, typeInfo, JsonNode.Parse(Mixins)!.AsObject()));
        }
    }

    // Extension data holds what the model does not declare, as JsonElement
    // values in an object-typed dictionary, so it threw on write the same way.
    [Fact]
    public void A_model_read_from_emporix_is_written_back_with_its_unknown_fields()
    {
        const string read = """{"id":"cat1","futureField":{"nested":[1,2]}}""";

        Viu.Emporix.CategoryModels.Category category =
            JsonSerializer.Deserialize(read, CategoryJsonContext.Default.Category)!;
        using JsonDocument written = JsonDocument.Parse(
            JsonSerializer.Serialize(category, CategoryJsonContext.Default.Category));

        Assert.Equal("""{"nested":[1,2]}""", written.RootElement.GetProperty("futureField").GetRawText());
    }

    // Guards the walk itself: a reflection filter that matched nothing would
    // pass every theory above without testing anything.
    [Fact]
    public void The_walk_reaches_the_models_that_carry_mixins()
    {
        HashSet<Type> reached = ContextTypes()
            .SelectMany(context => ModelsWithObjectMixins(Default(context.Name)))
            .Select(model => model.Model)
            .ToHashSet();

        Assert.Contains(typeof(Viu.Emporix.CategoryModels.CategoryPartialUpdateRequest), reached);
        Assert.Contains(typeof(Viu.Emporix.ProductModels.BasicProductCreation), reached);
        Assert.Contains(typeof(Viu.Emporix.CustomerManagementModels.LegalEntityUpdate), reached);
        Assert.True(reached.Count > 50, $"Only {reached.Count} models reached.");
    }

    private static IEnumerable<Type> ContextTypes()
        => typeof(EmporixClient).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(JsonSerializerContext)) && !type.IsAbstract)
            .OrderBy(type => type.Name, StringComparer.Ordinal);

    private static JsonSerializerContext Default(string name)
    {
        Type type = ContextTypes().Single(context => context.Name == name);

        return (JsonSerializerContext)type.GetProperty("Default", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
    }

    // The source generator emits one JsonTypeInfo property per type it reaches,
    // nested ones included, so this sees every model a facade can write.
    private static IEnumerable<(Type Model, JsonTypeInfo TypeInfo)> ModelsWithObjectMixins(JsonSerializerContext context)
    {
        foreach (PropertyInfo property in context.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetValue(context) is not JsonTypeInfo { Type: { IsClass: true, IsAbstract: false } model } typeInfo
                || model.GetConstructor(Type.EmptyTypes) is null
                || model.GetProperty("Mixins")?.PropertyType != typeof(object))
            {
                continue;
            }

            yield return (model, typeInfo);
        }
    }

    private static string WrittenMixins(Type model, JsonTypeInfo typeInfo, object mixins)
    {
        object instance = Activator.CreateInstance(model)!;
        model.GetProperty("Mixins")!.SetValue(instance, mixins);

        using JsonDocument written = JsonDocument.Parse(JsonSerializer.Serialize(instance, typeInfo));

        return written.RootElement.GetProperty("mixins").GetRawText();
    }

    private static JsonElement Parse(string json) => JsonSerializer.Deserialize(json, TestJsonContext.Default.JsonElement);
}
