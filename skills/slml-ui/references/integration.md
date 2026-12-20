# Plugin integration and verification

## Worked example: personal objective HUD

This example shows shared objective data alongside personal status. Adapt the anchor, palette, and content to the feature. Save the two files together under `Views/`.

`Views/Objective.slml`

```xml
<Canvas DefaultVisibility="Visible" SortOrder="10" Class="hud">
    <Stylesheet Source="Objective.slss" />
    <Component Name="ProgressBar" Source="assembly:Slml.Components:Controls/ProgressBar.slml" />

    <Element Class="panel">
        <Text Class="heading" Content="{Global.ObjectiveName}" />
        <Text Class="detail" Content="Your score: {Local.Score:D3}" />
        <ProgressBar Progress="{Global.Progress}" Label="Percentage" />
        <Text Class="success" sl-if="Local.Complete">Objective complete</Text>
        <Text Class="detail" sl-else="">Complete the objective to earn points</Text>
    </Element>
</Canvas>
```

`Views/Objective.slss`

```css
.hud {
    flex-direction: column;
    align-items: flex-start;
    justify-content: flex-start;
    padding: 16px;
}
.panel {
    flex-direction: column;
    align-items: stretch;
    width: 280px;
    max-width: 90%;
    background: #142033ED;
    border-color: #3D5470;
    border-width: 1px;
    border-radius: 8px;
    padding: 12px;
    color: #E5EDF9;
    font-size: 15px;
    white-space: normal;
}
.heading {
    font-family: roboto-bold;
    font-size: 19px;
    margin-bottom: 6px;
}
.detail {
    color: #B7C7DA;
    margin-bottom: 6px;
}
.success {
    color: #79E3A4;
    margin-top: 6px;
    transition-enter: 150ms ease-out;
}
```

The corresponding model contract can be implemented with ordinary mutable CLR properties.

```csharp
using Slml.Components;

public sealed class ObjectiveModel
{
    public string ObjectiveName { get; set; } = "Secure the facility";
    public ProgressBarValue Progress { get; set; } = new ProgressBarValue(40);
}

public sealed class PersonalObjectiveModel
{
    public int Score { get; set; }
    public bool Complete { get; set; }
}
```

Use the actual plugin's namespace and data sources. The classes here use no game types. Read gameplay state in the owning plugin, and update the models from its handlers.

## Project and template loading

The current source builds with the .NET 10 SDK, C# 14, and .NET Framework 4.8. The adapter output is Slml.dll, the compiler output is Slml.Core.dll, and stock controls are in Slml.Components.dll. Match SLML, LabAPI, Unity, Mirror, and game references to the target server. The current adapter namespaces are `Slml.DisplayKit` for SlmlTemplate and `Slml.DisplayKit.Runtime` for SlmlView and managers. Older documentation or releases may use `Slml` for SlmlTemplate.

Add resource items to the consuming plugin's project file when embedding:

```xml
<ItemGroup>
    <EmbeddedResource Include="Views/Objective.slml" LogicalName="MyPlugin/Views/Objective.slml" />
    <EmbeddedResource Include="Views/Objective.slss" LogicalName="MyPlugin/Views/Objective.slss" />
</ItemGroup>
```

Use the exact logical name in the load call. For imported component files and their stylesheets, preserve their relative directories in their logical names too.

```csharp
using Slml.DisplayKit;

var template = SlmlTemplate.Load(typeof(MyPlugin).Assembly, "MyPlugin/Views/Objective.slml");
```

Here MyPlugin represents the actual plugin entry-point type. For disk layouts, use `SlmlTemplate.LoadFile(path)`, with the file and its dependencies deployed alongside each other. A template retains its compiled blueprint; load a new template and respawn views after markup changes.

| Source reference | Resolution |
| --- | --- |
| `Objective.slss` or `Components/Metric.slml` | Relative to the referring disk file or slash-separated logical manifest name. |
| `manifest:MyPlugin.Views.Objective.slss` | Exact manifest name in the referring resource's assembly. |
| `assembly:Slml.Components:Controls/ProgressBar.slml` | Exact resource in the named assembly (simple name, no .dll). |

Relative imports inside a component continue to resolve from that component, including within a different assembly. For explicit assembly aliases, use `SlmlCompilationOptions.ResourceAssemblies` and the overloads accepting compilation options. Use `StandardComponents.Register(options)` if explicitly registering stock aliases. Pass ordered override stylesheet sources to the template load overload or to `SlmlCompilationOptions.StylesheetSources`; they follow declared stylesheets in cascade order.

## Choose and manage views

All game state and DisplayKit calls belong on the game thread. The example uses a personal view because of its Local references. Integrate the following owner with the consuming plugin's connected-player, update, round-restart and disable events.

```csharp
using System;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;

internal sealed class ObjectiveHud : IDisposable
{
    private readonly SlmlTemplate _template;
    private readonly ViewInstanceManager _views = new();
    private readonly Dictionary<uint, (PersonalObjectiveModel Model, SlmlView View)> _personal = new();

    public ObjectiveHud(SlmlTemplate template)
    {
        _template = template;
    }

    public ObjectiveModel Shared { get; } = new();

    public void Show(Player player)
    {
        if (player.IsDestroyed || player.ConnectionToClient is null)
            return;

        Remove(player.NetworkId);
        var model = new PersonalObjectiveModel();
        var view = _views.SpawnFor(_template.Blueprint, player, globalContext: Shared, localContext: model);
        _personal.Add(player.NetworkId, (model, view));
    }

    public void SetScore(uint playerId, int score, bool complete)
    {
        if (!_personal.TryGetValue(playerId, out var entry))
            return;

        entry.Model.Score = score;
        entry.Model.Complete = complete;
        entry.View.Refresh();
    }

    public void RefreshShared()
    {
        foreach (var entry in _personal.Values)
            entry.View.Refresh();
    }

    public void Remove(uint playerId)
    {
        _personal.Remove(playerId);
        _views.DestroyFor(playerId);
    }

    public void Clear()
    {
        _personal.Clear();
        _views.Clear();
    }

    public void Dispose()
    {
        _personal.Clear();
        _views.Dispose();
    }
}
```

