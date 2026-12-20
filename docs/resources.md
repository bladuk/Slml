# Resources and compilation

[Documentation home](README.md)

Load templates during plugin setup and reuse them to spawn views. Each load reads and validates the markup, imported component definitions, and stylesheets. A template uses the resulting blueprint until you load a new one.

## Load a template

| API on `SlmlTemplate` | Input |
| --- | --- |
| `LoadFile(path)` | Path to a canvas file on disk. |
| `Load(assembly, resourceName)` | Assembly and exact manifest name of an embedded canvas. |
| `LoadFile(path, stylesheetSources, includeDeclaredStylesheets: true)` | Disk canvas with ordered stylesheet overrides. |
| `Load(assembly, resourceName, stylesheetSources, includeDeclaredStylesheets: true)` | Embedded canvas with ordered stylesheet overrides. |
| `LoadFile(options, path)` or `Load(options, assembly, resourceName)` | A canvas with a `SlmlCompilationOptions` object for overrides and aliases. |

The `SlmlTemplate` type is in the `Slml.DisplayKit` namespace in `Slml.dll`. Use `template.Blueprint` to pass the compiled document to a plugin-owned `ViewInstanceManager` from `Slml.DisplayKit.Runtime`. [View ownership](runtime.md#own-and-dispose-views)

## Resolve a source reference

`<Stylesheet Source="…" />` and `<Component Name="…" Source="…" />` use the same resource rules. Relative references resolve from the file or manifest entry that declares them, including inside imported components.

| Referring resource | Example `Source` | Resolution |
| --- | --- | --- |
| Disk file `Views/Hud.slml` | `Themes/base.slss` | `Views/Themes/base.slss`. Disk loaders also accept absolute filesystem paths. |
| Embedded `MyPlugin/Views/Hud.slml` | `../Shared/Badge.slml` | `MyPlugin/Shared/Badge.slml` in the same assembly. |
| Embedded canvas or component | `manifest:MyPlugin.Shared.Badge.slml` | The exact manifest name `MyPlugin.Shared.Badge.slml` in the same assembly. |
| Disk or embedded resource | `assembly:Slml.Components:Controls/Card.slml` | The exact manifest name `Controls/Card.slml` in `Slml.Components`. |

For embedded relative references, give both resources slash-separated `LogicalName` values. Relative names use `/` and may contain `.` and `..` segments within the assembly's logical resource root. For a dotted logical name such as `MyPlugin.Hud.slml`, use `manifest:` for same-assembly references. [Embedded project example](getting-started.md#create-the-hud)

In `assembly:AssemblyName:ExactManifestName`, use the assembly's simple name without the `.dll` suffix. SLML checks explicit registrations, reuses a matching assembly already loaded by the host, or asks the CLR to load it by name. If multiple loaded assemblies match, register the intended assembly explicitly in `SlmlCompilationOptions.ResourceAssemblies`. Relative and `manifest:` references inside an assembly import resolve within that import's assembly.

```csharp
using System.Collections.Generic;
using System.Reflection;
using Slml.Core.Compilation;
using Slml.DisplayKit;

var options = new SlmlCompilationOptions
{
    ResourceAssemblies = new Dictionary<string, Assembly>
    {
        ["SharedHud"] = typeof(Acme.Hud.RoundStatus).Assembly,
    },
};

var hud = SlmlTemplate.LoadFile(options, "Views/Hud.slml");
```

This registers an already available library as `SharedHud`. The markup can use `Source="assembly:SharedHud:Controls/StatusCard.slml"`. Registered aliases are case-sensitive and use no whitespace or colons. [Publishing components](components.md#publish-an-embedded-library)

## Layer stylesheets

SLML reads the canvas's declared stylesheets in document order, then reads the programmatic sources in the order you pass them. Each extra source resolves relative to the canvas. Later declarations win when they set the same property on a matching class.

```csharp
var hud = SlmlTemplate.LoadFile("Views/Hud.slml", new[] { "Themes/high-contrast.slss" });
```

Pass `includeDeclaredStylesheets: false` with the complete replacement list to skip the canvas's declarations. When using `SlmlCompilationOptions`, set `StylesheetSources` and `IncludeDeclaredStylesheets` for the same result. Component definitions load their own declared sheets independently.

## Compile without the game server

Reference `Slml.Core.dll` to compile or inspect an immutable `SlmlBlueprint` without loading DisplayKit.

| API on `SlmlCompiler` | Use |
| --- | --- |
| `Compile(stream, source)` | Compile a canvas stream with a diagnostic name. `source` is optional. |
| `Compile(stream, resourceName, resolver, stylesheetSources, includeDeclaredStylesheets)` | Resolve local dependencies through a `SlmlResourceResolver`. The stylesheet arguments are optional. |
| `Compile(options, stream, resourceName, resolver)` | Compile a stream with options for stylesheet layering, component prop types, and assembly aliases. |
| `CompileResource(assembly, resourceName, options)` | Open an embedded canvas by exact manifest name. The options are optional. |

A custom resolver receives the referring resource name and the authored reference. Return a stable, unique resolved resource name and an open readable stream for the resource. SLML uses the resolved name for diagnostics, nested imports, and component cycle detection. The compiler disposes each stream returned by the resolver. The caller owns any root stream it passes to `Compile`. The `CompileResource` overload opens and owns its root stream. Assembly-prefixed imports are resolved by SLML itself, so a filesystem resolver can also compile a document that imports stock controls when their assembly is available.

```csharp
using System.IO;
using Slml.Core.Compilation;
using Slml.Core.Resources;

SlmlResourceResolver resolver = (referringResource, reference) =>
{
    var directory = Path.GetDirectoryName(referringResource) ?? ".";
    var resolved = Path.GetFullPath(Path.Combine(directory, reference));
    return (resolved, File.OpenRead(resolved));
};

var source = Path.GetFullPath("Views/Hud.slml");
using var markup = File.OpenRead(source);
SlmlBlueprint blueprint = SlmlCompiler.Compile(markup, source, resolver);
```

`SlmlBlueprint.Nodes` exposes compiled nodes in blueprint order with their parent indices, including composition nodes for components and slots. `HasConditions`, `HasLoops`, `HasComponents`, and `HasTransitions` describe the compiled features. For blueprints without loops, `EvaluateConditions(context)` returns one active flag per node.

`Slml.Core.Parsing.SlmlParseException` reports invalid markup and stylesheet errors with `SourceName`, `Line`, and `Column` when known. Compilation validates syntax and literal values. Checking a binding against a model instance happens when the relevant branch renders or refreshes. [Runtime diagnostics](runtime.md#diagnostics)
