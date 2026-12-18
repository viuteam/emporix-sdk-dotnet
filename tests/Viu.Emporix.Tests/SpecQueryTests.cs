using System.Text.RegularExpressions;
using static Viu.Emporix.Tests.SpecResponseTests;

namespace Viu.Emporix.Tests;

/// <summary>
/// Checks that every call the hand-written services build sends the query
/// parameters its specification marks required.
/// </summary>
/// <remarks>
/// <para>
/// The third view of the same calls, after <see cref="SpecPathTests"/> — where a
/// call goes — and <see cref="SpecResponseTests"/> — what it reads.
/// <c>CustomerService.LogoutAsync</c> sent <c>GET /customer/{tenant}/logout</c>
/// without the <c>accessToken</c> that <c>specs/customer.yml</c> requires. The
/// path exists, so the path check passed, and its unit test asserted the same
/// call the code built. When this check first ran, it found six more, one of
/// them the specification's own mistake.
/// </para>
/// <para>
/// The names a call can send are read from the source, as its path is: every
/// identifier-like string literal in its <c>Query</c>, in the method before the
/// request, where a local list is built, and in the helpers either of them
/// calls, such as <c>Paging</c> or <c>ToQuery</c>. That is what a call may send,
/// not what it always sends: a name added under a condition counts, and so does
/// a literal that merely stands nearby. The check errs towards passing, never
/// towards a false alarm.
/// </para>
/// <para>
/// Path-level and operation-level parameters both count, the operation's own
/// declaration winning, and <c>$ref</c> parameters are followed. Headers are out
/// of scope: the SDK sets them elsewhere.
/// </para>
/// </remarks>
public class SpecQueryTests
{
    [Fact]
    public void Every_call_sends_the_query_parameters_its_specification_requires()
    {
        DirectoryInfo root = SpecPathTests.FindRepositoryRoot();
        Dictionary<string, string[]> required = ReadRequiredQueryParameters(root);
        List<Sent> calls = ReadServiceQueries(root, out _);

        // A guard on the guard: if the scan finds nothing, it is broken rather
        // than the code being clean.
        Assert.True(required.Count > 10, $"Only {required.Count} operations require a query parameter.");
        int withQuery = calls.Count(c => c.Names.Count > 0);
        Assert.True(withQuery > 120, $"Only {withQuery} calls with a query found.");

        Dictionary<string, string> found = new(StringComparer.Ordinal);
        foreach (Sent call in calls)
        {
            foreach ((string operation, string[] names) in required)
            {
                // A method held in a variable matches every verb on the path, as
                // in the path check.
                bool matches = call.Call.StartsWith("* ", StringComparison.Ordinal)
                    ? operation.EndsWith(call.Call[1..], StringComparison.Ordinal)
                    : operation == call.Call;

                foreach (string name in names.Where(n => matches && !call.Names.Contains(n)))
                {
                    found.TryAdd($"{operation} omits {name}", call.Where);
                }
            }
        }

        string[] pinned = [.. KnownOmissions.Keys, .. SpecDefects.Keys];
        string[] unexpected = [.. found.Keys.Except(pinned).Order().Select(m => $"{m}  ({found[m]})")];
        string[] stale = [.. pinned.Except(found.Keys).Order()];

        Assert.True(
            unexpected.Length == 0 && stale.Length == 0,
            string.Join(
                Environment.NewLine,
                [
                    $"Not listed, though the specification requires the parameter ({unexpected.Length}):",
                    .. unexpected,
                    $"Listed, though the parameter is sent now — remove the entry ({stale.Length}):",
                    .. stale,
                ]));
    }

    /// <summary>
    /// Facades that omit a required parameter, waiting for a fix.
    /// </summary>
    /// <remarks>
    /// Pinned rather than failing, so the check guards every other call from
    /// the day it lands. A fix removes its entry; the assertion is set equality
    /// in both directions, so forgetting that fails as loudly as a new omission.
    /// </remarks>
    private static readonly Dictionary<string, string> KnownOmissions = new(StringComparer.Ordinal)
    {
        ["GET /customer/{}/logout omits accessToken"] =
            "Sends the customer token as the bearer only; the specification and the Node SDK send it as "
            + "accessToken too. Fixed by viuteam/emporix-sdk-dotnet#168, still open when this check landed.",
        ["POST /customer/{}/socialLogin omits code"] = SocialLogin,
        ["POST /customer/{}/socialLogin omits redirect_uri"] = SocialLogin,
        ["PUT /coupon/{}/coupons/{} omits partial"] =
            "ReplaceAsync replaces the whole coupon, which the specification spells partial=false, and marks "
            + "the parameter deprecated in favour of PATCH. The Node SDK sends none either. Unverified against a live tenant.",
        ["PUT /price/{}/prices/{} omits partial"] =
            "ReplaceAsync replaces the whole price, which the specification spells partial=false. The Node SDK "
            + "sends none either. Unverified against a live tenant.",
        ["PUT /schema/{}/schemas/{}/types omits version"] =
            "SetTypesAsync takes no version, which selects the schema version whose types change. The Node SDK "
            + "sends none either. Unverified against a live tenant.",
    };

