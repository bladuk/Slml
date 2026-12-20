# SLML

SLML is a declarative HUD library for SCP: Secret Laboratory LabAPI plugins. Define layouts in XML (`.slml`), share styles in `.slss`, and bind the UI to C# models. Load a template once and use it to create a shared server HUD or personalized views. DisplayKit renders the canvases and synchronizes them to clients.

## Why use SLML over direct DisplayKit calls?

A direct DisplayKit implementation creates and styles each element in C# and updates it when game data changes. SLML moves the layout, styling, and rules for what appears into the template. The plugin supplies data and owns the view's lifetime.

- **Change layouts independently of plugin code.** Tweak spacing, colors, and element order in one place. Load layouts from disk to let server operators edit them and apply changes on reload without rebuilding the plugin.
- **Drive the HUD from model state.** Bind text and styles to C# properties. Conditions and loops derive the visible elements from the same data, so a scoreboard or status panel needs less code to keep its elements in sync. Subscribed views coalesce model notifications on the game update loop.
- **Reuse layouts and controls.** Compile a template once for many players. Use shared stylesheets and components with typed inputs to keep related HUDs consistent across plugins.
- **Catch layout errors when loading.** The compiler validates markup, styles, and component declarations with source locations. Ordinary value changes update existing elements. When conditions or lists change the active tree, SLML rebuilds the canvas for the same audience.

## Features

| Feature | What you can build |
| --- | --- |
| [Bindings and directives](docs/slml.md) | Bind to shared state (`Global`), per-view state (`Local`), or the receiving player (`Player`). Format and interpolate text, choose branches with `sl-if` / `sl-if-else` / `sl-else`, and repeat rows with `sl-for`. |
| [Styles and transitions](docs/slss.md) | Share class styles for layout and appearance. Animate supported style values and fade elements in or out as they enter or leave the view. |
| [Components](docs/components.md) | Define reusable controls with typed props, scoped styles, and a slot for caller-supplied content. Import components and stylesheets from files or assemblies. |
| [Stock controls and toasts](docs/stock-components.md) | Use cards, badges, alerts, separators, and progress bars. Queue animated notifications for the whole server or individual players. |
| [Views and updates](docs/runtime.md) | Spawn shared or personal canvases, refresh explicitly or subscribe to model changes, and look up active elements by ID. Use `ViewInstanceManager` to clean up groups of views. |
| [Rider support](docs/tooling.md#use-the-rider-plugin) | Get syntax highlighting and completion for SLML markup, bindings, directives, components, and SLSS styles. |

## Quick start

The libraries target .NET Framework 4.8. The adapter builds against `Northwood.LabAPI` 2.0.0-beta.2. Use a matching SCP: Secret Laboratory server build with DisplayKit. Reference `Slml.dll` and `Slml.Core.dll` in your plugin project. Deploy the matching `Slml.dll`, `Slml.Core.dll`, and `Slml.Components.dll` to LabAPI's `dependencies` directory. Reference the components DLL in C# when using its public types. [LabAPI installation guide](https://github.com/northwood-studios/LabAPI/wiki/Installing-Plugins)

Save this as `Views/Hud.slml` in a location your plugin can read.

```xml
<Canvas DefaultVisibility="Visible" SortOrder="10"
        Align.AlignItems="FlexStart" Align.JustifyContent="FlexStart">
    <Stylesheet Source="Hud.slss" />
    <Element Class="panel">
        <Text Content="Welcome, {Player.DisplayName}!" />
        <Text sl-if="Local.Score > 0" Content="Score: {Local.Score:D3}" />
    </Element>
</Canvas>
```

Save the styles as `Views/Hud.slss`.

```css
.panel {
    flex-direction: column;
    margin: 16px;
    padding: 12px;
    background: #152233E6;
    border-radius: 8px;
    color: white;
}
```

Load the template during plugin setup, using the path to `Views/Hud.slml` as `hudPath`. For each connected `player`, spawn a view with their own score model.

```csharp
using Slml.Core.Binding;
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;

var template = SlmlTemplate.LoadFile(hudPath);
var model = new HudModel { Score = 5 };
SlmlView view = template.SpawnFor(player, localContext: model);
view.Subscribe();

// Later, when the score changes:
model.Score += 10;

sealed class HudModel : ObservableModel
{
    private int _score;

    public int Score
    {
        get => _score;
        set => Set(ref _score, value);
    }
}
```

`ObservableModel` supplies `INotifyPropertyChanged` and the `Set` helper, so the subscribed view updates on the next game update. For models with ordinary auto-properties, call `view.Refresh()` after changing them. Keep the view and dispose it at the end of its lifetime, such as when its player leaves or your plugin disables. Spawn, refresh, subscribe, and dispose on the game thread. For a shared HUD whose bindings use only shared data, use `SpawnGlobal(globalContext)`.

### Bundle markup and styles in your plugin DLL

To ship the same HUD inside your plugin DLL, add both files as `EmbeddedResource` items in your plugin's `.csproj`.

```xml
<ItemGroup>
    <EmbeddedResource Include="Views/Hud.slml" LogicalName="MyPlugin/Views/Hud.slml" />
    <EmbeddedResource Include="Views/Hud.slss" LogicalName="MyPlugin/Views/Hud.slss" />
</ItemGroup>
```

In your plugin setup code, replace the `LoadFile` call with the following. Use your plugin's entry point type in place of `MyPlugin`.

```csharp
var template = SlmlTemplate.Load(typeof(MyPlugin).Assembly, "MyPlugin/Views/Hud.slml");
```

`Load` takes the exact, case-sensitive `LogicalName` of the markup. Keep the slash-separated names so `<Stylesheet Source="Hud.slss" />` resolves next to the embedded HUD in the same assembly. Use the same pattern for any relative component imports. The files are included in the DLL when you build, so you only deploy the DLL for these assets.

## Interactive testing

[SlmlTestLab](Examples/SlmlTestLab/README.md) provides in-game and server-console commands for trying shared and personal canvases, live updates, transitions, components, and toast queues.

## Build from source

Use the .NET Framework 4.8 targeting pack. Set `ScpSlReferences` to a directory containing the Northwood, Mirror, and Unity reference assemblies that match your target server.

```powershell
$refs = 'C:\path\to\references'
dotnet msbuild Slml.sln -restore -p:RestorePackagesConfig=true -p:Configuration=Release "-p:ScpSlReferences=$refs"
```

The solution builds the three SLML libraries. See the [developer documentation](docs/README.md) for additional guidance.

AI coding agents can use the [SLML UI skill](skills/slml-ui/SKILL.md) for authoring HUDs and integrating them into plugins.
