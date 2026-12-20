# Stock components and toasts

[Documentation home](README.md)

`Slml.Components.dll` contains ready-made controls. Deploy it in the LabAPI dependencies directory alongside `Slml.dll` and `Slml.Core.dll`. Reference it in your plugin project when your C# code uses its types, including `ProgressBarValue`, `AlertTone`, and `ToastPosition`.

## Import stock controls

Load stock controls from the assembly in either disk or embedded canvases. Give each import a tag name with `Name`. SLML discovers the library's resources and prop aliases when resolving the import.

```xml
<Canvas DefaultVisibility="Visible">
    <Component Name="Card" Source="assembly:Slml.Components:Controls/Card.slml" />
    <Component Name="ProgressBar" Source="assembly:Slml.Components:Controls/ProgressBar.slml" />
    <Component Name="Alert" Source="assembly:Slml.Components:Controls/Alert.slml" />
    <Component Name="Separator" Source="assembly:Slml.Components:Controls/Separator.slml" />
    <Component Name="Badge" Source="assembly:Slml.Components:Controls/Badge.slml" />

    <Card Title="Objective" Size.Width="280px">
        <Badge Text="In progress" />
        <ProgressBar Id="ObjectiveProgress" Progress="{Global.Progress}" Label="Percentage" />
        <Separator />
        <Alert Tone="Warning" Message="Check the timer." />
    </Card>
</Canvas>
```

| Control | Props | Child content |
| --- | --- | --- |
| `Card` | Optional string `Title`. | A slot for the card body. |
| `ProgressBar` | Required `Progress` of type `ProgressBarValue`. `Label` is `None` (default), `Percentage`, or `Range`. `LabelPlacement` is `Center` (default) or `Above`. | Empty body. |
| `Alert` | Optional strings `Title` and `Message`. `Tone` is `Info` (default), `Success`, `Warning`, or `Error`. | A slot below the title and message. |
| `Toast` | Optional strings `Title` and `Message`, with the same `Tone` values as `Alert`. | Empty body. Includes enter and exit fades. |
| `Separator` | A horizontal divider with no props. | Empty body. |
| `Badge` | Required string `Text`. | Empty body. |

All six accept root style overrides. Card and alert headings are omitted when the title is null or empty. An alert also omits an empty or null message. For enum bindings, use `ProgressLabelMode` for `Label`, `ProgressLabelPlacement` for `LabelPlacement`, and `AlertTone` for `Tone`. [Component props and overrides](components.md)

For explicit registration, `StandardComponents.Register(options)` adds the stock assembly and type aliases to the options object and returns it. You can also call `StandardComponents.Register()` to create options with those registrations.

## Drive a progress bar

Pass a `ProgressBarValue` in the viewmodel. With the markup above saved as `Views/Objective.slml`, this displays a half-filled bar with a `50%` label.

```csharp
using Slml.Components;
using Slml.DisplayKit;

var hud = SlmlTemplate.LoadFile("Views/Objective.slml");
var model = new { Progress = new ProgressBarValue(30, minimum: 10, maximum: 50) };
var view = hud.SpawnGlobal(model);
```

The default range is 0–100. The value and endpoints must be finite, and the maximum must exceed the minimum. The fill and percentage clamp to the endpoints. A range label uses the original reading, for example `30 (10–50)`. A null reading hides the bar. To change progress while a view is open, use a writable model property, replace the immutable `ProgressBarValue`, and refresh the view or raise the property's change notification.

## Show notifications with ToastManager

Keep one `Slml.DisplayKit.Runtime.ToastManager` in a plugin field and call it from game-thread handlers.

```csharp
using System;
using Slml.Components;
using Slml.DisplayKit.Runtime;

var toasts = new ToastManager();
toasts.ShowGlobal("The round is starting.", title: "Server");
toasts.ShowFor(player, "You received 10 XP.", tone: AlertTone.Success,
    duration: TimeSpan.FromSeconds(4), position: ToastPosition.TopRight);
```

`ShowGlobal` uses a shared canvas. `ShowFor` requires a connected player. The message must have non-whitespace content, and the optional duration must be positive. Duration is measured from mounting until the exit fade begins and defaults to three seconds.

Global toasts default to `TopCenter`. Personal toasts default to `BottomRight`. Both methods accept any of these `ToastPosition` values.

| Screen row | Left | Center | Right |
| --- | --- | --- | --- |
| Top | `TopLeft` | `TopCenter` | `TopRight` |
| Middle | `CenterLeft` | `Center` | `CenterRight` |
| Bottom | `BottomLeft` | `BottomCenter` | `BottomRight` |

The global queue and each player's personal queue advance independently. Each holds one active toast and up to 16 waiting messages. A waiting toast mounts at its own position after the previous exit fade finishes. Adding to a full queue throws `InvalidOperationException`.

Call `DestroyFor(player.NetworkId)` on player leave, `Clear()` to close all current toasts and empty queues at a round reset, and `Dispose()` when the plugin disables.

## Place a toast in a custom layout

Import `Controls/Toast.slml` and control its visibility through your model. A refresh after changing `Global.ShowNotice` shows or hides it with the stock fades.

```xml
<Canvas>
    <Component Name="Toast" Source="assembly:Slml.Components:Controls/Toast.slml" />
    <Toast sl-if="Global.ShowNotice" Title="Server" Message="Round starting." />
</Canvas>
```

The stock toast uses a 180 ms enter fade and a 150 ms exit fade. Change timings on the invocation with `Transition.Enter` and `Transition.Exit` as needed. [Transition syntax](slss.md#transitions)
