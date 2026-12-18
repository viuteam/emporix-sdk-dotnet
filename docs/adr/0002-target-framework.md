# ADR-0002 — Target framework

**Status:** Decided (product owner, 2026-08-31) · Affects: [ADR-0003](0003-packaging.md), [ADR-0004](0004-aot-trimming.md)

## Context

The choice was `net10.0` alone, or additionally `net8.0` as an LTS for wider
reach. `net10.0` has been available since November 2025 and is itself LTS;
`net8.0` leaves support in November 2026.

## Options

| Option | For | Against |
| --- | --- | --- |
| **`net10.0` only** | One build, one test run, no `#if` branches. C# 14 without restraint. `IsAotCompatible` without a framework condition. | Excludes consumers on `net8.0` |
| `net10.0` + `net8.0` | Wider reach | Doubled test matrix, feature gates for C# 14 and BCL additions, ongoing maintenance |

## Decision

**`net10.0` only.** Decided by the product owner.

## Consequences

**Good:** No multi-targeting means no `#if NET8_0_OR_GREATER` branches, one test
matrix instead of two, and C# 14 plus the current BCL without regard for an older
baseline. `IsAotCompatible` can be set unconditionally rather than through
`IsTargetFrameworkCompatible`.

**Cost:** Consumers on `net8.0` cannot use the package. For an SDK starting fresh
with no existing user base that is acceptable — the audience is building new.

**Revisitable:** Adding a `net8.0` target later is cheap as long as we do not lean
on `net10.0`-exclusive APIs deep in the core. The reverse — removing a target
later — would be a breaking change. The chosen direction has the cheaper way back.

**To keep in mind:** Where a `net10.0`-exclusive BCL API offers a convenient
shortcut that is not essential, we take it anyway — but we do not document it as
architectural bedrock. That keeps the reverse option open without constraining us
today.

## Addendum: the dependency floor is 10.0 (2026-12-18)

The four `Microsoft.Extensions.*` packages the library depends on stay on the
10.0 line, the same major as the target framework. The version in
`Directory.Packages.props` is not a preference but the floor every consumer
inherits: NuGet resolves at least that version.

Two Dependabot pull requests, #128 and #130, raised them to 11.0.0, and 0.27.x
shipped with that floor. An ASP.NET Core 10 application already carries these
assemblies in its shared framework at 10.0; the package then forced the 11.0
copies in beside it, application-local, for an SDK that uses nothing from 11.0.
Where a project compiled against the 10.0 assemblies meets the library's 11.0
references, the build stops with `CS1705`, as it did for an ASP.NET Core 10
sample around #127.

So the floor is the current 10.0 patch, high enough to carry its security
fixes, never a newer major. `.github/dependabot.yml` ignores major updates for
`Microsoft.Extensions.*` as a rule rather than leaving it to whoever reviews
the next bump. The next major arrives together with a `net11.0` target, as a
decision of its own.
