# Helio library documentation

This guide covers how to use Helio in an application. For an overview of the project, see the [main README](../README.md).

- [Project setup](#project-setup)
- [Application and windows](#application-and-windows)
- [Controls basics](#controls-basics)
- [Layout: anchoring, docking and layout panels](#layout)
- [XML layouts](#xml-layouts)
- [Data binding](#data-binding)
- [Styling and themes](#styling-and-themes)
- [Input: keyboard, mouse and touch](#input)
- [Popups, menus and message boxes](#popups-menus-and-message-boxes)
- [Controls reference](#controls-reference)
- [Targets: web, WebAssembly and Android](#targets-web-webassembly-and-android)
- [Localization](#localization)
- [Scaling, fullscreen and monitors](#scaling-fullscreen-and-monitors)
- [Frames (reusable layouts)](#frames)
- [Runtime layout loading](#runtime-layout-loading)
- [Debugging with DevTools](#debugging-with-devtools)
- [NativeAOT publishing](#nativeaot-publishing)
- [Threading rules](#threading-rules)
- [Known limitations](#known-limitations)

## Project setup

The simplest setup is **`Helio.Sdk`**: one project file for every target. It picks the right .NET SDK and Helio package from `HelioTarget`, and compiles every `*.helio.xml` in the project:

```xml
<Project Sdk="Helio.Sdk/1.1.0">
    <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
    </PropertyGroup>

    <ItemGroup>
        <!-- files the app reads (stylesheets, images, texts) reach every target -->
        <None Include="App.css;img\*.png" CopyToOutputDirectory="PreserveNewest" />
    </ItemGroup>
</Project>
```

```csharp
// Program.cs: the same on every target
new Helio.Core.HelioApp().Run(() => new MyApp.MainWindow());
```

| `HelioTarget` | Builds | Command |
|---|---|---|
| `desktop` (default) | A desktop executable (`Helio.Core`), NativeAOT on publish | `dotnet run` |
| `web` | An ASP.NET Core server that serves the app to browsers (`Helio.Web`) | `dotnet run -p:HelioTarget=web` |
| `wasm` | A static WebAssembly site in `wwwroot` (`Helio.Wasm`) | `dotnet publish -c Release -p:HelioTarget=wasm` |
| `android` | An APK (`Helio.Android`; needs the `android` workload) | `dotnet build -p:HelioTarget=android -p:AndroidSdkDirectory=<sdk>` |

Each target keeps its own `obj/<target>` and `bin/<target>` folders, so switching doesn't clash. See [Targets](#targets-web-webassembly-and-android) for what each one does with your files.

**Without the SDK.** For a desktop app, a plain project works too:

```xml
<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <OutputType>WinExe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
        <PublishAot>true</PublishAot>
    </PropertyGroup>

    <ItemGroup>
        <PackageReference Include="Helio.Core" Version="1.1.0" />
        <!-- optional: F12 inspector in debug builds -->
        <PackageReference Include="Helio.Diagnostics" Version="1.1.0" />
    </ItemGroup>
</Project>
```

`Helio.Core` brings the controls, the SDL2 renderer with its native libraries (copied to the output from `runtimes/<rid>/native/`), and the layout generator. Set `<HelioLayouts>false</HelioLayouts>` if you'd rather list your layouts as `AdditionalFiles` yourself. To build the packages yourself, run `make nuget` (or `dotnet pack Helio.sln -c Release -o <folder>`) and add the folder as a package source in a `nuget.config`.

**Against the source.** Inside this repository, samples import the SDK by path and set `HelioRepoRoot`, which switches the packages to project references; see `Samples/HelioPos/HelioPos.csproj`.

| Package | Use it for |
|---|---|
| `Helio.Sdk` | One app project for every target. |
| `Helio.Core` | Desktop apps: `HelioApp`, `HelioRuntime`. It brings in `Helio.Controls` and `Helio.Rendering`. |
| `Helio.Controls` | Custom controls and libraries. It doesn't depend on SDL. |
| `Helio.Android` | The Android host. |
| `Helio.Web` | Serving an app to browsers from ASP.NET Core. |
| `Helio.Wasm` | Running an app in the browser on WebAssembly. |
| `Helio.Diagnostics` | DevTools in debug builds. |

## Application and windows

```csharp
using Helio.Core;

new HelioApp().Run(() => new MainWindow());
```

`HelioApp.Run` opens the window and runs the event loop on the calling thread until every window is closed. Pass a factory (`() => new MainWindow()`) rather than a window: the `web` target makes one window per browser tab. `Run(window)` also works on the desktop, Android and WebAssembly. On macOS it must be the main thread. For more control, use `HelioRuntime` directly: `Open(window)`, `Run()`, or `Start()` + `Join()` to run it on its own thread, and `Stop()`. Unhandled exceptions go to `HelioRuntime.UnhandledException`; with no subscriber they stop the runtime.

`Window` is the root of a control tree. Useful members:

| Member | Meaning |
|---|---|
| `Title`, `Size`, `Position` | `Position` is the screen position. |
| `ShowWindow(other)` | Opens another native window. Only an open window can do this. |
| `Close()` | Asks the window to close, like its close button. |
| `Closing` | `CancelEventArgs`; set `Cancel` to keep the window open, e.g. for unsaved changes. Windows it owns are asked first. |
| `Closed` | Raised after the window closed. |
| `Owner` | Set before opening. The window stays above its owner (on Windows) and closes with it. |
| `ShowModal(dialog)` | Opens `dialog` owned by this window; input to this window is dropped while it is open. |
| `ThemeMode` | `Light`, `Dark` or `System`. |
| `Invalidate()` | Requests a frame. Only needed for changes made outside input, `Invoke` or animations. |

Helio draws only after an event, an `Invoke`, an animation or `Invalidate()`. An idle app draws nothing.

## Controls basics

Every control derives from `Control`:

- **`Position`** is relative to the parent. **`AbsolutePosition`** is relative to the window.
- **`Size`**, **`IsVisible`**, **`Enabled`** and **`Margin`** (one value for all four sides).
- **`ToolTip`** text, where `\n` breaks lines. **`Cursor`** shape.
- **`Id`** and **`StyleClass`**, used by stylesheets.
- **`ErrorText`** marks the control invalid and shows the text under it when focused.
- **`TabIndex`** and **`TabStop`** control the focus order.
- **`DataItem`** is the item an item template made the control for.

Only `Panel` and its subclasses have children: `panel.Add(control)` and `panel.Remove(control)`. `BringToFront()` and `SendToBack()` change the z-order. The last child is drawn last and hit first.

### Custom controls

Override the `protected internal virtual` hooks: `OnDraw(IRenderContext)`, `OnLayout(ITextMeasurer)`, `OnResize`, `OnMouseDown/Up/Move`, `OnClick`, `OnKeyDown`, `OnTextInput`, `OnMouseWheel` (return `false` to let the wheel bubble up), `OnGotFocus`/`OnLostFocus`, `OnCreate`/`OnDestroy`.

`IRenderContext` offers `FillRect`, `DrawRect`, `DrawLine`, `DrawText`, `MeasureText`, `PushClip`/`PopClip`, `ImageSize` and `DrawImage`. Coordinates are layout units; the renderer applies `Window.Scale`.

For a property that stylesheets can set, store a nullable field and fall back to `Styled`:

```csharp
private Color? _accent;
public Color Accent { get => _accent ?? Styled(nameof(Accent), Color.Empty); set => _accent = value; }
```

## Layout

### Anchoring

`Anchor` is a flags enum (`Top | Left` by default) with WinForms semantics:

| Anchors on an axis | When the parent resizes, the control... |
|---|---|
| Both edges | stretches |
| Only the far edge | moves |
| Neither edge | stays centered |

### Docking

`Dock` is `None`, `Top`, `Bottom`, `Left`, `Right` or `Fill`:

- Children dock in order: the first one takes the outer edge, and `Fill` takes what is left.
- Hidden children are skipped.
- Setting `Dock` resets `Anchor`, and setting `Anchor` undocks. Undocking restores the previous bounds.
- `Splitter` resizes the earlier sibling docked to the same edge.
- `SplitContainer` has two `SplitterPanel` children around a draggable bar. Its members are `Orientation`, `SplitterDistance`, `Panel1MinSize`/`Panel2MinSize` and `FixedPanel`.

### Layout panels

Layout panels place their children themselves and ignore the children's `Position`, `Anchor` and `Dock`.

- **`FlowPanel`**: `FlowDirection` (`LeftToRight`/`TopDown`), `WrapContents` and `Spacing`.
- **`GridPanel`**: either `Columns` (equal widths) or `ColumnWidths="110, *, 2*"` (fixed widths and weighted shares). Also `ColumnSpacing` and `RowSpacing`.
- Both have `Padding`, and `AutoSize` to take the size they need.
- `ItemsSource` plus `ItemTemplate` create one child per item, and remake them when the collection changes.

`ScrollPanel` scrolls its content with the wheel, drag or scrollbars. `GroupBox` and `TabControl`/`TabPage` are panels too.

## XML layouts

A `*.helio.xml` file compiles to a partial class with `InitializeComponent()`:

```xml
<Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x" xmlns:t="clr-namespace:MyApp.Controls"
        x:Class="MyApp.MainWindow" Title="Demo" Size="400,300" StylesheetFiles="Styles.css">
    <MenuBar Dock="Top">
        <MenuItem Text="&amp;File">
            <MenuItem Text="&amp;Save" Shortcut="Ctrl+S" Click="OnSave" />
        </MenuItem>
    </MenuBar>
    <TextBox x:Name="name" Position="10,40" Size="200,24" PlaceholderText="Your name" />
    <Button x:Name="ok" Text="OK" Position="290,260" Size="100,30" Anchor="Bottom,Right" IsDefault="true" Click="OnOk" />
    <t:Gauge Level="3" Position="10,80" />
</Window>
```

```csharp
namespace MyApp;

public partial class MainWindow
{
    public MainWindow() => InitializeComponent();

    private void OnOk(object? sender, EventArgs e) => Title = name.Text;
    private void OnSave(object? sender, EventArgs e) { }
}
```

The rules:

- **Elements and attributes.** An element is a control type from `Helio.Controls`, or from a `clr-namespace:` prefix for custom controls. An attribute is a public settable property, or a public event whose value is a handler method name.
- **Names and class.** `x:Name` creates a typed field, and `x:Class` is required on the root.
- **Value formats:**

  | Type | Example |
  |---|---|
  | `string` | `Text="OK"` |
  | `bool` | `Enabled="true"` |
  | `int`, `float`, `decimal` | invariant culture: `Value="2.5"` |
  | enums | case-insensitive; flags joined with `,` or `\|` |
  | `Vector2` | `"x,y"` |
  | `Color` | `#RRGGBB`, `#AARRGGBB` or a color name |
  | `KeyGesture` | `Ctrl+Shift+S` |
  | string and decimal lists | `Items="One; Two"` |

- **Child items.** Some types take child elements as items: `MenuBar`/`MenuItem` (items), `TreeView`/`TreeNode` (nodes) and `DataGrid` (columns).
- **Generated order.** Properties are set before each `Add`, so anchoring starts from the declared layout. Event handlers are subscribed last, so no handler runs during construction.
- **Errors.** They are reported as `HELIO001`–`HELIO013` diagnostics with the XML line and column.

## Data binding

Bindings are compiled to typed code; no reflection is involved. Paths start at the `x:Class` type, which needs public properties:

```xml
<TextBox Text="{Binding Customer.Name}" />
<Label Text="{Binding Total, StringFormat=C2}" />
<Label Text="{Binding Units, StringFormat='{0} units'}" />
<Button StyleClass="{Binding Selected, Converter=FamilyClass}" />
<CheckBox Checked="{Binding Path=IsActive, Mode=OneWay}" />
```

- **Change tracking.** Every `INotifyPropertyChanged` object along the path is watched, and the binding re-attaches when a link changes. A null link gives the target `""` or `default`.
- **Two-way.** A binding is two-way by default when the target has a `{Property}Changed` event (`SelectionChanged` for `Selected*`), the source has a public setter, and the value converts back. Otherwise it is one-way.
- **Formatting.** `StringFormat` uses the current culture. `Converter=Method` names a method of the `x:Class`. Both make the binding one-way.
- **Path-less bindings.** `{Binding}` with no path binds the source itself.
- **Lists.** A get-only `List<T>` target (such as `ComboBox.Items`) is kept in sync with an `INotifyCollectionChanged` source.
- **Selections.** `ListBox`, `ComboBox` and `DataGrid` `SelectedItem` bind two-way, with downcasts to your item type.

### Item templates

```xml
<FlowPanel ItemsSource="{Binding Products}" Spacing="8">
    <x:ItemTemplate>
        <Button Text="{Binding Name}" Size="130,44" Click="OnProduct" />
    </x:ItemTemplate>
</FlowPanel>
```

Bindings inside a template read from the item. Handlers stay on the `x:Class`, and a handler reads the item from `((Control)sender).DataItem`.

### Grid columns

```xml
<DataGrid ItemsSource="{Binding Lines}" FilterText="{Binding Search}">
    <DataGridTextColumn Header="Item" Width="190" Binding="{Binding Name, Mode=OneWay}" />
    <DataGridNumberColumn Header="Qty" Width="56" Minimum="1" Maximum="999" Binding="{Binding Quantity}" />
    <DataGridNumberColumn Header="Amount" Width="120" Format="C2" Binding="{Binding Total}" />
</DataGrid>
```

The row type comes from the grid's `ItemsSource` binding. A column is read-only with `Mode=OneWay`, or when the property has no public setter.

## Styling and themes

Every window applies three sources in order: the default theme (`Stylesheet.Default`), the files in `StylesheetFiles` (separated by `;`), and then `window.Stylesheets` added in code.

```css
:root { --primary: #0078D7; }
@media (prefers-color-scheme: dark) { :root { --primary: #3A96DD; } }
@media (pointer: coarse) { Button { font-size: 20; } }

.title { font-size: 20; }
.card { background-color: var(--card-blue); }
.card Label { color: #333333; }
Button.primary { background-color: var(--primary); }
Button.primary:hover { background-color: #1A88E0; }
#total { font-size: 28; }
TextBox:invalid { border-color: var(--error); }
```

**Selectors:**
- Type (it also matches subclasses), `*`, `#id` and `.class`.
- Pseudo-classes: `:hover`, `:pressed`, `:focused`, `:disabled`, `:invalid`, `:checked`, `:default`.
- Descendant combinators (a space) and comma-separated lists.

**Properties** are kebab-case names of control properties: `background-color` sets `BackgroundColor`, and `color` sets `TextColor`. Values use the layout formats.

**Precedence:** a value set in code or XML wins over the stylesheet, and the stylesheet wins over the fallback. Specificity is (id, class + pseudo-class, type), and source order breaks ties.

**Themes:** `ThemeMode` is `Light`, `Dark` or `System`, and `IsDarkMode` gives the result. `System` follows the OS setting on Windows, macOS and GNOME. Redefine the default variables (`--background`, `--surface`, `--control`, `--text`, `--accent`, ...) in a later `:root` to rebrand the theme.

**Fonts:** `Window.FontFile` is a `.ttf`/`.otf` path, relative to the app, for the window's text. An empty or unreadable path uses the default font. On the desktop, the default font is a system one (Segoe UI on Windows, DejaVu/Noto/Liberation Sans on Linux). The browser targets use the bundled Noto Sans. There is one font per window, with no bold or per-control fonts.

**Errors:** a bad stylesheet file is skipped and listed in `Window.StylesheetErrors`. `Stylesheet.Parse` throws a `StylesheetException` with the line number.

## Input

### Keyboard

**Focus:**
- Tab and Shift+Tab move focus by `TabIndex`, then by child order.
- A radio group is a single stop; the arrow keys move inside it.

**Window events and shortcuts:**
- `Window.PreviewKeyDown` sees every key first (it is skipped under a modal). Set `Handled` to stop the key there.
- `MenuItem.Shortcut="Ctrl+S"` works from anywhere in the window.
- `&` in a menu's `Text` marks its Alt access key.

**Default and cancel buttons:**
- `Button.IsDefault` is clicked by Enter, unless the focused control takes Enter (a button, a combo box or a multiline text box).
- `Button.IsCancel` is clicked by Escape.

**Shortcuts while typing:** a shortcut without Ctrl or Alt (other than F1–F12) doesn't fire while an editable `TextBox` has focus.

`Window.Modifiers` holds the modifier keys of the last key or mouse event.

### Touch

The runtime follows one finger:

- **Scrolling controls.** Over `ScrollPanel`, lists, `DataGrid` and a multiline `TextBox`, a tap clicks and a drag scrolls with inertia. Set `PansOnTouch` to change this per control.
- **Everything else.** Elsewhere, the finger acts as the left mouse button.

`Window.TouchMode = true` does two things:
- It turns on the `@media (pointer: coarse)` rules, so the default theme gets bigger fonts and rows.
- Focusing a text box shows the `OnScreenKeyboard` (a number pad for `NumericUpDown`). An `OnScreenKeyboard` placed in the layout replaces the popup keyboard.

## Popups, menus and message boxes

```csharp
window.ShowPopup(control, position, owner: button, closed: () => { });
window.ShowPopup(dialog, position, modal: true);       // dims and blocks the rest of the window
window.ShowContextMenu(items, position);
MessageBox.Show(window, "Save changes?", "Editor", MessageBoxButtons.YesNoCancel, result => { });
window.ShowToast("Saved");                             // goes away by itself, takes no input
```

**How popups close:**
- Popups form a stack: `ClosePopup(p)` also closes the ones opened after `p`.
- A press outside every popup closes them all. So do Escape and the wheel outside them.
- `persistent: true` popups stay open and let presses through to the controls below.

**Results come through callbacks.** The SDL thread can't block, so `MessageBox` gives its result through the callback instead of a return value.

## Controls reference

| Control | Key members |
|---|---|
| `Label` | `Text` (`\n` lines), `AutoSize`, `TextAlign` |
| `Button` | `Text`, `Image`, `IsDefault`, `IsCancel`, `Click` |
| `CheckBox`, `RadioButton` | `Checked`, `GroupName` (radios are exclusive per parent and group) |
| `TextBox` | `Text`, `Multiline`, `WordWrap`, `ReadOnly`, `MaxLength`, `PlaceholderText`, `KeyboardKind`, `TextChanged` |
| `NumericUpDown` | `Value`, `Minimum`, `Maximum`, `Increment`, `DecimalPlaces` or `Format="C2"`, `Culture`, `ShowButtons` |
| `MaskedTextBox` | `Mask` (WinForms chars `0 9 L ? A a &`, `\`), `RawText`, `IsMaskCompleted` |
| `DatePicker` | `Value` (`DateTime?`), `Format`, `Culture`; F4 or its button drops a calendar |
| `MonthCalendar` | `SelectedDate`, `SelectedDateChanged`, `DateSelected` |
| `ComboBox`, `ListBox` | `Items`, `SelectedIndex`, `SelectedItem`, `SelectionChanged` |
| `TreeView` | `Nodes` (`TreeNode` with `Text`, `Tag`, `IsExpanded`), `SelectedNode` |
| `DataGrid` | `ItemsSource`, `Columns`, `SelectionMode`, `ReadOnly`, `SelectedItem`, `FilterText`, `Filter`, `Refresh()`, `CellValueChanged` |
| `Slider`, `ProgressBar` | `Minimum`, `Maximum`, `Value`; `ProgressBar` has `Indeterminate` for work of unknown length |
| `Throbber` | spinning dots while something loads; hide it with `IsVisible` |
| `ToggleSwitch` | an on/off switch with the members of `CheckBox` |
| `ImageView` | `Source` (relative paths resolve against `Assets.BaseDirectory`), `Stretch` |
| `Chart` | `Kind` (`Bar`/`Line`), `Values`, `Labels`, `Title`, `Format`, `Culture` |
| `GroupBox` | `Text` caption; children dock below it |
| `Expander` | `Text` header that folds the panel, `Expanded`, `ExpandedChanged`; docked and flowing siblings close up |
| `TabControl` / `TabPage` | pages as children, `SelectedIndex`; `TabPlacement="Bottom"` makes a phone navigation bar with each page's `Image` |
| `MenuBar` / `MenuItem` | `Items`, `Text` (`-` is a separator), `Shortcut`, `Click` |

`DataGrid` columns are `DataGridTextColumn`, `DataGridNumberColumn` (`Format`, `Culture`), `DataGridCheckColumn` and `DataGridComboColumn`. For a custom column, subclass `DataGridColumn` and override `DrawCell`, `CreateEditor`, `ReadEditor` and `Compare`. In code, bind a column with `column.Bind<TRow>(get, set)`.

**`DataGrid` behavior:**
- Header clicks sort, and dragging a header edge resizes the column.
- F2, typing or clicking the current cell starts editing. Enter and Tab commit, Escape cancels.
- Only the visible rows are drawn, so 100k rows stay smooth.

## Targets: web, WebAssembly and Android

The app's code doesn't change between targets: the generator registers the right host for `HelioApp`, chosen by `HelioTarget`. What changes is how windows appear and where files live.

**Files.** Read files through paths relative to the app (`StylesheetFiles="App.css"`, `Source="img/logo.png"`, `Localization.Load("", "Strings.txt")`). Declare them as `None` items with `CopyToOutputDirectory`, and each target puts them where `Assets` finds them:

| Target | Where files go |
|---|---|
| `desktop`, `web` | Next to the executable. |
| `wasm` | Served from `wwwroot`. Files the app reads with `File` (not images or fonts) are also embedded and written into the in-memory file system at startup. Changes aren't saved. |
| `android` | Packed into the APK's `assets/helio/` and copied to the app's files on the first start after an install or update. Keep your own data somewhere else: that folder is replaced. |

### Web (`Helio.Web`)

The server runs the app; the browser only draws frames and sends input back over a WebSocket.
- **Sessions.** Each tab gets its own session, with its own UI thread and windows.
- **Windows.** The first window fills the tab. Other windows open in browser popups, and modal dialogs are centered over their owner. If the browser blocks a popup, the window is stacked in the tab instead.
- **Back.** The browser's Back button closes the top window.
- **Text.** It's measured on the server, and the browser draws with the same font files.
- **Your own server.** Without the SDK, call `app.MapHelio(() => new MainWindow())` in an ASP.NET Core app.
- **Security.** Everything the app can reach on the server, a visitor can reach through it. A file dialog, for example, browses the server's disk.

### WebAssembly (`Helio.Wasm`)

The whole app runs in the browser, with no server: publish and serve `wwwroot` as static files.
- **Windows.** Every window is stacked in the page, and modal ones are centered.
- **Size.** A minimal app is about 2.3 MB brotli, plus the 620 KB font.
- **Speed.** It runs on the .NET interpreter (no wasm AOT), so heavy screens are slower than on the desktop.
- **`index.html`.** The SDK provides a default one unless the project has its own.
- **No server.** Code that needs one (databases, local disk) has to go through HTTP.

### Android (`Helio.Android`)

The SDK generates the launcher activity, which runs your `Main` once and opens its window.
- **Windows.** Windows fill the screen, and modal ones are centered over a dimmed background.
- **Back.** Back closes the top popup, then the top window.
- **Scale.** `Window.Scale` defaults to the screen density.
- **Project properties.**
  - `ApplicationId` defaults to `dev.helio.<project name>`; set it to your own.
  - `HelioOrientation` = `Landscape` or `Portrait` locks the orientation.
  - `HelioAndroidActivity=false` turns the generated activity off, for apps that write their own `HelioActivity` subclass (see `Samples/HelioPosMobile`).
- **Running on a device.** To install a Debug build with `adb`, add `-p:EmbedAssembliesIntoApk=true -p:RuntimeIdentifier=android-arm64`.

## Localization

```csharp
Localization.Load("", "Strings.txt");        // invariant: "Key = value" lines, # comments
Localization.Load("en", "Strings.en.txt");
Localization.Culture = CultureInfo.GetCultureInfo("en");   // re-runs every {Loc} text
```

```xml
<Button Text="{Loc SaveButton}" />
```

`Localization.Get` looks the key up in the culture, then its parent cultures, then the invariant table, and returns the key itself when nothing matches. Setting `Culture` also sets the thread culture used for number and date formats.

## Scaling, fullscreen and monitors

- **`Window.Scale`** is pixels per layout unit. It defaults to `SystemScale`, which comes from the display DPI on Windows. Layout, `Size` and input stay in units.
- **`Window.FullScreen`** switches to borderless desktop fullscreen.
- **`Window.Borderless`** hides the native title bar and borders. It can change while the window is open.
- **`Window.Display`** is the monitor index. Changing it moves the window; `Host.DisplayCount` gives the number of monitors.

## Frames

A layout whose root isn't a `Window` is a reusable control, similar to Delphi's `TFrame`:

```xml
<GroupBox xmlns="urn:helio:ui" xmlns:x="urn:helio:x" x:Class="MyApp.AddressFrame" Text="Address" Size="300,120">
    <TextBox x:Name="street" Position="10,24" Size="280,24" />
</GroupBox>
```

```csharp
// declare the base here too: the generator doesn't see the partials it generates for other layouts
public partial class AddressFrame : GroupBox
{
    public AddressFrame() => InitializeComponent();
}
```

Use it as `<t:AddressFrame />` with `xmlns:t="clr-namespace:MyApp"`.

## Runtime layout loading

The designer uses `Helio.Controls.Layout` to load layouts without compiling them:

```csharp
var registry = ControlRegistry.CreateDefault();
registry.Register(() => new Gauge()).Property("Level", c => c.Level, (c, v) => c.Level = v);
LayoutDocument doc = LayoutLoader.Load(xml, registry);   // throws LayoutException with HELIO0xx code and line
string saved = LayoutWriter.Write(doc);
```

- **No evaluation.** Bindings and `{Loc}` texts are kept as text, and handlers are recorded by name but never subscribed.
- **Registry.** `ControlRegistry` is a hand-written table with typed getters and setters, so loading needs no reflection. A custom control inherits the members of its nearest registered base.

## Debugging with DevTools

```csharp
var window = new MainWindow();
DevTools.Attach(window);   // [Conditional("DEBUG")]: the call vanishes from Release builds
new HelioApp().Run(window);
```

**Keys:**
- **F12** opens or closes the DevTools window.
- **Ctrl+Shift+C** selects the control under the mouse and outlines it in the app.

**What the DevTools window shows:**
- The live control tree.
- The selected control's type, bounds, states and stylesheet values.
- Its properties, editable as text: valid text applies while you type.

Custom controls show the properties of their nearest registered base. Tools of your own can draw over a window through `Window.DrawOverlay`.

## NativeAOT publishing

```sh
dotnet publish MyApp -c Release -r win-x64
```

- **Set `PublishAot` in the csproj.** Put `<PublishAot>true</PublishAot>` in the project file and publish with `-r` only. Passing `-p:PublishAot=true` on the command line reaches the netstandard2.0 generator during restore and fails with `NETSDK1207`.
- **`vswhere.exe` on `PATH`.** It lives in `C:\Program Files (x86)\Microsoft Visual Studio\Installer`.
- **Custom controls.** Don't create controls or set properties through reflection. Register custom controls with `ControlRegistry` if the designer or the runtime loader needs them.

## Threading rules

Every SDL call and every change to the control tree must happen on the runtime thread. From other threads, use `HelioRuntime.Invoke(action)`:

```csharp
runtime.Invoke(() => status.Text = "Done");
```

`Localization` and `Assets.BaseDirectory` are static and belong to the runtime thread too.

## Known limitations

- **Accessibility and text input.** There are no UIA/AT-SPI providers and no IME composition.
- **Single values.** `Margin` and `Padding` take one value for all four sides, and `GridPanel` has no row or column spans.
- **CSS.** No `rgb()`/`rgba()` colors, inheritance, `>` or sibling combinators, or `!important`.
- **Windows-only behavior.** Owned windows stay above their owner, and DPI scale is detected automatically, only on Windows.
- **`TextBox`.** No undo, no double-click word selection, and no scrollbar in multiline mode.
- **Platform testing.** macOS arm64 hasn't run on a real Mac.
- **Browsers.** `web` sends every frame over the network, so it needs a good connection. `wasm` runs on the interpreter. Neither has IME or accessibility.

Search the source for `shortcut:` to list every known deliberate limitation.
