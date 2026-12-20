# Getting started

[Documentation home](README.md)

This walkthrough adds a styled welcome HUD to a LabAPI plugin. The plugin loads the template from its own assembly and shares one DisplayKit canvas with current and future players.

## Set up the plugin

Use a LabAPI plugin project and an SCP: Secret Laboratory server build that supports DisplayKit. The SLML libraries target .NET Framework 4.8, and this repository builds the adapter against `Northwood.LabAPI` 2.0.0-beta.2. [LabAPI project setup](https://github.com/northwood-studios/LabAPI/wiki/Creating-the-Project) · [DisplayKit documentation](https://github.com/northwood-studios/LabAPI/wiki/DisplayKit)

Reference `Slml.dll` and `Slml.Core.dll` in the plugin project. When working from the repository, add a project reference to `Slml.DisplayKit.csproj` and use the solution's build outputs. Deploy the three matching SLML libraries, including `Slml.Components.dll`, with your plugin. [Build instructions](tooling.md#build-from-source)

## Create the HUD

Save this markup as `Views/Hud.slml`.

```xml
<Canvas DefaultVisibility="Visible" SortOrder="10"
        Align.AlignItems="FlexStart" Align.JustifyContent="FlexStart">
    <Stylesheet Source="Hud.slss" />
    <Element Class="panel">
        <Text Id="ServerName" Class="title" Content="{Global.ServerName}" />
        <Text>Welcome to the server!</Text>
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

.title {
    font-family: roboto-bold;
    font-size: 20px;
}
```

Add both files to an `ItemGroup` in your plugin's project file. The slash-separated logical names let SLML resolve `Hud.slss` next to the embedded markup.

```xml
<ItemGroup>
    <EmbeddedResource Include="Views/Hud.slml" LogicalName="MyPlugin/Views/Hud.slml" />
    <EmbeddedResource Include="Views/Hud.slss" LogicalName="MyPlugin/Views/Hud.slss" />
</ItemGroup>
```

## Spawn and dispose the view

Call `SlmlTemplate.Load` with the assembly and exact logical name during setup. The plugin spawns the HUD when the server enters the waiting-for-players state. `SpawnGlobal` makes the supplied object available under `Global`. Store the returned `SlmlView` so the plugin can close it when the next round starts waiting or the plugin disables.

```csharp
using System;
using LabApi.Events.Handlers;
using LabApi.Loader.Features.Plugins;
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;

namespace MyPlugin;

public sealed class WelcomeHudPlugin : Plugin
{
    private SlmlTemplate? _template;
    private SlmlView? _view;

    public override string Name => "Welcome HUD";
    public override string Description => "Shows a shared welcome panel.";
    public override string Author => "MyPlugin";
    public override Version Version => new(1, 0, 0);
    public override Version RequiredApiVersion => new(2, 0, 0);

    public override void Enable()
    {
        _template = SlmlTemplate.Load(typeof(WelcomeHudPlugin).Assembly, "MyPlugin/Views/Hud.slml");
        ServerEvents.WaitingForPlayers += ShowHud;
    }

    public override void Disable()
    {
        ServerEvents.WaitingForPlayers -= ShowHud;
        _template = null;
        _view?.Dispose();
        _view = null;
    }

    private void ShowHud()
    {
        if (_template is not { } template)
            return;

        _view?.Dispose();
        _view = template.SpawnGlobal(new { ServerName = "Example Server" });
    }
}
```

Place the plugin DLL in LabAPI's `plugins` directory and the SLML libraries in `dependencies`. Start the server and connect a client to see **Example Server** and the welcome message in the upper-left panel. [LabAPI installation guide](https://github.com/northwood-studios/LabAPI/wiki/Installing-Plugins)

## Load an editable layout

For a server-editable HUD, deploy the `.slml` and `.slss` files together and use `SlmlTemplate.LoadFile(path)` with the path to `Hud.slml`. The load compiles both files. After editing them, load a new template and respawn its views to apply the changes. [Resource loading](resources.md)

## Add per-player data

Change the greeting to `<Text Content="Welcome, {Player.DisplayName}!" />` and use `hud.SpawnFor(player, globalContext: serverModel)` for each connected recipient. Supply `localContext` to bind additional per-player data through `Local`. Load the template once and reuse it across recipients. [View ownership and refresh](runtime.md)