    private const string SocialLogin =
        "SocialLoginAsync posts the provider's token in a body the specification does not declare; the "
        + "specification and the Node SDK send the authorization code and the redirect URI as query parameters. "
        + "The fix replaces the method's parameters, a breaking change.";

    /// <summary>
    /// Omissions where the specification is wrong and the facade right.
    /// </summary>
    /// <remarks>
    /// Repaired in the specification by a <c>SpecPatch</c> in
    /// <c>tools/Viu.Emporix.SpecSync</c>, as every other upstream defect is; the
    /// sync that applies one makes its entry here stale.
    /// </remarks>
    private static readonly Dictionary<string, string> SpecDefects = new(StringComparer.Ordinal)
    {
        ["POST /cart/{}/carts/{}/items omits siteCode"] =
            "The cart already belongs to a site. AddItemAsync has never sent it, and an item added through it "
            + "answered 201 against tenant viu on 2026-10-01; the Node SDK sends none either.",
    };

    /// <summary>
    /// Guards the scanner itself: a query whose names it cannot see is checked
    /// by nobody.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One query is unreadable, and deliberately so: a cloud function's query is
    /// whatever its caller passes, because the function's shapes belong to
    /// whoever deployed it and no specification exists (ADR-0009).
    /// </para>
    /// <para>
    /// Any other <c>Query</c> that yields no name means a new way of building
    /// one has crept in — a name held in a constant, or a list handed in by the
    /// caller — and with it a call this check passes without reading.
    /// </para>
    /// </remarks>
    [Fact]
    public void The_scanner_reads_every_query_but_one()
    {
        ReadServiceQueries(SpecPathTests.FindRepositoryRoot(), out List<string> unread);

        Assert.Equal(["CloudFunctionService.cs: Query = query is null ? null : [.. query]"], unread);
    }

    private sealed record Sent(string Call, string Where, HashSet<string> Names);

    private sealed record Helper(string File, string Class, string Name, string Text);

    /// <summary>
    /// A member's first line, at the indentation of a top-level class's members.
    /// </summary>
    /// <remarks>
    /// The <c>=</c> excluded before the bracket keeps out properties such as
    /// <c>Agents =&gt; new(_http, _tenant)</c>.
    /// </remarks>
    private const string Member = @"\n {4}(?:public|internal|private|protected)[^\n;=]*\(";

    /// <summary>
    /// Collects the query parameters each operation requires, keyed as
    /// <see cref="SpecPathTests"/> keys its calls.
    /// </summary>
    /// <remarks>
    /// A parameter is identified by its name and location, and an operation's
    /// own declaration overrides the path's — OpenAPI's rule, which is why the
    /// last of each wins.
    /// </remarks>
    private static Dictionary<string, string[]> ReadRequiredQueryParameters(DirectoryInfo root)
    {
        Dictionary<string, string[]> required = new(StringComparer.Ordinal);

        foreach ((string call, Operation operation) in ReadOperations(root))
        {
            string[] names = [.. operation.Parameters
                .Select(p => Resolve(p, operation.Document))
                .GroupBy(p => (Text(p, "name"), Text(p, "in")))
                .Select(g => g.Last())
                .Where(p => Text(p, "in") == "query" && Text(p, "required") == "true")
                .Select(p => Text(p, "name")!)];

            if (names.Length > 0)
            {
                required[call] = names;
            }
        }

        return required;
    }

