using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Viu.Emporix.Tests;

/// <summary>
/// Compiles everything the mixin generator wrote, the registry and the contexts
/// included, together with a typed probe, and runs it.
/// </summary>
/// <remarks>
/// The probe keeps the reflection down to one call with strings, and makes the
/// compiler check the property types.
/// </remarks>
internal static class GeneratedMixins
{
    private const string TestOnly = "Tests are never trimmed or published ahead of time.";

    /// <summary>Compiles the sources with the System.Text.Json source generator.</summary>
    public static Assembly Compile(IEnumerable<string> sources)
    {
        CSharpCompilation compilation = CSharpCompilation.Create(
            "GeneratedMixins",
            sources.Select(source => CSharpSyntaxTree.ParseText(source)),
            MixinGeneratorCompilationTests.ReferenceAssemblies(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create(JsonSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out Compilation complete, out _);

        using MemoryStream image = new();
        Assert.Empty(complete.Emit(image).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        image.Position = 0;

        return Load(image);
    }

    /// <summary>Calls a method of the class <c>Probe</c>.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = TestOnly)]
    public static string Call(Assembly assembly, string method, string argument)
        => (string)assembly.GetType("Probe")!.GetMethod(method)!.Invoke(null, [argument])!;

    public static void AssertSameJson(string expected, string actual)
        => Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            $"Expected {expected}{Environment.NewLine}but got {actual}");

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    private static Assembly Load(Stream image)
        => new AssemblyLoadContext("generated mixins", isCollectible: true).LoadFromStream(image);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = TestOnly)]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = TestOnly)]
    private static ISourceGenerator JsonSourceGenerator()
    {
        string path = typeof(GeneratedMixins).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => string.Equals(a.Key, "JsonSourceGeneratorPath", StringComparison.Ordinal))
            .Value!;

        Type generator = Assembly.LoadFrom(path)
            .GetType("System.Text.Json.SourceGeneration.JsonSourceGenerator", throwOnError: true)!;

        return ((IIncrementalGenerator)Activator.CreateInstance(generator)!).AsSourceGenerator();
    }
}
