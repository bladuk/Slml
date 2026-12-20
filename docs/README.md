# SLML developer documentation

SLML lets LabAPI plugins build in-game HUDs with XML. A plugin compiles a `.slml` document into a reusable blueprint, then spawns a DisplayKit canvas for the server or for one player. Templates can bind to C# data, show conditional branches, repeat collection items, and compose reusable controls. SLSS adds shared styles and transitions.

This documentation follows the source in this repository. The DisplayKit adapter targets .NET Framework 4.8 and builds against LabAPI 2.0.0-beta.2. Its template API is in `Slml.DisplayKit` and the view and manager APIs are in `Slml.DisplayKit.Runtime`. See [build and editor tools](tooling.md) for compatible references and outputs.

| Guide | What it covers |
| --- | --- |
| [Getting started](getting-started.md) | Build a styled HUD and spawn it from a LabAPI plugin. |
| [SLML language reference](slml.md) | Elements, attributes, bindings, text formatting, conditions, and loops. |
| [SLSS language reference](slss.md) | Class rules, cascade, property and value tables, and transitions. |
| [Resources and compilation](resources.md) | Load from disk, embed resources, import from assemblies, or compile from streams. |
| [Reusable components](components.md) | Define typed props and slots, scope styles, and override a component's root. |
| [Stock components and toasts](stock-components.md) | Use cards, alerts, progress bars, badges, separators, and toast queues. |
| [Views and updates](runtime.md) | Choose recipients, refresh data, find rendered elements, and clean up views. |
| [Build and editor tools](tooling.md) | Build the libraries, run the test harness, and install Rider support. |

The [SlmlTestLab guide](../Examples/SlmlTestLab/README.md) covers interactive checks for shared and personal canvases, live binding updates, transitions, and toasts.

The [SLML UI skill](../skills/slml-ui/SKILL.md) provides a portable authoring and integration guide for AI coding agents.
