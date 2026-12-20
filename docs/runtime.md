# Views and updates

[Documentation home](README.md)

`SlmlTemplate` (`Slml.DisplayKit`) holds compiled markup and can spawn several independent views. A `SlmlView` (`Slml.DisplayKit.Runtime`) is the handle to one spawned canvas and its bindings. Spawn, refresh, subscribe, look up elements, and dispose on the game thread.

## Choose the recipient

| Call on a template | Audience | Model roots |
| --- | --- | --- |
| `SpawnGlobal(globalContext)` | One shared canvas for current and future players. | `Global`, plus component props and loop aliases derived from shared data. |
| `SpawnFor(player, globalContext, localContext)` | One canvas for a connected LabAPI `Player`. | `Global`, `Local`, `Player`, plus component props and loop aliases. |

Each call creates a view. Reuse the same template for several players. To share a model, pass it as `globalContext` to each call, and supply a separate `localContext` for personal state. `Player` is the receiving player. To show information about another player, such as a spectator's current target, expose that information through your own model.

`SpawnGlobal` rejects a blueprint with a `Player` or `Local` reference, including in a currently inactive branch. `SpawnFor` requires a recipient with a live client connection. Context objects are supplied at spawn time. Update the properties on those objects, or spawn a new view to use different root objects.

## Own and dispose views

For a single view, store the `SlmlView` and dispose it at the end of its lifetime. With personal views, release the player's view on leave. Round-scoped views should close when the round resets. Dispose any remaining views when the plugin disables.

For bulk cleanup, create a `Slml.DisplayKit.Runtime.ViewInstanceManager` during plugin setup and spawn through it using the template's blueprint. Here `roundModel` and `personalModel` supply the data for an existing connected `player`.

```csharp
using Slml.DisplayKit;
using Slml.DisplayKit.Runtime;

var template = SlmlTemplate.LoadFile("Views/ScoreHud.slml");
var views = new ViewInstanceManager();

SlmlView view = views.SpawnFor(template.Blueprint, player,
    globalContext: roundModel, localContext: personalModel);
```

Keep the manager in a plugin field. An instance belongs to the manager that spawned it.

| When | Call |
| --- | --- |
| Close one view | `view.Dispose()` detaches observation, stops transitions, and destroys the canvas. |
| A player leaves | `views.DestroyFor(player.NetworkId)` closes the manager's views for that player. |
| End a round-scoped set of views | `views.Clear()` closes all views and keeps the manager available for later spawns. |
| The plugin disables | `views.Dispose()` closes all views and the manager. |

The manager also provides `SpawnGlobal(template.Blueprint, globalContext)` and lookup methods that take a managed view. The [SlmlTestLab session](../Examples/SlmlTestLab/Features/TestSession.cs) demonstrates ownership of shared and personal views, round resets, and player-leave cleanup.

## Refresh data

SLML evaluates the current model at spawn. After changing data, call `view.Refresh()` on the game thread to reevaluate bindings, conditions, props, and list sources. This works with plain C# objects and with game properties that change without raising a notification.

For automatic refresh, call `view.Subscribe()` once. The first game update establishes observation and refreshes the view. The subscription tracks the notifying objects and properties read along active paths. An `INotifyPropertyChanged` event with the exact property name queues dependent work. A null or empty property name queues work for every observed property on that sender. Raise the parent property notification when replacing a nested object or a list on the model. For game properties that do not publish notifications, schedule a manual refresh or refresh from the relevant LabAPI event.

Evaluated list sources that implement `INotifyCollectionChanged`, such as `ObservableCollection<T>`, queue a refresh on collection changes. Use `INotifyPropertyChanged` on items for property changes. Notifications are coalesced and evaluated on the game update loop. Keep collection contents stable while SLML enumerates them.

For a personal score, bind `Local.Score` and expose it through a model that raises a notification when it changes.

```xml
<Canvas DefaultVisibility="Visible">
    <Text Id="Score" Content="Score: {Local.Score:D3}" />
</Canvas>
```

```csharp
using System.ComponentModel;

public sealed class ScoreHudModel : INotifyPropertyChanged
{
    private int _score;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Score
    {
        get => _score;
        set
        {
            if (_score == value)
                return;

            _score = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Score)));
        }
    }
}
```

Spawn the view with `var model = new ScoreHudModel()` and `var view = template.SpawnFor(player, localContext: model)`. After calling `view.Subscribe()`, an assignment such as `model.Score += 10` appears on the next game update. Keep the returned `IDisposable` token if you want to stop automatic refresh while keeping the canvas open. Dispose the token before subscribing again. Disposing the view also disposes its subscription.

## Find elements by ID

- `view.FindElement("Score")` returns the first active `IDisplayElement` with that case-sensitive ID, or null.
- `view.FindElements("ScoreRow")` returns a read-only snapshot of all active matches in render order. A repeated node can contribute several matches.

Lookup follows membership in the rendered tree. An element hidden by a display style is still in that tree. A false condition, a missing list instance, or an exit fade can remove it from lookup. [Component IDs](components.md#element-ids)

### Structural changes

A refresh that keeps the active structure updates existing DisplayKit elements. When a condition changes the active branches or a loop changes membership, identity, or order, SLML rebuilds the canvas for the original audience after any exit fades finish. The rebuild replaces all native element references and reapplies markup styles. Look up elements again after a structural change and put persistent display state in the model.

At each loop position, SLML compares reference items by reference and value-type items by type and value. Changing a property on the same item can update it in place as long as the active branches also stay the same. A false canvas condition leaves the view alive, with no mounted canvas once any exit fade ends. It can render again on a later refresh. [Transitions](slss.md#transitions)

## Diagnostics

| Failure | What to check |
| --- | --- |
| `SlmlParseException` while loading | Read the source name, line, and column. Check XML quoting, attribute casing, resource names, and literal types. |
| A binding, prop, condition, or list fails during spawn or refresh | Read the expression and source location in the exception. Check the model root, exact property path, and expected value type. |
| A subscribed view stops showing new values | Check the server log for automatic refresh errors. A later notification or manual `Refresh()` can retry the update. |
| A view spawns without a visible element | Check canvas visibility, active conditions, the list source, and styling. Use ID lookup to check whether the node is in the active tree. |

Spawn and manual refresh propagate evaluation errors. Automatic refresh logs them. Evaluation and conversion happen before applying the batch, so a failure at that stage preserves the prior render. Refreshing a view from inside one of its own getters is rejected.