    /// <summary>
    /// Collects every call the services build, with the query names it may send.
    /// </summary>
    /// <param name="root">The repository root.</param>
    /// <param name="unread">
    /// The queries the scan found no name in, reported rather than passed for
    /// the same reason <see cref="SpecPathTests"/> reports the paths it cannot
    /// read.
    /// </param>
    private static List<Sent> ReadServiceQueries(DirectoryInfo root, out List<string> unread)
    {
        Dictionary<string, string> sources = Directory
            .EnumerateFiles(Path.Combine(root.FullName, "src", "Viu.Emporix"), "*.cs")
            .ToDictionary(f => Path.GetFileName(f), f => SpecPathTests.WithoutComments(File.ReadAllText(f)), StringComparer.Ordinal);
        List<Helper> helpers = [.. sources.SelectMany(s => Helpers(s.Key, s.Value))];
        List<Sent> sent = [];
        unread = [];

        foreach ((string call, string file, int offset) in SpecPathTests.ReadServicePaths(root, out _))
        {
            string text = sources[file];
            int open = Opening(text, offset);
            string? query = Arguments(text, open + 1).Arguments.FirstOrDefault(m => Regex.IsMatch(m, @"^Query\s*="));
            HashSet<string> names = query is null ? [] : Names(text[MemberStart(text, offset)..open] + query, file, helpers, 0);

            if (query is not null && names.Count == 0)
            {
                unread.Add($"{file}: {query}");
            }

            sent.Add(new Sent(call, $"{file}:{Line(text, offset)}", names));
        }

        // The one shape the path scan cannot read: a helper that takes its path
        // as an argument, as CustomerService's session endpoints do. Read at each
        // call of the helper instead, where both the path and the query are.
        foreach ((string file, string text) in sources)
        {
            foreach (Match helper in Regex.Matches(text, @"Method = HttpMethod\.(\w+),\s*Path = path,"))
            {
                string name = Regex.Match(text[MemberStart(text, helper.Index)..], @"(\w+)\s*\(").Groups[1].Value;

                foreach (Match use in Regex.Matches(text, $@"\b{name}\(\s*\$""([^""]+)"""))
                {
                    string basePath = Regex.Matches(text, @"string BasePath\s*=>\s*\$""([^""]+)""")
                        .Last(m => m.Index < use.Index).Groups[1].Value;
                    string path = use.Groups[1].Value.Replace("{BasePath}", basePath, StringComparison.Ordinal);

                    sent.Add(new Sent(
                        $"{helper.Groups[1].Value.ToUpperInvariant()} {SpecPathTests.Normalise(path)}",
                        $"{file}:{Line(text, use.Index)}",
                        Names(string.Join(',', Arguments(text, use.Index + name.Length + 1).Arguments), file, helpers, 0)));
                }
            }
        }

        return sent;
    }

    /// <summary>
    /// The identifier-like string literals in a piece of code and in the query
    /// helpers it calls.
    /// </summary>
    /// <remarks>
    /// A helper is resolved by name: within the class the call qualifies it with,
    /// else within the same file, else wherever one of that name is declared —
    /// nine services each have their own <c>Paging</c>.
    /// </remarks>
    private static HashSet<string> Names(string code, string file, List<Helper> helpers, int depth)
    {
        HashSet<string> names = [.. Regex.Matches(code, @"""([A-Za-z_][\w.-]*)""").Select(m => m.Groups[1].Value)];

        if (depth > 3)
        {
            return names;
        }

        foreach (Match call in Regex.Matches(code, @"(?:(\w+)\??\.)?(\w+)\("))
        {
            Helper[] named = [.. helpers.Where(h => h.Name == call.Groups[2].Value)];
            Helper[] owned = [.. named.Where(h => h.Class == call.Groups[1].Value)];
            Helper[] local = [.. named.Where(h => h.File == file)];

            foreach (Helper helper in owned.Length > 0 ? owned : local.Length > 0 ? local : named)
            {
                names.UnionWith(Names(helper.Text, helper.File, helpers, depth + 1));
            }
        }

        return names;
    }

    /// <summary>
    /// The members that build or extend a query: those with a list of query
    /// pairs in their signature, as a result or as a parameter.
    /// </summary>
    /// <remarks>
    /// A member runs to the start of the next, which may add a field or a
    /// property to its text; more literals only make the check more lenient.
    /// </remarks>
    private static IEnumerable<Helper> Helpers(string file, string text)
    {
        MatchCollection members = Regex.Matches(text, Member);
        MatchCollection classes = Regex.Matches(text, @"\n(?:public|internal) (?:static |sealed |abstract |partial )*(?:class|record|struct) (\w+)");

        for (int i = 0; i < members.Count; i++)
        {
            string member = text[members[i].Index..(i + 1 < members.Count ? members[i + 1].Index : text.Length)];

            if (member[..member.IndexOf(')', StringComparison.Ordinal)].Contains("KeyValuePair<string, string?>", StringComparison.Ordinal))
            {
                yield return new Helper(
                    file,
                    classes.LastOrDefault(c => c.Index < members[i].Index)?.Groups[1].Value ?? string.Empty,
                    Regex.Match(member, @"(\w+)\s*\(").Groups[1].Value,
                    member);
            }
        }
    }

    /// <summary>The bracket that opens the initializer a <c>Method</c> assignment stands in.</summary>
    private static int Opening(string text, int offset)
    {
        for (int depth = 0, i = offset - 1; ; i--)
        {
            switch (text[i])
            {
                case ')' or ']' or '}':
                    depth++;
                    break;
                case '(' or '[' or '{' when depth == 0:
                    return i;
                case '(' or '[' or '{':
                    depth--;
                    break;
            }
        }
    }

    private static int MemberStart(string text, int offset)
        => Regex.Matches(text, Member).LastOrDefault(m => m.Index < offset)?.Index ?? 0;

    private static int Line(string text, int offset) => text[..offset].Count(c => c == '\n') + 1;
}
