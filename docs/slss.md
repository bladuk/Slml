# SLSS language reference

[Documentation home](README.md)

SLSS is the stylesheet syntax for SLML. A `.slss` file defines reusable class rules whose properties map to DisplayKit styles.

## Rules and classes

Load stylesheets with `<Stylesheet Source="…" />` directly under a `Canvas` or component definition. A declaration takes one nonempty `Source` attribute and an empty body. Give an element one or more whitespace-separated class names with `Class`. [Resource loading](resources.md)

```xml
<Canvas>
    <Stylesheet Source="Hud.slss" />
    <Element Class="compact panel" Spacing.PaddingLeft="12px">
        <Text Class="heading">Round status</Text>
    </Element>
</Canvas>
```

```css
/* Shared panel layout */
.panel {
    width: 300px;
    padding: 16px;
    background: #202020;
    border-radius: 8px;
    color: white;
}

.heading {
    font-family: roboto-bold;
    font-size: 24px;
}

.compact {
    padding: 8px
}
```

Each rule selects one class with `.class-name`. Class names start with an ASCII letter or underscore, followed by ASCII letters, digits, underscores, or hyphens. Class names and lowercase property names are case-sensitive. Inside the braces, write `property: value;`. The last declaration in a rule may omit its semicolon. Use literal values and `/* … */` comments. Ordinary values are single tokens. Transition declarations have their own multi-token syntax. An unknown class, unknown property, or invalid value causes a compile error. SLSS supports the class selectors and properties listed here; use nested flex containers and margins for layout and spacing.

## Cascade and inheritance

For a node with multiple matching classes, the last declaration for each property in stylesheet order wins. In the example, `.compact` sets padding to 8 pixels because its rule comes after `.panel`, regardless of their order in the `Class` attribute. Declared sheets are read in document order, followed by programmatic overrides.

Inline SLML attributes have priority over class declarations. Shorthands in SLSS set their sides or corners individually, so the example's inline `Spacing.PaddingLeft="12px"` changes the left side to 12 pixels while the other sides use 8 pixels.

