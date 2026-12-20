# SLML and SLSS authoring

## Markup and bindings

| Syntax | Meaning |
| --- | --- |
| `<Canvas DefaultVisibility="Visible" SortOrder="10">` | The single spawnable document root. Higher sort orders draw above lower ones. These two attributes are literal-only. |
| `<Stylesheet Source="Hud.slss" />` | Load class rules from a resource. |
| `<Element Class="panel compact">` | Group rendered children and apply space-separated classes. |
| `<Text Id="Heading">Round status</Text>` | Display literal, trimmed body text. |
| `<Text Content="{Global.RoundName}" />` | Read a property. A null value clears text. |
| `<Text Content="Score: {Local.Score:D3}" />` | Interpolate scalars. Formats use invariant culture, one ASCII letter and up to two digits. |
| `<Text Content="{}{literal braces}" />` | Display literal braces. |
| `Size.Width="{Local.FillWidth}"` | Bind an entire style value. Null skips the style write. |

Use unqualified XML names and quoted attributes. SLML supports literal `&` and `<` inside quoted attributes as well as their XML entity forms. Escape delimiter quotes with `&quot;` or `&apos;`. Comments and CDATA text are supported. Authored IDs must be unique XML names within the file, including across alternative branches.

The canonical binding forms are `{Global.Property}`, `{Binding Global.Property}`, and `{{global.Property}}`. Paths may traverse readable public instance properties. They cannot call methods, index collections, access fields, or perform arithmetic. A null intermediate resolves to null. A missing property is an evaluation error.

| Root | Source |
| --- | --- |
| `Global` | Object passed as `globalContext`. |
| `Local` | Object passed as `localContext` in a personal view. |
| `Player` | Recipient's LabAPI Player wrapper in a personal view. |
| `Props` | Declared component prop values inside a definition. |
| Loop alias | Current item or source index inside a repeated subtree. |

### Conditions and loops

```xml
<Element sl-for="(entry, index) in Global.Entries">
    <Text Content="{index}: {entry.Name}" sl-if="entry != null" />
    <Text sl-if-else="Global.ShowMissing">Unavailable</Text>
    <Text sl-else="">—</Text>
</Element>
```

- Expressions support `!`, `&&`, `||`, `==`, `!=`, `<`, `<=`, `>`, `>=`, parentheses, paths, and boolean, numeric, string and null literals. Write conditions as bare expressions, such as `sl-if="Local.Target != null && Local.Target.Health > 0"`. Enum comparisons accept exact member names in quotes.
- Conditional siblings use `sl-if`, adjacent `sl-if-else`, and optional `sl-else=""`. The first true branch renders. Canvas supports only `sl-if`; a false canvas condition leaves a live view that can mount again.
- `sl-for="entry in Global.Entries"` and the indexed form iterate a finite synchronous `IEnumerable` in source order. Null or empty sources produce zero instances. The zero-based index includes entries hidden by a condition. Filter and sort in C#.
- A condition on a repeated node runs for each item. For multiple branches per item, put the sibling chain inside a repeated container as shown. A loop source can access enclosing aliases. A repeated node introduces its own aliases for its condition, bindings and descendants.

## Styles and layout

SLSS accepts one class selector per rule, literal property values, and `/* comments */`. Use lowercase property names, literal lengths/colors/enums, and semicolon-separated declarations. Use separate side declarations for asymmetric spacing. Ordinary property values are single tokens.

```css
.canvas {
    flex-direction: column;
    align-items: flex-end;
    justify-content: flex-start;
    padding: 16px;
}
.panel {
    width: 280px;
    max-width: 90%;
    background: #142033ED;
    border-radius: 8px;
    padding: 12px;
    color: #E5EDF9;
    font-size: 15px;
}
.row {
    flex-direction: row;
    align-items: center;
    justify-content: space-between;
    margin-bottom: 4px;
}
.title {
    font-family: roboto-bold;
    font-size: 18px;
    margin-bottom: 6px;
}
```

Attach class names with `Class="panel compact"`. Later matching declarations in stylesheet order win per property, regardless of class order in the attribute. Inline styles override classes. Missing text styles inherit down rendered descendants when stylesheets or components are used. With `flex-direction: column`, align-items controls horizontal positioning and justify-content controls vertical positioning. With rows, these axes swap.

### Property map

| SLSS | Inline SLML | Values |
| --- | --- | --- |
| `flex-direction` | `Flex.Direction` | Column, Row, ColumnReverse, RowReverse |
| `flex-basis`, `flex-grow`, `flex-shrink` | `Flex.Basis`, `Flex.Grow`, `Flex.Shrink` | Length, number, number |
| `flex-wrap` | `Flex.Wrap` | NoWrap, Wrap, WrapReverse |
| `align-items`, `align-self`, `align-content` | `Align.AlignItems`, `Align.AlignSelf`, `Align.AlignContent` | Auto, FlexStart, Center, FlexEnd, Stretch |
| `justify-content` | `Align.JustifyContent` | FlexStart, Center, FlexEnd, SpaceBetween, SpaceAround, SpaceEvenly |
| `width`, `height`, `min-width`, `max-width`, `min-height`, `max-height` | `Size.Width`, `Size.Height`, `Size.MinWidth`, `Size.MaxWidth`, `Size.MinHeight`, `Size.MaxHeight` | Length |
| `margin`, `padding`, and their side variants | `Spacing.MarginTop`, `Spacing.PaddingLeft`, etc. | Length. SLSS shorthand takes one value for all four sides. |
| `position`, `top`, `right`, `bottom`, `left` | `Position.Position`, `Position.Top`, `Position.Right`, `Position.Bottom`, `Position.Left` | Relative, Absolute; offsets are lengths |
| `background` or `background-color` | `Background.Color` | Color |
| `border-color`, `border-width`, `border-radius` | `Border.Color`, `Border.Width`, `Border.Radius` | Color, pixel number, length |
| `opacity`, `display`, `visibility`, `overflow` | `Display.Opacity`, `Display.Display`, `Display.Visibility`, `Display.Overflow` | 0–1, Flex/None (children), Visible/Hidden, Visible/Hidden |
| `font-family`, `font-style` | `Text.Font`, `Text.FontStyle` | DisplayKit font; Normal, Bold, Italic, BoldAndItalic |
| `font-size`, `color` | `Text.FontSize`, `Text.Color` | Length, color |
| `text-align` | `Text.Align` | UpperLeft, MiddleCenter, LowerRight, and other vertical/horizontal combinations |
| `white-space`, `text-overflow` | `Text.Wrap`, `Text.Overflow` | Normal, NoWrap, Pre, PreWrap; Clip, Ellipsis |
| `letter-spacing`, `word-spacing`, `paragraph-spacing` | `Text.LetterSpacing`, `Text.WordSpacing`, `Text.ParagraphSpacing` | Length |
| `text-outline-width`, `text-outline-color` | `Text.OutlineWidth`, `Text.OutlineColor` | Pixel number, color |

