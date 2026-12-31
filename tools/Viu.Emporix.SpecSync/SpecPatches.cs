using System.Text.RegularExpressions;

namespace Viu.Emporix.SpecSync;

/// <summary>A single, self-contained repair applied to one specification.</summary>
/// <param name="Reason">
/// What is wrong upstream and what the corrected form should be. Appears in the
/// sync log and in the review of the resulting change.
/// </param>
/// <param name="Apply">
/// Returns the repaired text, or <see langword="null"/> when there is nothing to
/// do — because the defect is absent or already fixed.
/// </param>
internal sealed record SpecPatch(string Reason, Func<string, string?> Apply);

/// <summary>The outcome of all repairs on one specification.</summary>
/// <param name="Yaml">The repaired text.</param>
/// <param name="Applied">Reasons of the repairs that changed something.</param>
/// <param name="Stale">Repairs that changed nothing — candidates for removal.</param>
internal sealed record PatchOutcome(string Yaml, IReadOnlyList<string> Applied, IReadOnlyList<SpecPatch> Stale);

/// <summary>
/// Repairs for known defects in the Emporix specifications.
/// </summary>
/// <remarks>
/// <para>
/// The specifications are vendored verbatim. Occasionally one carries a defect
/// that breaks generation outright, or describes an operation in a way that
/// makes it uncallable. Waiting for a fix from Emporix would mean generating no
/// types at all, so such spots are repaired before the file is written and
/// hashed. The vendored specification is therefore already correct, and the
/// digest stays stable across runs.
/// </para>
/// <para>
/// Every repair is idempotent. One that no longer changes anything is reported
/// as stale: either Emporix fixed the defect, or the surrounding text moved.
/// Both are worth noticing — a dead repair is dead weight, and one that applies
/// only partly would be dangerous.
/// </para>
/// <para>
/// Staleness is decided by a sync run, which applies the repairs to the
/// <em>freshly downloaded</em> text. Inspecting the vendored file does not help:
/// it is already repaired and looks clean either way.
/// </para>
/// </remarks>
internal static partial class SpecPatches
{
    /// <summary>
    /// Repairs applied to every specification.
    /// </summary>
    /// <remarks>
    /// For defects that can occur anywhere and are not tied to a specific service.
    /// </remarks>
    public static IReadOnlyList<SpecPatch> Global { get; } =
    [
        new SpecPatch(
            "YAML does not tolerate a whitespace-only line immediately after a block is "
            + "opened (»description: |«): the parser reports «found extra spaces in first "
            + "line» and gives up. Such lines become truly empty. To YAML that is "
            + "equivalent — a line of nothing but spaces already counts as blank. There "
            + "are 175 such spots across 25 specifications; only a few sit at the critical "
            + "position today, the rest would get there with the next upstream reshuffle.",
            yaml =>
            {
                string next = WhitespaceOnlyLine().Replace(yaml, string.Empty);
                return next == yaml ? null : next;
            }),

        new SpecPatch(
            "YAML has escapes JSON does not know: \\_ is a non-breaking space, \\L a line "
            + "separator. NSwag converts the description to JSON and fails on them with "
            + "«Bad JSON escape sequence». Both are replaced by the character they mean. "
            + "Only these two — \\d, \\s, \\S and \\w appear in the specifications as "
            + "regular expressions and must not be touched.",
            yaml =>
            {
                string next = yaml
                    .Replace(@"\_", " ", StringComparison.Ordinal)
                    .Replace(@"\L", string.Empty, StringComparison.Ordinal);

                return next == yaml ? null : next;
            }),
    ];