When a stylesheet is loaded or the canvas imports components, SLML passes missing `Text.*` properties down the rendered tree. A child with a class or inline declaration for a text property uses its own winning declaration. The example's heading inherits white from the panel. Inherited bindings follow the view's normal refresh rules. Component definitions and call sites resolve their classes in their own stylesheets. [Component styling](components.md#root-styles)

## Value types

| Type | Inline SLML literal | SLSS literal |
| --- | --- | --- |
| Number | Finite, invariant, unitless number, for example `0.75`. | Same. |
| Pixel number | Finite, invariant, unitless number interpreted as pixels. | Number with optional `px`, for example `2px`. |
| Length | Number in pixels, number with `px`, or percentage, for example `24`, `24px`, or `50%`. | Same. |
| Color | `#RRGGBB` or `#RRGGBBAA`. Six-digit hex is opaque. | Same hex forms or a named color. |
| Enum | Exact name, for example `RowReverse`. | Exact name or lowercase hyphenated alias, for example `row-reverse`. `nowrap` also maps to `NoWrap`. |

The SLSS named colors are case-insensitive. The set is `aqua`, `black`, `blue`, `fuchsia`, `gray`, `green`, `lime`, `maroon`, `navy`, `olive`, `purple`, `red`, `silver`, `teal`, `white`, `yellow`, and `transparent`.

Bind a style by setting its inline SLML attribute to a whole-value binding. Numeric styles accept CLR numbers or invariant numeric strings. Lengths also accept `SlmlStyle.Length`, Unity `Length`, and the pixel and percentage strings above. Colors accept hex strings, `SlmlStyle.Color`, and Unity `Color` or `Color32`. Enum bindings accept an exact name or a defined member of the corresponding enum. The adapter also accepts matching Unity style wrappers such as `StyleFloat`, `StyleLength`, `StyleColor`, and `StyleEnum<T>` for the corresponding style properties.

## Property reference

The tables list the full SLSS property names and their inline SLML equivalents. Unspecified styles use DisplayKit defaults or inherited text styles where applicable.

### Display, position, flex, and alignment

| SLSS | SLML | Value |
| --- | --- | --- |
| `opacity` | `Display.Opacity` | Number. Use `0` for transparent and `1` for opaque. |
| `display` | `Display.Display` | `Flex`, `None`. Apply to children. Set initial canvas visibility with `DefaultVisibility`. |
| `visibility` | `Display.Visibility` | `Visible`, `Hidden` |
| `overflow` | `Display.Overflow` | `Visible`, `Hidden` |
| `position` | `Position.Position` | `Relative`, `Absolute` |
| `top`, `right`, `bottom`, `left` | `Position.Top`, `Position.Right`, `Position.Bottom`, `Position.Left` | Length |
| `flex-basis` | `Flex.Basis` | Length |
| `flex-shrink`, `flex-grow` | `Flex.Shrink`, `Flex.Grow` | Number |
| `flex-direction` | `Flex.Direction` | `Column`, `ColumnReverse`, `Row`, `RowReverse` |
| `flex-wrap` | `Flex.Wrap` | `NoWrap`, `Wrap`, `WrapReverse` |
| `align-items`, `align-self`, `align-content` | `Align.AlignItems`, `Align.AlignSelf`, `Align.AlignContent` | `Auto`, `FlexStart`, `Center`, `FlexEnd`, `Stretch` |
| `justify-content` | `Align.JustifyContent` | `FlexStart`, `Center`, `FlexEnd`, `SpaceBetween`, `SpaceAround`, `SpaceEvenly` |

### Size and spacing

| SLSS | SLML | Value |
| --- | --- | --- |
| `width`, `height` | `Size.Width`, `Size.Height` | Length |
| `min-width`, `min-height` | `Size.MinWidth`, `Size.MinHeight` | Length |
| `max-width`, `max-height` | `Size.MaxWidth`, `Size.MaxHeight` | Length |
| `margin-top`, `margin-right`, `margin-bottom`, `margin-left` | `Spacing.MarginTop`, `Spacing.MarginRight`, `Spacing.MarginBottom`, `Spacing.MarginLeft` | Length |
| `padding-top`, `padding-right`, `padding-bottom`, `padding-left` | `Spacing.PaddingTop`, `Spacing.PaddingRight`, `Spacing.PaddingBottom`, `Spacing.PaddingLeft` | Length |
| `margin`, `padding` | The four corresponding `Spacing.*` attributes | One length for all four sides |

### Background and border

| SLSS | SLML | Value |
| --- | --- | --- |
| `background`, `background-color` | `Background.Color` | Color |
| `border-color` | `Border.Color` | One color for all four sides |
| `border-top-color`, `border-right-color`, `border-bottom-color`, `border-left-color` | `Border.TopColor`, `Border.RightColor`, `Border.BottomColor`, `Border.LeftColor` | Color |
| `border-width` | `Border.Width` | One pixel number for all four sides |
| `border-top-width`, `border-right-width`, `border-bottom-width`, `border-left-width` | `Border.TopWidth`, `Border.RightWidth`, `Border.BottomWidth`, `Border.LeftWidth` | Pixel number |
| `border-radius` | `Border.Radius` | One length for all four corners |
| `border-top-left-radius`, `border-top-right-radius`, `border-bottom-right-radius`, `border-bottom-left-radius` | `Border.TopLeftRadius`, `Border.TopRightRadius`, `Border.BottomRightRadius`, `Border.BottomLeftRadius` | Length |

Within one SLML tag, choose either the inline shorthand or its individual attributes for each of border color, width, and radius. SLSS shorthands work alongside individual declarations under the normal cascade.

### Text

| SLSS | SLML | Value |
| --- | --- | --- |
| `font-family` | `Text.Font` | A font name from the list below |
| `font-style` | `Text.FontStyle` | `Normal`, `Bold`, `Italic`, `BoldAndItalic` |
| `text-align` | `Text.Align` | `UpperLeft`, `UpperCenter`, `UpperRight`, `MiddleLeft`, `MiddleCenter`, `MiddleRight`, `LowerLeft`, `LowerCenter`, `LowerRight` |
| `white-space` | `Text.Wrap` | `Normal`, `NoWrap`, `Pre`, `PreWrap` |
| `text-overflow` | `Text.Overflow` | `Clip`, `Ellipsis` |
| `font-size` | `Text.FontSize` | Length |
| `letter-spacing`, `word-spacing`, `paragraph-spacing` | `Text.LetterSpacing`, `Text.WordSpacing`, `Text.ParagraphSpacing` | Length |
| `text-outline-width` | `Text.OutlineWidth` | Pixel number |
| `color`, `text-outline-color` | `Text.Color`, `Text.OutlineColor` | Color |

- `Default`, `LiberationSans`
- `RobotoRegular`, `RobotoItalic`, `RobotoBold`, `RobotoBoldItalic`, `RobotoLight`, `RobotoLightItalic`, `RobotoMedium`, `RobotoMediumItalic`, `RobotoThin`, `RobotoThinItalic`
- `RobotoMonoRegular`, `RobotoMonoItalic`, `RobotoMonoBold`, `RobotoMonoBoldItalic`, `RobotoMonoLight`, `RobotoMonoLightItalic`, `RobotoMonoMedium`, `RobotoMonoMediumItalic`, `RobotoMonoThin`, `RobotoMonoThinItalic`

## Transitions

Declare timings in SLSS or as literal SLML attributes. Each declaration applies to its own element. An inline transition declaration replaces the class declaration for the same attribute.

| SLSS | SLML | Value |
| --- | --- | --- |
| `transition` | `Transition` | Comma-separated `property duration [easing]` entries, or `none` |
| `transition-enter` | `Transition.Enter` | `duration [easing]`, or `none` |
| `transition-exit` | `Transition.Exit` | `duration [easing]`, or `none` |

Use nonnegative durations in `ms` or `s`, such as `250ms` or `0.25s`. Easing names are `ease` (the default), `linear`, `ease-in`, `ease-out`, and `ease-in-out`. Use `0ms` for an immediate result and `none` to clear an entire declaration supplied by a class or component.

```css
.fill {
    height: 10px;
    background: #4C92D9;
    transition: width 250ms ease-out, background-color 150ms linear;
}

.notice {
    transition-enter: 180ms ease-out;
    transition-exit: 120ms ease-in;
}
```

```xml
<Canvas>
    <Stylesheet Source="Hud.slss" />
    <Element Class="fill" Size.Width="{Global.FillWidth}" />
    <Text Class="notice" sl-if="Global.ShowNotice">Round starting</Text>
</Canvas>
```

Save the rules as `Hud.slss`. Set `Global.FillWidth` to a percentage string such as `"40%"` and `Global.ShowNotice` to a boolean. Changing either and refreshing the view starts the corresponding transition.

### Style changes

In a transition list, use SLSS property names even in an inline attribute, for example `Transition="width 250ms ease-out"`. The last entry that matches a property wins. Use `all` to match interpolable styles, or name specific number, pixel number, length, or color properties from the tables. A shorthand such as `margin` matches all of its fields. The first usable value applies immediately. Later changes interpolate numbers, color channels, and lengths with the same units. Discrete values and changes between length units apply immediately. A new value during a transition starts from the currently displayed value.

### Enter and exit fades

An enter fade starts at zero opacity and animates to the element's normal opacity, including on initial spawn. An exit fade starts when a branch or loop instance is removed. Outgoing elements fade at their previous positions before the replacement layout mounts. Lookups drop departing elements when the fade begins and include new elements once they mount. If an element returns during its exit, it fades back from its current opacity. Moving a repeated item preserves animation progress for the same item identity.

Active animations are sampled on game updates up to 30 times per second. They continue after the binding subscription is stopped. Disposing the view removes its canvas immediately. [Structural refresh and lookup](runtime.md#structural-changes)
