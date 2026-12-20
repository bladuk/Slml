---
name: slml-ui
description: Design, implement, style, or troubleshoot in-game HUDs, overlays, scoreboards, status panels, progress bars, and notifications using SLML (.slml), SLSS (.slss), and the LabAPI DisplayKit runtime for SCP Secret Laboratory.
---

# Build UI with SLML

SLML compiles XML-like markup into a reusable DisplayKit blueprint. SLSS supplies class-based styling. The C# plugin supplies data, chooses recipients, and owns the views. Keep presentation in markup and styles, and gameplay logic and derived display values in C#.

## Plan the UI

- Inspect the consuming plugin's project, installed SLML and LabAPI versions, existing templates, view models, and lifecycle handlers. Reuse its ownership and template-loading conventions.
- Decide what information players need, where it belongs on screen, whether it is persistent or transient, and whether every player sees identical data. Make private or player-specific information personal from the start.
- For a markup-only task, deliver the requested markup and styles with the required model property names and types. For a working plugin feature, also wire resources, data updates, recipient selection, and cleanup into its existing entry points.

## Design for the game HUD

- Keep persistent HUDs compact and out of the aiming area. Choose canvas alignment and padding to anchor panels to a screen edge or corner. Use a central overlay only when the feature needs that attention.
- Build a clear hierarchy with a short heading, readable primary values, muted secondary details, and consistent spacing. Use a translucent dark surface with sufficient contrast over both bright and dark scenes. Reserve accent colors for state or important values and pair them with text when meaning matters.
- Use nested row and column flex containers for layout. Use explicit panel widths with sensible percentage maximums where appropriate. Account for long player names, variable-length values, empty lists, and small or wide displays. Give lists a bounded size through the model when they could crowd the view.
- Use supported DisplayKit fonts such as `RobotoRegular`, `RobotoBold`, or `RobotoMonoRegular`. Check actual client rendering for font sizes, text wrapping, clipping, and alignment.
- Reuse stock controls when they fit the design. Make repeated project-specific structures into components when that simplifies the authored views. Use short transitions for meaningful state changes and avoid frequent structural rebuilding for rapidly changing values.

## Author the view

Read [SLML and SLSS authoring](references/authoring.md) for syntax, layout properties, bindings, conditions, loops, components, and stock control props.

- Start with one `Canvas` root. Use `Element` for layout and `Text` for visible strings. Import styles and components directly under the root. Tags, attributes, IDs, props, and property paths are case-sensitive.
- Put shared literal styles in SLSS classes and dynamic styles in dotted inline SLML attributes. Use the supported property names and value types. SLSS implements a small subset of CSS: browser selectors, grid, gap, CSS variables, gradients, shadows, and web font imports are outside its syntax.
- Use `Content="Health: {Local.Health:F0}"` for dynamic text. Only `Content` supports interpolation and format suffixes. Other bound attributes require a whole-value binding.
- Use public readable model properties and exact paths. Compute derived values (percentages, thresholds, formatted times, sorted or filtered lists) in C#. SLML has property bindings and structural directives, but no general-purpose scripting or input-event directives.
- Use `sl-if` for conditional membership, `sl-for` for lists, and bound styles for frequent visual changes that can retain the same tree. Keep authored IDs stable and unique within each file.

## Connect it to the plugin

Read [plugin integration and a worked example](references/integration.md) when adding C# code, packaging templates, validating markup, or debugging a running HUD.

- Load each template once during setup. Compile the imports and styles with the same resource configuration used at runtime. Embed resources with explicit slash-separated logical names, or load a disk file for a server-editable layout.
- Use `SpawnGlobal(globalContext)` for a shared canvas and `SpawnFor(player, globalContext, localContext)` for a connected recipient. A template referencing `Player` or `Local` anywhere requires personal views, even in inactive branches.
- Retain the returned view handles. Update the existing model, then refresh on the game thread, or subscribe once to notifying properties and collections. Dispose views on the appropriate leave, round reset, and disable events.
- Conditions and list membership, identity or order changes can rebuild a canvas. Persist state in the model and reacquire native elements by ID after a structural refresh.

## Verify the result

1. Compile the authored templates and all dependencies with the actual SLML compiler. Check literal values, resource names, component props, and styles using diagnostics with source locations.
2. Build the consuming plugin against its target framework and game references. Test bindings at spawn and refresh with representative, null, empty, long and changing data. Exercise all authored conditional branches.
3. If a simulated host is available, check recipient scope, structural changes, and cleanup. For actual visual verification, use a DisplayKit server and client and check layout, contrast, screen overlap, updates, and recipient isolation.
4. Report the files and data contracts delivered, checks performed, and any runtime or visual verification still outstanding.

When SLML source is available, consult its `docs/slml.md`, `docs/slss.md`, `docs/components.md`, `docs/stock-components.md`, `docs/resources.md`, and `docs/runtime.md` for more detail. Prefer the actual installed version's APIs and behavior when they differ from examples. The canonical source repository is [bladuk/Slml](https://github.com/bladuk/Slml).