    /// <summary>Repairs by specification name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<SpecPatch>> ByService { get; } =
        new Dictionary<string, IReadOnlyList<SpecPatch>>(StringComparer.Ordinal)
        {
            ["ai-service"] =
            [
                DropDiscriminators(
                    "RagEmporixEmbeddingConfigRequest, RagEmporixEmbeddingConfigResponse, "
                    + "LlmConfigRequest, LlmConfigResponse, AgentTrigger and ChatArtifact"),
            ],
            ["category"] =
            [
                new SpecPatch(
                    "upstream: the element schema of CategoryBulkPatchRequest is written "
                    + "inline with no title, so the generator has no name for it and emits "
                    + "Anonymous. A title names it CategoryBulkPatch.",
                    Title(
                        "categoryBulkPatch",
                        "    CategoryBulkPatchRequest:\n      type: array\n      description: Partial updates for existing categories. The maximum batch size is 200.\n      maxItems: 200\n      items:\n        type: object\n",
                        "    CategoryBulkPatchRequest:\n      type: array\n      description: Partial updates for existing categories. The maximum batch size is 200.\n      maxItems: 200\n      items:\n        type: object\n        title: categoryBulkPatch\n")),

                new SpecPatch(
                    "upstream: the element schema of CategoryBulkItemList is written "
                    + "inline with no title, so the generator has no name for it and emits "
                    + "Anonymous2. A title names it CategoryBulkResult.",
                    Title(
                        "categoryBulkResult",
                        "    CategoryBulkItemList:\n      type: array\n      description: One result for each item in the request, in request order.\n      items:\n        type: object\n",
                        "    CategoryBulkItemList:\n      type: array\n      description: One result for each item in the request, in request order.\n      items:\n        type: object\n        title: categoryBulkResult\n")),
            ],
            ["media"] =
            [
                new SpecPatch(
                    "upstream: the element schema of AssetBulkPatchRequest is written "
                    + "inline with no title, so the generator has no name for it and emits "
                    + "Anonymous. A title names it AssetBulkPatch.",
                    Title(
                        "assetBulkPatch",
                        "    AssetBulkPatchRequest:\n      type: array\n      maxItems: 200\n      description: Assets to patch. The maximum batch size is 200.\n      items:\n        type: object\n",
                        "    AssetBulkPatchRequest:\n      type: array\n      maxItems: 200\n      description: Assets to patch. The maximum batch size is 200.\n      items:\n        type: object\n        title: assetBulkPatch\n")),

                new SpecPatch(
                    "upstream: the element schema of AssetBulkItemList is written "
                    + "inline with no title, so the generator has no name for it and emits "
                    + "Anonymous2. A title names it AssetBulkResult.",
                    Title(
                        "assetBulkResult",
                        "    AssetBulkItemList:\n      type: array\n      description: One result for each item in the request, in request order.\n      items:\n        type: object\n",
                        "    AssetBulkItemList:\n      type: array\n      description: One result for each item in the request, in request order.\n      items:\n        type: object\n        title: assetBulkResult\n")),
            ],
            // Same defect in both customer specifications, so one reason for both.
            ["customer"] = [PreferredSiteDefault()],
            ["customer-service"] = [PreferredSiteDefault()],
            ["schema"] =
            [
                new SpecPatch(
                    "upstream: SchemaType is described as «one of the predefined values or any "
                    + "custom schema type id» but declared as a closed enum. A tenant with custom "
                    + "entities gets their ids back in types, for example DOCUMENT, and the whole "
                    + "page of GET /schemas failed to parse: emporix-mixins pull stopped on the "
                    + "first such schema. Without the enum SchemaType is a plain string, as the "
                    + "description says.",
                    yaml =>
                    {
                        string next = SchemaTypeEnum().Replace(yaml, "${head}");
                        return next == yaml ? null : next;
                    }),
            ],
            ["webhook"] = [DropDiscriminators("WebhookConfigUpdate and WebhookConfigCreation")],
        };

    /// <summary>
    /// Applies every repair for <paramref name="serviceName"/> in order.
    /// </summary>
    /// <remarks>
    /// The repairs are independent of one another. One that changes nothing is
    /// reported rather than fatal — an obsolete repair should not block a sync.
    /// </remarks>
    public static PatchOutcome Apply(string serviceName, string yaml)
    {
        List<string> applied = [];
        List<SpecPatch> stale = [];
        string current = yaml;

        // The global ones first, then those for this service. A global repair
        // that finds nothing here is normal — most specifications do not carry
        // the respective defect — and is therefore not reported as stale.
        foreach (SpecPatch patch in Global)
        {
            string? next = patch.Apply(current);

            if (next is not null && !string.Equals(next, current, StringComparison.Ordinal))
            {
                current = next;
                applied.Add(patch.Reason);
            }
        }

        if (!ByService.TryGetValue(serviceName, out IReadOnlyList<SpecPatch>? patches))
        {
            return new PatchOutcome(current, applied, stale);
        }

        foreach (SpecPatch patch in patches)
        {
            string? next = patch.Apply(current);

            if (next is not null && !string.Equals(next, current, StringComparison.Ordinal))
            {
                current = next;
                applied.Add(patch.Reason);
            }
            else
            {
                stale.Add(patch);
            }
        }

        return new PatchOutcome(current, applied, stale);
    }

    /// <summary>A line consisting purely of whitespace.</summary>
    [GeneratedRegex(@"^[ \t]+$", RegexOptions.Multiline)]
    private static partial Regex WhitespaceOnlyLine();

