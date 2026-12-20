# Reusable components

[Documentation home](README.md)

A component packages an `Element` or `Text` subtree behind a named tag. Expose typed inputs as props and use a slot when the caller should supply child markup.

## Import and invoke a component

Declare an empty import element with `Name` and `Source` directly under `Canvas` or the outer `Component` of another definition. `Name` is a case-sensitive XML name without a namespace prefix and must be unique in that document. The names `Canvas`, `Element`, `Text`, `Component`, `Prop`, `Slot`, and `Stylesheet` are reserved. `Source` is a nonempty resource reference. The import can appear before or after its uses. SLML checks imports for cycles and validates definitions even when they are unused. [Resource resolution](resources.md#resolve-a-source-reference)

In `Views/StatusHud.slml`, import the component and use its alias as a tag.

```xml
<Canvas>
    <Stylesheet Source="Hud.slss" />
    <Component Name="StatusCard" Source="Components/StatusCard.slml" />
    <StatusCard Id="RoundCard" Model="{Global.Status}" Class="compact" Size.Width="280px">
        <Text Id="RoundDetails" Content="{Global.Details}" />
    </StatusCard>
</Canvas>
```

In `Views/Components/StatusCard.slml`, declare the props, one rendered root, and an optional fallback inside the slot.

```xml
<Component>
    <Stylesheet Source="Card.slss" />
    <Prop Name="Model" Type="RoundStatus" />
    <Prop Name="Title" Type="string" Default="Round status" />
    <Prop Name="ShowStatus" Type="bool" Default="true" />

    <Element Class="card">
        <Text Id="Title" Content="{Props.Title}" Text.Font="RobotoBold" />
        <Text Id="State" Content="{Props.Model.Label}" sl-if="Props.ShowStatus" />
        <Slot>
            <Text>No additional details</Text>
        </Slot>
    </Element>
</Component>
```

The outer `Component` takes no attributes. Put `Prop`, `Stylesheet`, and component import declarations directly under it, alongside the single `Element` or `Text` root. To repeat a component, put `sl-for` on the invocation, or use it on descendants inside the definition.

## Declare props

| Attribute | Syntax |
| --- | --- |
| `Name` | Required. A unique, case-sensitive identifier starting with a letter or underscore and followed by letters, digits, or underscores. `Id` and `Class` are reserved. |
| `Type` | Required. A built-in or registered CLR type alias. Add `?` to a non-nullable value type alias for its nullable form, as in `int?`. |
| `Default` | A literal that is used when the invocation omits this prop. A prop with a default is optional. |
| `Optional` | `true` or `false`. With `true` and no literal default, an omitted value uses `default(T)`. |

Use an empty element for the declaration. A prop without `Default` or `Optional="true"` must be supplied at every invocation. The built-in aliases are `bool`, `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal`, `char`, `string`, `object`, `nint`, and `nuint`.

Strings, numeric primitives other than `nint` and `nuint`, characters, booleans, and enum members can be supplied as literals. Scalar conversion uses invariant culture and enum names use exact casing. A string can start with `{}` to escape leading braces. For object props, native integers, collections, and other model types, pass a whole-value binding such as `Model="{Global.Status}"`. A literal default follows the same literal rules.

A bound value must be assignable to the declared type. For instance, `Type="int"` requires an `int` value, and an `int?` prop accepts an `int` or null. Reference types also accept null. For optional props without a literal default, reference and nullable value types default to null and other value types use their CLR default.

Register custom aliases with `SlmlCompilationOptions.ComponentPropTypes`. An alias can name a closed CLR type that can be boxed, including interfaces, enums, and closed generic types. To use the example, define `RoundStatus` in your plugin.

```csharp
public sealed class RoundStatus
{
    public RoundStatus(string label)
    {
        Label = label;
    }

    public string Label { get; }
}
```

Load the canvas and supply the typed value when spawning the view.

```csharp
using System;
using System.Collections.Generic;
using Slml.Core.Compilation;
using Slml.DisplayKit;

var options = new SlmlCompilationOptions
{
    ComponentPropTypes = new Dictionary<string, Type>
    {
        ["RoundStatus"] = typeof(RoundStatus),
    },
};

var hud = SlmlTemplate.LoadFile(options, "Views/StatusHud.slml");
var model = new { Status = new RoundStatus("Waiting"), Details = "Next round starts soon." };
using var view = hud.SpawnGlobal(model);

var heading = view.FindElement("RoundCard.Title");
var details = view.FindElement("RoundDetails");
```

In a plugin, retain the view for as long as it should remain visible and dispose it at the end of its lifetime. [View ownership](runtime.md#own-and-dispose-views)

## Binding scope and slots

Inside a definition, use `Props.Name` in bindings, conditions, and list sources. The `Global`, `Local`, and `Player` roots are also available. To read a caller's loop item inside a definition, pass it as a prop. On an invocation, conditions, loops, prop inputs, and root style overrides use the caller's scope.

An `Element` subtree in a definition can contain one attribute-free `Slot`. An invocation with children places them there, keeping their caller-side bindings, loop aliases, imports, class rules, and IDs. An empty invocation uses the slot's fallback children. The slot adds no layout element. A component with no slot requires an empty invocation body.

## Root styles

Component classes resolve against the definition's sheets. Invocation classes resolve against the caller's sheets. During compilation, invocation classes override styles on the component root, and invocation inline styles win over those classes. Style overrides use the properties valid on the root element type. When a name matches a declared prop, the invocation attribute supplies that prop.

For the example, save this rule as `Views/Components/Card.slss`.

```css
.card {
    flex-direction: column;
    padding: 16px;
    background-color: #202020;
    color: white;
}
```

Save the caller's rule as `Views/Hud.slss`. The rendered card uses 8 pixels of padding, the component's background, and the inline width of 280 pixels. Text styles inherit through the rendered tree, including into slot content.

```css
.compact { padding: 8px; }
```

## Element IDs

An invocation's `Id` names the rendered root and prefixes IDs authored inside its definition. Nested invocations join prefixes with a dot. In the example, look up the card with `RoundCard`, its heading with `RoundCard.Title`, and the caller's slotted element with `RoundDetails`. When an invocation omits an ID, its definition's IDs inherit the enclosing prefix, if any. Use `FindElements(id)` when a lookup ID can occur several times.

## Publish an embedded library

Embed the component and its dependencies using stable manifest names. Give resources slash-separated names such as `Controls/StatusCard.slml` and `Controls/Card.slss` to keep relative references working.

For custom prop types, declare aliases in the assembly that contains the components. This example declares the `RoundStatus` alias in `Acme.Hud.dll`.

```csharp
using Slml.Core.Compilation;

[assembly: SlmlPropTypeAlias("RoundStatus", typeof(Acme.Hud.RoundStatus))]
```

Consumers can import the component with `Source="assembly:Acme.Hud:Controls/StatusCard.slml"`. Type lookup checks built-in aliases first, then aliases declared by the assembly containing the component, then the consumer's `ComponentPropTypes`. Assembly-declared aliases also apply to components reached through relative imports in that assembly. [Cross-assembly resources](resources.md#resolve-a-source-reference)