Inline enum literals use the exact PascalCase names above. In SLSS use exact names or lowercase hyphenated equivalents like `flex-start`. Lengths accept bare pixels, `24px` or `50%`. Pixel numbers (such as border width) accept `2` inline and `2px` or `2` in SLSS. Colors accept `#RRGGBB` and `#RRGGBBAA` (alpha last); SLSS also accepts standard basic named colors such as white and transparent. Use invariant decimal points.

For inline border overrides, choose shorthand or specific sides/corners for each property family. SLSS allows both in declaration order. Supported fonts include Default, LiberationSans, and the Roboto and RobotoMono families with Regular, Bold, Italic, Light, Medium, Thin and supported italic variants.

### Dynamic styles and transitions

Return numbers, supported enum names or values, length strings such as `"45%"`, or hex colors from model properties. For rapidly changing progress, change the width on an existing fill element rather than replacing that element. `Display.Display="None"` hides a child without removing it from the authored tree. A false `sl-if` removes it structurally.

```css
.fill {
    height: 8px;
    background-color: #58B6DF;
    transition: width 180ms ease-out, background-color 120ms linear;
}
.notice {
    transition-enter: 150ms ease-out;
    transition-exit: 120ms ease-in;
}
```

Inline equivalents are `Transition="width 180ms ease-out"`, `Transition.Enter="150ms ease-out"`, and `Transition.Exit="120ms ease-in"`. Durations use nonnegative `ms` or `s`; easings are ease, linear, ease-in, ease-out, ease-in-out. Use `none` to clear. The first style value applies immediately, and later numeric, color and same-unit length changes interpolate. Exiting elements fade before a replacement tree mounts. Fades delay structural lookup changes for new elements, while outgoing elements disappear from lookup when their exit begins.

## Custom components

Save a reusable definition as `Components/Metric.slml`.

```xml
<Component>
    <Prop Name="Label" Type="string" />
    <Prop Name="Value" Type="string" />
    <Element Flex.Direction="Row" Align.JustifyContent="SpaceBetween">
        <Text Content="{Props.Label}" />
        <Text Content="{Props.Value}" Text.Font="RobotoBold" />
    </Element>
</Component>
```

Import it directly under the canvas with `<Component Name="Metric" Source="Components/Metric.slml" />`, then use `<Metric Label="Round time" Value="{Global.RoundTime}" />`. Here RoundTime is a display-ready string. Definitions use one Element or Text root, can import their own stylesheets and components, and can declare one attribute-free `Slot` in an Element subtree for caller children and optional fallback markup.

Props require a supplied value unless they have a literal `Default` or `Optional="true"`. Use CLR-like aliases such as `string`, `bool`, `int`, `float`, `double`, `decimal`, `object`, or registered custom aliases. Add `?` to value types for nullable props. Bound values must be assignable to the declared type; supply a whole binding for objects and collections. Register custom types using `SlmlCompilationOptions.ComponentPropTypes`, or `[assembly: SlmlPropTypeAlias("Alias", typeof(MyType))]` in the component library.

Definition classes resolve against definition stylesheets. Caller classes and inline attributes can override the root. Slot children retain caller bindings, IDs, aliases, and styles. Pass a caller loop item into the component as a prop, then access it through Props inside. Invocation IDs prefix internal IDs, such as `Card.Title`; slotted caller IDs stay in caller scope.

## Stock controls

Import with `<Component Name="Card" Source="assembly:Slml.Components:Controls/Card.slml" />`. Substitute the control name for each import. Deploy Slml.Components.dll.

| Control | Props and children |
| --- | --- |
| Card | Optional string Title; body slot. |
| Badge | Required string Text; empty body. |
| Separator | No props; empty body. |
| Alert | Optional strings Title, Message; Tone Info (default), Success, Warning, Error; body slot. |
| Toast | Same props as Alert; empty body; enter and exit fades. |
| ProgressBar | Required Progress of type Slml.Components.ProgressBarValue; Label None (default), Percentage or Range; LabelPlacement Center (default) or Above; empty body. |

`new ProgressBarValue(value, minimum: 0, maximum: 100)` requires finite endpoints and values with maximum greater than minimum. It clamps fill and percentage, and a null reading hides the control. Replace the immutable value and refresh when progress changes. For bound enum props, use `AlertTone`, `ProgressLabelMode`, and `ProgressLabelPlacement`.