    /// <summary>
    /// Names an anonymous schema by inserting a <c>title</c>, exactly once.
    /// </summary>
    /// <remarks>
    /// <para>
    /// NSwag names a generated class after the schema's key under
    /// <c>components/schemas</c>, or after its <c>title</c> when it has no key.
    /// A schema with neither — one written inline under <c>items</c>, under
    /// <c>additionalProperties</c>, or as the object member of an
    /// <c>allOf</c> — becomes <c>Anonymous</c>, <c>Anonymous2</c> and so on,
    /// numbered in the order the generator happens to walk them.
    /// </para>
    /// <para>
    /// Four rules, each established by generating and looking rather than by
    /// reading NSwag's source:
    /// </para>
    /// <list type="number">
    /// <item>Directly on an inline object schema a <c>title</c> simply works.</item>
    /// <item>A schema that already has a key under <c>components/schemas</c>
    /// ignores its <c>title</c> — the key wins.</item>
    /// <item>For an <c>allOf</c> it depends on whether the composing schema is
    /// named. Unnamed, as in a response body, the merged result is what needs
    /// the title. Named, the key claims that name and the inline member becomes
    /// a separate base class, so the title belongs on the member. Getting this
    /// backwards leaves the type anonymous with no error.</item>
    /// <item>Two schemas in one document that share a title collide, and one of
    /// them stays anonymous after all. Titles are unique per specification.</item>
    /// <item>An inline schema under the <c>items</c> of an object's property is
    /// not anonymous: it is named after the property, and a <c>title</c> there
    /// changes nothing. <c>CustomInstanceRestriction.anyOf</c> in IAM became a
    /// class called <c>AnyOf</c> with and without one, so renaming such a type
    /// is not a job for this helper.</item>
    /// </list>
    /// <para>
    /// <para>
    /// <b>Refuses an ambiguous anchor.</b> Unlike <see cref="ReplaceAll"/> this
    /// returns <see langword="null"/> when the anchor occurs more than once, so
    /// the run reports the patch as stale rather than titling a schema nobody
    /// meant. That matters more here than anywhere else in this file: two
    /// wrongly swapped titles both compile and both pass every test.
    /// </para>
    /// </remarks>
    private static Func<string, string?> Title(string name, string find, string replace)
        => yaml =>
        {
            int first = yaml.IndexOf(find, StringComparison.Ordinal);

            if (first < 0 || yaml.IndexOf(find, first + 1, StringComparison.Ordinal) >= 0)
            {
                return null;
            }

            return yaml.Replace(find, replace, StringComparison.Ordinal);
        };

    /// <summary>Replaces every occurrence; <see langword="null"/> when there is none.</summary>
    private static SpecPatch PreferredSiteDefault()
        => new(
            "upstream: preferredSite declares default main, which the generator turns "
            + "into an initializer, so every signup, create, replace and update body "
            + "sends preferredSite main whether the caller set it or not. Since "
            + "customerAccountScope SITE, a customer whose owning site is not main "
            + "gets 400 for any preferredSite other than its siteCode. Without the "
            + "default the property stays null, is not sent, and the server fills in "
            + "the owning site on signup or create.",
            ReplaceAll(
                "        preferredSite:\n          type: string\n          default: main\n",
                "        preferredSite:\n          type: string\n"));

    private static Func<string, string?> ReplaceAll(string find, string replace)
        => yaml => yaml.Contains(find, StringComparison.Ordinal)
            ? yaml.Replace(find, replace, StringComparison.Ordinal)
            : null;

    /// <summary>
    /// Removes every <c>discriminator</c> block from a specification.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On 2026-12-09 Emporix rewrote its provider and trigger unions as one base
    /// schema carrying every property plus a <c>discriminator</c> whose mapping
    /// points at subtypes that only tighten <c>required</c> or narrow one
    /// property. NSwag turns a discriminator into
    /// <c>[JsonInheritanceConverter]</c>, a reflection-based converter the JSON
    /// source generator rejects with <c>SYSLIB1223</c>, and drops the
    /// discriminator property itself from the base class — the build fails, and
    /// even if it did not, a caller could no longer set <c>provider</c>.
    /// </para>
    /// <para>
    /// Without the block the base schema is an ordinary object with the
    /// discriminator as a plain property, which is exactly what goes over the
    /// wire. Nothing is invented and nothing is lost: every property the
    /// subtypes name is already declared on the base.
    /// </para>
    /// </remarks>
    private static SpecPatch DropDiscriminators(string schemas)
        => new(
            $"upstream: {schemas} declare a discriminator. NSwag turns it into a "
            + "reflection-based JsonInheritanceConverter the JSON source generator rejects, "
            + "and removes the discriminator property from the base class. Without the "
            + "discriminator each base schema is a plain object that carries the "
            + "discriminator as an ordinary property, which is what the API sends.",
            yaml =>
            {
                string next = DiscriminatorBlock().Replace(yaml, string.Empty);
                return next == yaml ? null : next;
            });

    /// <summary>
    /// A <c>discriminator</c> mapping with its property name and every mapping
    /// entry, at whatever depth it sits.
    /// </summary>
    [GeneratedRegex(
        @"^(?<indent>[ ]+)discriminator:\n\k<indent>  propertyName: \w+\n\k<indent>  mapping:\n(?:\k<indent>    [^\n]+\n)+",
        RegexOptions.Multiline)]
    private static partial Regex DiscriminatorBlock();

    /// <summary>
    /// The <c>enum</c> line of the schema <c>SchemaType</c>, with its head kept.
    /// </summary>
    /// <remarks>
    /// Anchored on the head rather than on the values, so a value Emporix adds
    /// does not turn the repair stale, while a reshaped block does.
    /// </remarks>
    [GeneratedRegex(
        @"(?<head>^    SchemaType:\n      type: string\n      description: [^\n]+\n)      enum: \[[^\]\n]*\]\n",
        RegexOptions.Multiline)]
    private static partial Regex SchemaTypeEnum();
}
