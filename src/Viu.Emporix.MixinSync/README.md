# Viu.Emporix.MixinSync

Generates typed C# for an Emporix tenant's **mixins** and detects schema drift.

A companion to [`Viu.Emporix`](https://www.nuget.org/packages/Viu.Emporix), the
unofficial .NET SDK for the Emporix Commerce Engine. Built and maintained by
[viu](https://www.viu.ch). Not an official product of Emporix AG.

## What it is for

A mixin is a set of tenant-defined fields stored under `entity.mixins.<key>`,
described by a JSON Schema that Emporix hosts and versions. Those fields are
specific to your tenant, so their types cannot ship inside an SDK — this tool
generates them into your own repository.

```bash
dotnet tool install --global Viu.Emporix.MixinSync
```

## Commands

```bash
emporix-mixins pull        # read the Schema Service, write the snapshot and lockfile
emporix-mixins generate    # turn the snapshot into C# types, contexts and a registry
emporix-mixins check       # compare the tenant against the lockfile; exits 1 on drift
```

`generate` reads the committed snapshot, not your tenant, so your build stays
deterministic. Commit everything it writes.

It works offline as well, with one exception. The references Emporix writes for
localized text, `languageValue_v1.json`, `languageValue_v2.json` and their
`Nullable` variants, are built in. A schema file you uploaded yourself may
reference other URLs, and those are still downloaded on every `generate`.

A localized text becomes `IDictionary<string, string>` under
`languageSchemaVersion` v2 and a list of `LanguageValue` under v1. Versions up to
0.27.0 typed both as numbers, which no text could be read into: run `generate`
again after updating the tool.

An enum value reads and writes as the schema spells it, in lists as well.
Versions up to 0.32.0 could not read a list of enum values, and wrote `paper` as
`Paper`: run `generate` again here too.

## Configuration

`emporix-mixins.json`, beside your solution:

```json
{
  "tenant": "acme",
  "namespace": "Acme.Mixins",
  "out": "src/Acme.Shop/Mixins/Generated",
  "lockFile": "src/Acme.Shop/Mixins/mixins.lock.json"
}
```

`host` is optional and defaults to `https://api.emporix.io`. Set it when the
tenant lives on another environment; it has to be an absolute https URL:

```json
{
  "tenant": "acme",
  "host": "https://api.example.org",
  "namespace": "Acme.Mixins",
  "out": "src/Acme.Shop/Mixins/Generated",
  "lockFile": "src/Acme.Shop/Mixins/mixins.lock.json"
}
```

`mixins` is optional too. Without it `pull` and `check` take every mixin of the
tenant, which on a shared tenant means the types and the drift of schemas other
teams own. With it they take only the keys listed, and `pull` stops when the
tenant has no mixin of a listed key:

```json
{
  "tenant": "acme",
  "namespace": "Acme.Mixins",
  "out": "src/Acme.Shop/Mixins/Generated",
  "lockFile": "src/Acme.Shop/Mixins/mixins.lock.json",
  "mixins": ["deliveryOptions"]
}
```

`enforceRequired` is off unless you set it to `true`. Reading a mixin that lacks
an attribute its schema requires, or holds `null` there, then throws a
`JsonException`, and the properties are `required` in C#. Without it a missing
enum reads as its first value and a missing number as 0. Leave it off where old
entities have to stay readable: Emporix keeps an entity on the schema version it
was saved with, so one saved before an attribute became required is still valid.

Schemas of custom entity types are mixins like any other, with the type id as
the entity. Versions up to 0.29.0 could not read a tenant that had any: `pull`
and `check` stopped on the first such schema.

Credentials come from `EMPORIX_BACKEND_CLIENT_ID` and `EMPORIX_BACKEND_SECRET` —
the Schema Service is seller-side — so the file holds nothing secret and belongs
in version control.

Pass a different path as the second argument: `emporix-mixins pull path/to/config.json`.

## What you get

One namespace and one `JsonSerializerContext` per mixin, plus a registry binding
them to the SDK:

```csharp
var delivery = MixinReader.Read(product.Mixins, Mixins.DeliveryOptions);

var w = MixinWriter.Create().Set(Mixins.DeliveryOptions, value);
product.Mixins          = w.Values;
product.Metadata.Mixins = w.SchemaUrls;   // Emporix leaves a mixin unvalidated without this

var paper = Condition.EqualTo("Paper");

string q = MixinQuery.For(Mixins.DeliveryOptions)
    .Where(d => d.Packaging, paper)
    .Build()
    .Build();
```

`SchemaUrls` holds the URLs of the tenant you generated from. Every tenant hosts
its own copy of a schema, so code that runs against several tenants, say one per
environment, writes back the URL the entity already carries in
`metadata.mixins` instead.

The generated code is Native AOT compatible and reflection-free, matching the
SDK's own guarantees.

## Drift detection

Emporix assigns a new schema version on every change, and nothing tells you when
it happens. That is what `check` is for — put it in your own repository:

```yaml
on:
  schedule: [{ cron: "0 6 * * *" }]
  workflow_dispatch: {}
jobs:
  drift:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v5
      - uses: actions/setup-dotnet@v5
      - run: dotnet tool install --global Viu.Emporix.MixinSync
      - run: emporix-mixins pull && emporix-mixins generate
        env:
          EMPORIX_BACKEND_CLIENT_ID: ${{ secrets.EMPORIX_BACKEND_CLIENT_ID }}
          EMPORIX_BACKEND_SECRET: ${{ secrets.EMPORIX_BACKEND_SECRET }}
      - uses: peter-evans/create-pull-request@v8
        with:
          title: "chore: sync mixin schema versions"
          branch: mixins/sync
```

A raised version then arrives as a pull request with the type diff beside it.
Generating classes by hand takes ten minutes; noticing that a schema moved does
not happen by hand at all.

## Documentation

- [SDK readme](https://github.com/viuteam/emporix-sdk-dotnet#mixins) — the runtime side
- [Design spec](https://github.com/viuteam/emporix-sdk-dotnet/blob/main/docs/superpowers/specs/2026-09-03-mixin-codegen-design.md) — including the `q` forms not yet verified against a live tenant
- [Issues](https://github.com/viuteam/emporix-sdk-dotnet/issues)

## License

MIT
