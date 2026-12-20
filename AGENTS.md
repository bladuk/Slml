# Agent guidelines for SLML

## Working approach

- Check the working tree first and preserve existing changes, including untracked files.
- Read the affected entry point, project file, adjacent implementation, and relevant language or runtime documentation before editing.
- Make focused changes. Avoid unrelated formatting, framework upgrades, dependencies, and abstraction layers.
- The C# projects use C# 14 and target .NET Framework 4.8. Build with the .NET 10 SDK and the .NET Framework 4.8 targeting pack. Check API availability against the target framework.

## Project map

| Path | Responsibility |
| --- | --- |
| [Slml.Core](Slml.Core) | Parses, validates, and compiles SLML and SLSS into reusable blueprints. Keep it independent of DisplayKit, LabAPI, Unity, and live game state. |
| [Slml.DisplayKit](Slml.DisplayKit) | Produces `Slml.dll`. Owns template loading, canvas rendering, subscriptions, transitions, and view and toast lifetimes. |
| [Slml.Components](Slml.Components) | Provides embedded stock controls and their public prop types. |
| [Examples/SlmlTestLab](Examples/SlmlTestLab) | Provides interactive host checks for shared and personal canvases, live updates, and toasts. Build it separately from `Slml.sln`. |
| [Tests/Slml.Tests](Tests/Slml.Tests) | Runs the core and adapter logic against a simulated host without game assemblies. |
| [RiderPlugin](Integrations/RiderPlugin) | Provides SLML and SLSS highlighting and completion. It has a separate Java build. |

Keep resource resolution, markup compilation, binding evaluation, and native element mutation in their existing layers. Let plugin entry points own setup and teardown. Keep rendering and view state in the adapter.

## Compatibility contracts

- Preserve public C# APIs, assembly names, and authored syntax unless the task changes them. Treat tag and attribute casing, binding roots and aliases, directives, style names and values, component props, and element IDs as external contracts.
- Check parser, validator, runtime, and Rider behavior together when changing syntax. Update the relevant [language and runtime documentation](docs/README.md) and fixtures to reflect intentional changes.
- Preserve exact manifest names for embedded resources. Use slash-separated `LogicalName` values for relative imports and preserve resolution within the assembly that defines the referring resource. Keep `manifest:` and `assembly:` references compatible. See [resource loading](docs/resources.md).
- Preserve source names and locations in validation errors. Keep invariant culture for markup values and formatting, and preserve the existing null behavior for text, styles, and component props.

## Rendering and lifecycle

- Treat game objects and DisplayKit calls as game-thread-only. Spawn, refresh, subscribe, and dispose on that thread. Model and collection notifications queue work for the game update loop.
- Preserve recipient scope on refresh and after a canvas rebuild. `SpawnGlobal` uses shared data. `SpawnFor` owns the receiving player's canvas and can use `Player` and `Local` bindings.
- Preserve native element identity when the active tree stays the same. Structural changes can rebuild the canvas and invalidate all cached native element references. Store persistent state in the model and look up elements again after a rebuild.
- Keep a clear owner for each view, subscription, transition, and toast queue. Detach handlers through the matching framework API. Clean up personal state on leave, round-scoped state on reset, and all owned state on disable. Make disposal safe after partial setup and repeated calls.
- Use monotonic time for durations and the existing injectable clocks for deterministic transition and toast tests. Keep notification and collection handling consistent with the view's ownership and synchronization model.

## Code style

- Use four spaces, Allman braces for type and member bodies, one statement per line, and a final newline. Keep blank lines between members and logical steps. Remove trailing whitespace.
- Match the namespace style of the file. Keep one primary type per file, with matching filenames and namespaces that follow the project structure.
- Use `PascalCase` for types, members, enum values, and constants, `camelCase` for parameters and locals, and `_camelCase` for private instance fields. Choose descriptive names.
- Default implementation classes to `internal sealed`. Keep dependencies and owned collection fields `private readonly` where practical. Expose read-only views when callers need access.
- Use `var` when the initializer makes the type obvious and keep target-typed `new()` consistent with nearby code. Prefer guard clauses and shallow control flow.
- Model optional values with nullable annotations and validate required inputs at boundaries. Keep imports ordered and document ownership, thread requirements, and public extension contracts.

## Verification

- Use the [solution build instructions](docs/tooling.md#build-from-source) for adapter changes and the [SlmlTestLab build instructions](docs/tooling.md#build-slmltestlab) for test plugin changes. Set `ScpSlReferences` to compatible SCP: Secret Laboratory, Mirror, and Unity reference assemblies. Update explicit `Compile` or `EmbeddedResource` items in classic projects when adding or moving files.
- Run the [C# test harness](docs/tooling.md#run-the-test-harness) for changes to parsing, styling, binding, components, rendering, or view ownership. Prefer observable assertions and use an injected clock for timing cases.
- For recipient, rendering, or lifecycle changes, use [SlmlTestLab](Examples/SlmlTestLab/README.md) and the [live host checklist](Tests/HostValidation.md). Cover shared and personal canvases, reference invalidation, and cleanup when relevant. Report which checks ran in the simulated harness and which ran on a live server.
- For Rider changes, follow the [editor build instructions](docs/tooling.md#use-the-rider-plugin) and run the relevant [syntax smoke tests](RiderPlugin/src/test/java/io/github/bladuk/slml) against the same Rider installation.
- For documentation changes, check local links and verify examples against the current APIs. Compile markup or embedded-resource examples where practical.
- Record what changed, what passed, and any failures or unverified behavior.

<!-- entire-agent:begin -->
Read .entire/agent-guide.md for this repository's workflow, source inspection, and verification guidance.
@.entire/agent-guide.md
<!-- entire-agent:end -->
