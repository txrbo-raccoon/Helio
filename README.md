<p align="center">
  <img src="docs/helio-logo.png" alt="Helio" width="420">
</p>


A lightweight desktop UI library for C# on top of SDL2, built for **NativeAOT**.

Helio gives you a WinForms-style control set (anchoring, docking, menus, data grid, dialogs) with a few modern pieces on top: XML layouts compiled to C#, compiled data binding, CSS-like styling with light and dark themes, touch input and High-DPI scaling. No reflection is used to build or bind the UI, so a trimmed, self-contained NativeAOT executable just works. A full sample app publishes to a 3.7 MB exe.

> **Status:** early development (version 0.1.0). The API may still change, and the packages aren't on nuget.org yet: build them with `dotnet pack`.

## Why Helio

- **NativeAOT first.** Every library project is `IsAotCompatible`. Layouts and bindings are turned into plain C# by a source generator at build time.
- **Small and fast.** It renders with SDL2, SDL2_ttf and SDL2_image only. An idle app draws nothing and uses no CPU. A screen with 60 image buttons and a 40-line grid takes about 0.9 ms per frame on the GPU renderer.
- **Familiar model.** `Anchor`, `Dock`, `Splitter`, `SplitContainer`, `TabControl`, `MenuBar` and `MessageBox` follow WinForms semantics.
- **Built for data-heavy forms and touch screens:** `DataGrid` with editing, sorting, filtering and 100k-row virtualization, `NumericUpDown` with currency formats, `MaskedTextBox`, `DatePicker`, an on-screen keyboard, kiosk fullscreen and multi-monitor.

## Features

| Area | What you get |
|---|---|
| Controls | Label, Button, CheckBox, RadioButton, TextBox (selection, clipboard, multiline), NumericUpDown, MaskedTextBox, DatePicker, MonthCalendar, ComboBox, ListBox, TreeView, DataGrid, Slider, ProgressBar, Throbber, ToggleSwitch, ImageView, Chart, GroupBox, Expander, TabControl, MenuBar, context menus, tooltips |
| Layout | Absolute positions with anchoring, docking with splitters, `FlowPanel`, `GridPanel`, `ScrollPanel`, `Margin`/`Padding`, auto-sizing |
| XML layouts | `*.helio.xml` files compiled to a partial class with `InitializeComponent()`, with diagnostics that point at the XML line |
| Data binding | `{Binding Path}` compiled to typed code, `INotifyPropertyChanged`, two-way, `StringFormat`, converters, item templates, grid columns |
| Styling | CSS-lite stylesheets: type/`#id`/`.class` selectors, pseudo-classes, variables, `@media` for dark mode and touch |
| Input | Keyboard navigation, access keys, shortcuts, default/cancel buttons, touch with inertial scrolling, on-screen keyboard |
| Windows | Multiple native windows, owned and modal windows, `Closing` confirmation, fullscreen, per-monitor DPI |
| i18n | `{Loc Key}` texts with live language switching, culture-aware number and date formatting |
| Tooling | **Balloon**, a visual designer built with Helio itself, and **DevTools**, a live inspector for debug builds |

## Quick start

Requirements: .NET 10 SDK. Windows x64 is the main tested platform. Linux x64 has been tested in WSL; macOS arm64 natives ship but have not run on a real Mac.

```sh
git clone https://github.com/txrbo-raccoon/Helio.git
cd Helio
dotnet build Helio.sln
dotnet run --project Tests/SampleHelioApp
```

A minimal window in code:

```csharp
using System.Numerics;
using Helio.Controls;
using Helio.Core;

var window = new Window { Title = "Hello", Size = new Vector2(320, 160) };
var button = new Button { Text = "Click me", Position = new Vector2(100, 60), Size = new Vector2(120, 32) };
button.Click += (_, _) => MessageBox.Show(window, "Hello from Helio", "Helio");
window.Add(button);

new HelioApp().Run(window);
```

The same window as a layout, `MainWindow.helio.xml`:

```xml
<Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x"
        x:Class="MyApp.MainWindow" Title="Hello" Size="320,160">
    <Button Text="Click me" Position="100,60" Size="120,32" Anchor="Bottom,Right" Click="OnClick" />
</Window>
```

See the **[library documentation](docs/README.md)** for project setup, layouts, binding, styling and every control.

## Repository layout

| Path | Contents |
|---|---|
| `Helio.Rendering` | SDL2 backend: native window, renderer, text, images, clipboard. Ships the native SDL binaries. |
| `Helio.Controls` | Controls, input routing, layout, styling, binding runtime, runtime layout loader. Knows nothing about SDL. |
| `Helio.Core` | `HelioRuntime` (event loop, windows) and `HelioApp.Run(window)`. |
| `Helio.Generators` | Source generator that compiles `*.helio.xml` layouts. |
| `Helio.Diagnostics` | DevTools: press F12 in a debug build to inspect the live control tree. |
| `Application/Helio.Balloon` | Balloon, the visual layout designer (`Balloon.exe [file.helio.xml]`). |
| `Samples/HelioPos` | Sample app: a touch sales screen and a product editor with a data grid. |
| `Tests/SampleHelioApp` | Demo of every control, themes, styles and localization. |
| `Tests/PosBenchmark` | Frame-time benchmark: 60 image buttons and a 40-line grid drawn in a loop. |
| `Tests/Helio.Tests` | xunit tests. |

## Building and testing

```sh
dotnet build Helio.sln
dotnet test Tests/Helio.Tests
dotnet run --project Samples/HelioPos
dotnet run --project Tests/PosBenchmark -c Release
dotnet run --project Application/Helio.Balloon -- path/to/Layout.helio.xml
```

NativeAOT publish of an app with layouts (set `<PublishAot>true</PublishAot>` in its csproj):

```sh
dotnet publish Tests/SampleHelioApp -c Release -r win-x64
```

The publish step needs `vswhere.exe` on `PATH` (`C:\Program Files (x86)\Microsoft Visual Studio\Installer`). The `NU1701` warnings come from the old `SDL2-CS` binding and are expected.

## Roadmap

Done: text input, keyboard, specialized inputs, `DataGrid`, compiled data binding, touch and kiosk mode, performance work, library polish (tooltips, cursors, modal windows, charts, i18n) and a larger sample app.

Next:
- Grow the Balloon designer: undo, multi-select, snapping, copy/paste, re-parenting.
- Packaging: publish to nuget.org, and test the Linux and macOS natives on real hardware.
- Later: accessibility (UIA/AT-SPI), IME composition, replacing the old `SDL2-CS` binding.

## License

MIT, see [LICENSE](LICENSE). The SDL2, SDL2_ttf and SDL2_image binaries are the official libsdl-org releases; their licenses are in `Helio.Rendering/licenses/`.
