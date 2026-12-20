# SLML language reference

[Documentation home](README.md)

## Document structure

A spawnable `.slml` document uses XML markup with one `Canvas` root. Use unqualified, case-sensitive names for elements and attributes. Quoted attribute values support literal `&` and `<` alongside XML entity and character references such as `&amp;` and `&#60;`. To include the quote that delimits a value, use `&quot;` or `&apos;`. XML comments and CDATA in text bodies are supported. DTD declarations are rejected.

| Element | Where it appears | What it does |
| --- | --- | --- |
| `Canvas` | Document root | Defines the DisplayKit canvas. Children can be `Element`, `Text`, or imported component tags. |
| `Element` | Child of a container | Groups elements for layout. It accepts the same rendered children as `Canvas`. |
| `Text` | Child of a container | Displays a string. Use literal body text or the `Content` attribute. |
| `<Stylesheet Source="…" />` | Direct child of `Canvas` or a component definition | Loads class rules for the authored document. |
| `<Component Name="…" Source="…" />` | Direct child of `Canvas` or a component definition | Imports a reusable component under the specified tag name. |
| `<Component>`, `<Prop>`, `<Slot>` | In a component resource | Define the rendered root, typed inputs, and an insertion point for caller content. |

Whitespace and comments are allowed between children. Put visible text inside a `Text` element. Each `Text` is a leaf with either literal body text or a `Content` attribute. A nonblank text body is trimmed at both ends. Use `Content` for bindings or to preserve intentional leading or trailing spaces.

```xml
<Canvas DefaultVisibility="Visible" SortOrder="10">
    <Element Size.Width="280px" Flex.Direction="Column">
        <Text Id="Heading" Text.Font="RobotoBold">Server &amp; round info</Text>
        <Text Content="Round: {Global.RoundName}" />
    </Element>
</Canvas>
```