Create one owner on enable and keep it in the plugin. Call Show for connected recipients (including those already present when enabling and new players when ready), Remove on leave, Clear at round reset if round-scoped, and Dispose on disable. Detach the plugin's event handlers on disable. Reset shared round data as required by the feature. Updating Shared.Progress to a new ProgressBarValue and calling RefreshShared updates every current recipient.

For truly shared data, use `template.SpawnGlobal(sharedModel)` (or `manager.SpawnGlobal(template.Blueprint, sharedModel)`), and retain one view for current and future players. Use `template.SpawnFor(player, globalContext: sharedModel, localContext: playerModel)` when managing individual handles directly. Disposing individual handles releases their canvas and observation. Keep a single owner for each view.

For automatic refresh, implement `INotifyPropertyChanged` on model properties, and `INotifyCollectionChanged` (e.g. ObservableCollection<T>) on dynamic lists. Call `view.Subscribe()` once. The initial evaluation happens on the next game update. Notifications queue and coalesce updates; they do not justify accessing game objects off-thread. Raise notifications for replaced parent properties and changed item properties. Keep collections stable during evaluation. Dispose the returned subscription token to stop observing, or dispose the view to release both. Otherwise refresh manually after meaningful model changes.

## Transient notifications

For independent timed notifications, prefer the built-in queue when its appearance and behavior fit.

```csharp
using System;
using Slml.Components;
using Slml.DisplayKit.Runtime;

// Keep this manager in the plugin and reuse it across notifications.
var toasts = new ToastManager();
toasts.ShowGlobal("The round is starting.", title: "Server");
toasts.ShowFor(player, "You earned 10 points.", tone: AlertTone.Success,
    duration: TimeSpan.FromSeconds(4), position: ToastPosition.TopRight);
```

Defaults are three seconds, top-center global and bottom-right personal. The global and each player's personal queue are independent, with one active and up to 16 waiting. A full queue throws InvalidOperationException. Clear round-scoped queues on reset, call DestroyFor(player.NetworkId) on leave, and Dispose on disable. For contextual notifications within an existing HUD, import the Toast control and drive its condition from the model instead.

## Verify markup and integration

For a disk template, the runtime's `SlmlTemplate.LoadFile(path)` validates markup and imports. For embedded templates, use the actual assembly and exact manifest name. When game references are unavailable, the independent Slml.Core compiler can validate files:

```csharp
using System.IO;
using Slml.Core.Compilation;
using Slml.Core.Resources;

var source = Path.GetFullPath("Views/Objective.slml");
SlmlResourceResolver resolver = (referringResource, reference) =>
{
    var directory = Path.GetDirectoryName(referringResource) ?? ".";
    var resolved = Path.GetFullPath(Path.Combine(directory, reference));
    return (resolved, File.OpenRead(resolved));
};
using var stream = File.OpenRead(source);
var blueprint = SlmlCompiler.Compile(stream, source, resolver);
```

The resolver handles disk-relative dependencies. Make Slml.Components.dll available to the process for the example's assembly import; the compiler resolves assembly imports itself. For registered custom type or assembly aliases pass the same `SlmlCompilationOptions` used in the plugin via `SlmlCompiler.Compile(options, stream, source, resolver)`. For embedded resources, `SlmlCompiler.CompileResource(assembly, resourceName, options)` resolves the same-assembly imports. The caller owns the root stream; the compiler owns the streams opened by a dependency resolver.

The compiler checks syntax and literal types, including inactive branches and imports. Runtime bindings also need model instances for validation. A normal refresh preserves native references while the active tree is unchanged. Branch or loop structure changes can rebuild it, invalidating all native references. Query `view.FindElement(id)` for the first active match or `view.FindElements(id)` for repeated matches. Put persistent values in the model.

If working within the SLML source repository, use the simulated test harness:

```powershell
dotnet msbuild Tests/Slml.Tests/Slml.Tests.csproj -p:Configuration=Release -p:UseSharedCompilation=false
./Tests/Slml.Tests/bin/Release/Slml.Tests.exe
```

For live rendering use Examples/SlmlTestLab and Tests/HostValidation.md from the source repository. A successful compile or simulated host test does not establish client appearance. Check with distinct personal recipients, newly connected players, representative screen sizes and aspect ratios, long values, conditional changes, list updates, transitions and teardown as applicable.

| Symptom | Check |
| --- | --- |
| Load fails | SlmlParseException source name, line and column; element/attribute casing, literal format, missing import or manifest name. |
| Spawn or refresh fails | Binding root, property name, null traversal, value type, required prop or condition operand. |
| Canvas invisible | DefaultVisibility, root condition, child display, opacity, layout and active lookup IDs. |
| View stops updating | Model changed on original context object, manual Refresh or subscription, exact notification property name, server log for auto-refresh exceptions. |
| Old native element handle fails | Reacquire after structural change or exit fade. |
| Wrong recipient | Match Global vs Personal template and ownership, and check reconnect/leave cleanup and personal view creation. |