Use `DefaultVisibility="Visible"` or `"Hidden"` to set initial canvas visibility. `SortOrder` takes a signed 32-bit integer. Higher values draw above lower values. Both are literal-only settings on `Canvas`. On children, `Display.Display="None"` hides a node through layout while `sl-if` controls whether the node exists in the rendered tree. [DisplayKit canvas properties](https://github.com/northwood-studios/LabAPI/wiki/DisplayKit-ElementReference#displaycanvas)

`Id` is optional. Use an XML name without a namespace prefix and make each authored ID unique in its file, including across conditional branches. Lookups are case-sensitive. Repeated instances and component composition can produce multiple matches for one lookup ID. [Element lookups](runtime.md#find-elements-by-id)

`Class` applies whitespace-separated stylesheet class names. Dotted attributes such as `Text.FontSize` set styles inline. SLML accepts up to 128 nested levels including the canvas, and composed blueprints can contain up to 100,000 nodes before runtime loop expansion. [Style properties](slss.md#property-reference) · [Component syntax](components.md)

## Property bindings

A binding is a one-way read through dot-separated, readable public instance properties. Property names use exact casing. Field access, methods, static members, and indexers are rejected. A path through a null object resolves to null. A missing property on a non-null object produces a runtime error when the path is read.

| Root | Value |
| --- | --- |
| `Global` | The object supplied as `globalContext`. Pass the same object to several views to share data. |
| `Local` | The object supplied as `localContext` for a personal view. |
| `Player` | The recipient's LabAPI `Player` wrapper in a personal view. |
| `Props` | A component's declared prop values, available inside its definition. |
| Loop aliases | The item and optional index from an enclosing `sl-for`. A path can consist of the alias alone. |

Use `{Global.RoundName}`, `{Binding Global.RoundName}`, or `{{global.RoundName}}` to bind a whole value. The short single-brace and double-brace forms also accept the lowercase roots `global`, `local`, `player`, and `props` where those roots are available. The explicit `{Binding …}` form uses canonical root casing. In-scope aliases are matched by exact name before resolving roots.

For a style attribute, supply one whole-value binding, such as `Size.Width="{Local.PanelWidth}"`. The renderer converts the returned value to the property's type. A null style value skips the write. On an existing node, the current style stays in effect. [Style value types](slss.md#value-types)

Use `SpawnFor` when the compiled view uses `Player` or `Local` in a binding, interpolation, condition, list source, or component prop. This requirement also applies to inactive branches and short-circuited operands. [Choosing recipients](runtime.md#choose-the-recipient)

### Text and interpolation

Only the `Content` attribute supports mixing text and bindings or adding a format suffix to a path.

```xml
<Text Content="{Player.DisplayName}" />
<Text Content="Health: {Player.Health:F0} / {{global.MaxHealth}}" />
<Text Content="{}{Global.RoundName}" />
<Text><![CDATA[Literal {braces} & XML-sensitive characters]]></Text>
```

`Content` accepts strings, booleans, characters, and scalars implementing `IFormattable`. A format suffix starts with `:` followed by one ASCII letter and up to two precision digits, such as `F2` or `D3`. It requires an `IFormattable` value and uses invariant culture.

A null whole-value binding clears the text. Inside interpolation, a null part contributes an empty string. Prefix the entire attribute value with `{}` to keep braces literal. The third example displays `{Global.RoundName}` verbatim.

## Conditional rendering

Use `sl-if` to begin a conditional chain. An adjacent sibling can continue it with `sl-if-else` or close it with `sl-else=""`. The first true branch renders. XML comments, whitespace, and top-level stylesheet or component import declarations are ignored when locating the previous sibling. An ordinary rendered sibling ends the chain.

```xml
<Canvas sl-if="Global.HudEnabled">
    <Text sl-if="Local.Target != null && Local.Target.Score >= 10">Qualified</Text>
    <Text sl-if-else="Local.Target != null">In progress</Text>
    <Text sl-else="">Waiting for a target</Text>
</Canvas>
```

`Canvas` accepts only `sl-if`. `Element`, `Text`, and imported component tags accept one conditional directive per node. `sl-if` and `sl-if-else` require a nonempty expression. `sl-else` takes an empty or whitespace-only value. A false canvas condition leaves a live view handle that can create the canvas on a later refresh.

### Condition expressions

Write expressions directly in the attribute, for example `sl-if="Local.Ready && Local.Score < 10"`. XML-escaped operators are also supported. A single path also accepts the `{Global.HudEnabled}` form. Use `{Binding Global.HudEnabled}` or `{{global.HudEnabled}}` to wrap a condition. The explicit binding and double-brace wrappers can also enclose a compound expression.

| Operators, highest precedence first | Operands and result |
| --- | --- |
| `!` | Negates a boolean. |
| `<`, `<=`, `>`, `>=` | Compare numbers. |
| `==`, `!=` | Compare compatible numbers, strings, booleans, or enums. Any value can be compared with `null`. |
| `&&` | Boolean AND. Evaluates the right side only when the left side is true. |
| <code>&#124;&#124;</code> | Boolean OR. Evaluates the right side only when the left side is false. |

Use parentheses to group expressions. Literals include `true`, `false`, `null`, invariant decimal numbers such as `-2.5e1`, and single- or double-quoted strings. String escapes are `\\`, `\'`, `\"`, `\n`, `\r`, and `\t`.

String equality is ordinal and case-sensitive. Compare an enum with a value of the same enum type or with its exact quoted member name, as in `Local.Status == 'Ready'`. Numbers must be finite and convertible to `decimal`. The final result and all evaluated logical operands must be booleans. Guard optional paths with a null comparison before reading them as booleans or numbers.

Access to model data uses the same property paths as bindings. The expression parser accepts up to 128 nested expressions and 256 binary operators. Compilation validates markup in every branch. At runtime, inactive subtrees and skipped branches are left unevaluated.

## List rendering

Use `sl-for="item in path"` or `sl-for="(item, index) in path"` on an `Element`, `Text`, or component invocation. The right-hand side is a bare property path or an enclosing loop alias. It must resolve to a finite synchronous `IEnumerable` other than a string. A null or empty collection produces zero instances.

```xml
<Canvas>
    <Element sl-for="team in Global.Teams">
        <Text Content="{team.Name}" Text.Font="RobotoBold" />
        <Text Id="ScoreRow" sl-for="(entry, index) in team.Entries"
              sl-if="entry != null && entry.IsActive"
              Content="{index}. {entry.Name}: {entry.Points:F0}" />
    </Element>
</Canvas>
```

Items render in enumeration order. The index is zero-based in the source, including null entries and entries later hidden by a condition. The item and index aliases must be distinct and start with a letter or underscore, followed by letters, digits, or underscores. Aliases are case-sensitive. The names `Global`, `Local`, `Player`, `Props`, `true`, `false`, and `null` are reserved. A lowercase alias such as `player` can shadow a lowercase root shortcut while `Player` still resolves to the recipient.

The repeated node and its descendants can use the new aliases. A nested loop source sees only enclosing aliases, and its own aliases can shadow outer ones after the source resolves. A condition on the repeated node runs once per item. To select between multiple branches per item, put the sibling chain inside a repeated container. Conditional chains must stay within one sibling scope and cannot continue across a repeated sibling.

Refresh the view after changing list membership or item properties. Subscribed views observe `INotifyCollectionChanged` on evaluated list sources and `INotifyPropertyChanged` on properties read by bindings. [Refresh and subscriptions](runtime.md#refresh-data)
