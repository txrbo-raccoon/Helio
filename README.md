<p align="center">
  <img src="docs/helio-logo.png" alt="Helio" width="420">
</p>

<p align="center">
  <b>A lightweight C# UI library on SDL2, built for NativeAOT.</b><br>
  One project, four targets: desktop, Android, browsers through a server, and WebAssembly.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/Helio.Core"><img src="https://img.shields.io/nuget/v/Helio.Core?label=Helio.Core&color=0a7bbb" alt="NuGet"></a>
  <img src="https://img.shields.io/badge/.NET-10-512bd4" alt=".NET 10">
  <img src="https://img.shields.io/badge/NativeAOT-ready-2ea44f" alt="NativeAOT ready">
  <img src="https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS%20%7C%20Android%20%7C%20Web-informational" alt="Platforms">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
</p>

<p align="center">
  <a href="#quick-start">Quick start</a> ·
  <a href="#features">Features</a> ·
  <a href="docs/README.md">Documentation</a> ·
  <a href="#samples">Samples</a> ·
  <a href="#roadmap">Roadmap</a>
</p>

---

Helio gives you a WinForms-style control set (anchoring, docking, menus, data grid, dialogs) with modern pieces on top: XML layouts compiled to C#, compiled data binding, CSS-like styling with light and dark themes, touch input and High-DPI scaling.

**No reflection** is used to build or bind the UI, so a trimmed, self-contained NativeAOT executable just works. A desktop app publishes to about 3.6 MB.

<p align="center">
  <img src="docs/screenshots/pos-sales.png" alt="HelioPos sales screen" width="640"><br>
  <sub><code>Samples/HelioPos</code> running on WebAssembly: the same project also runs on the desktop, on a server and on Android.</sub>
</p>

## Why Helio

| | |
|---|---|
| ⚡ **NativeAOT first** | Every library is `IsAotCompatible`. A source generator turns layouts and bindings into plain C# at build time. |
| 🪶 **Small and fast** | It renders through SDL2, SDL2_ttf and SDL2_image only. An idle app draws nothing and uses no CPU. A screen with 60 image buttons and a 40-line grid takes about 0.9 ms per frame. |
| 🧩 **Familiar model** | `Anchor`, `Dock`, `Splitter`, `SplitContainer`, `TabControl`, `MenuBar` and `MessageBox` follow WinForms semantics. |
| 🌍 **Design once, view it anywhere** | With `Helio.Sdk`, one `-p:HelioTarget=` switch picks the desktop, Android, a browser served by ASP.NET Core, or a static WebAssembly site. |
| 🧾 **Made for forms and touch** | `DataGrid` with editing, sorting, filtering and 100k-row virtualization, currency `NumericUpDown`, `MaskedTextBox`, `DatePicker`, an on-screen keyboard, kiosk fullscreen and multiple monitors. |
| 🎨 **Designed with itself** | **Balloon**, the visual layout designer, is a Helio app. |

## Quick start

Requirements: the .NET 10 SDK.

**1. The project file** uses `Helio.Sdk`:

```xml
<Project Sdk="Helio.Sdk/1.1.0">
    <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
    </PropertyGroup>
</Project>
```

**2. A layout**, `MainWindow.helio.xml`:

```xml
<Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x"
        x:Class="MyApp.MainWindow" Title="Hello" Size="320,160">
    <Button Text="Click me" Position="100,60" Size="120,32" Click="OnClick" />
</Window>
```

**3. The code-behind and the entry point:**

```csharp
// MainWindow.cs
using Helio.Controls;

namespace MyApp;

public partial class MainWindow
{
    public MainWindow() => InitializeComponent();

    private void OnClick(object? sender, EventArgs e) => MessageBox.Show(this, "Hello from Helio", "Helio");
}
```

```csharp
// Program.cs
new Helio.Core.HelioApp().Run(() => new MyApp.MainWindow());
```

**4. Run it wherever you like:**

| Target | Command |
|---|---|
| 🖥️ Desktop (default) | `dotnet run` |
| 🌐 Browser, served by ASP.NET Core | `dotnet run -p:HelioTarget=web`, then open the URL it prints |
| 🧱 WebAssembly, no server | `dotnet publish -c Release -p:HelioTarget=wasm`, then serve `wwwroot` as static files |
| 🤖 Android | `dotnet build -p:HelioTarget=android -p:AndroidSdkDirectory=<sdk>` (needs the `android` workload) |
| 📦 NativeAOT desktop | `dotnet publish -c Release -r win-x64` (or `linux-x64`) |

The **[documentation](docs/README.md)** covers each target, layouts, binding, styling and every control. If you only want the desktop, a plain project that references the `Helio.Core` package works too.

## Features

| Area | What you get |
|---|---|
| **Controls** | Label, Button, CheckBox, RadioButton, ToggleSwitch, TextBox (selection, clipboard, multiline), NumericUpDown, MaskedTextBox, DatePicker, MonthCalendar, ComboBox, ListBox, TreeView, DataGrid, Slider, ProgressBar, Throbber, ImageView, Chart, GroupBox, Expander, TabControl, MenuBar, context menus, tooltips, toasts |
| **Layout** | Absolute positions with anchoring, docking with splitters, `FlowPanel`, `GridPanel`, `ScrollPanel`, `Margin`/`Padding`, auto-sizing |
| **XML layouts** | `*.helio.xml` compiled to a partial class with `InitializeComponent()`; errors point at the XML line. Reusable **frames** (layouts used as controls). |
| **Data binding** | `{Binding Path}` compiled to typed code: `INotifyPropertyChanged`, two-way, `StringFormat`, converters, item templates, grid columns |
| **Styling** | CSS-lite stylesheets: type, `#id` and `.class` selectors, pseudo-classes, variables, `@media` for dark mode and touch. Light, dark and system themes. Per-window fonts. |
| **Input** | Keyboard navigation, access keys, shortcuts, default and cancel buttons, touch with inertial scrolling, on-screen keyboard |
| **Windows** | Multiple windows, owned and modal windows, `Closing` confirmation, fullscreen, per-monitor DPI |
| **i18n** | `{Loc Key}` texts with live language switching, culture-aware number and date formatting |
| **Tooling** | **Balloon**, the visual designer, and **DevTools** (F12), a live inspector for debug builds |

## Samples

<table>
  <tr>
    <td width="66%"><img src="docs/screenshots/pos-products.png" alt="HelioPos product editor"></td>
    <td><img src="docs/screenshots/mobile.png" alt="HelioMobile on an Android phone"></td>
  </tr>
  <tr>
    <td><sub><b>HelioPos</b>: the product editor, with a filtered <code>DataGrid</code> and a detail form bound to the selection.</sub></td>
    <td><sub><b>HelioMobile</b> on an Android phone, in the system's dark theme.</sub></td>
  </tr>
</table>

| Sample | What it shows |
|---|---|
| [`Samples/HelioPos`](Samples/HelioPos) | A touch POS sales screen, a payment dialog with a keypad, and a product editor. One project for desktop, web and WebAssembly. |
| [`Samples/HelioMobile`](Samples/HelioMobile) | A phone app with bottom tabs, built for Android from the same kind of project. |
| [`Samples/HelioPosMobile`](Samples/HelioPosMobile) | HelioPos on Android in landscape. |
| [`Samples/BalloonWeb`](Samples/BalloonWeb) | The Balloon designer served to a browser, its sources unchanged. |
| [`Tests/SampleHelioApp`](Tests/SampleHelioApp) | A tour of every control, themes, styles and localization. |

## Packages

| Package | Use it for |
|---|---|
| `Helio.Sdk` | One app project for every target (`<Project Sdk="Helio.Sdk/1.1.0">`) |
| `Helio.Core` | Desktop apps: controls, the SDL2 renderer with native binaries, and the layout generator |
| `Helio.Controls` | Libraries of custom controls (no SDL dependency) |
| `Helio.Android` | The Android host (`HelioActivity`) |
| `Helio.Web` | Serving an app to browsers from ASP.NET Core (`app.MapHelio(...)`) |
| `Helio.Wasm` | Running an app in the browser on WebAssembly |
| `Helio.Diagnostics` | DevTools for debug builds |

## Building from source

```sh
git clone https://github.com/txrbo-raccoon/Helio.git
cd Helio
dotnet build Helio.sln
dotnet test Tests/Helio.Tests
dotnet run --project Samples/HelioPos
dotnet run --project Application/Helio.Balloon -- path/to/Layout.helio.xml
```

`make help` lists shortcuts for these, plus `make nuget` (packages into `artifacts/nuget`) and `make sdl` (builds the SDL natives from source). The `NU1701` warnings come from the old `SDL2-CS` binding and are expected.

<details>
<summary><b>Repository layout</b></summary>

| Path | Contents |
|---|---|
| `Helio.Rendering` | SDL2 backend: native window, renderer, text, images, clipboard. Ships the native SDL binaries. |
| `Helio.Controls` | Controls, input, layout, styling, binding runtime, runtime layout loader. Knows nothing about SDL. |
| `Helio.Core` | `HelioRuntime` (event loop, windows) and `HelioApp`. |
| `Helio.Generators` | Source generator that compiles `*.helio.xml` layouts. |
| `Helio.Sdk` | The MSBuild SDK behind `HelioTarget`. |
| `Helio.Android` | Android host on SDL's activity (not in `Helio.sln`; needs the android workload). |
| `Helio.Web` / `Helio.Wasm` | Browser hosts; both share one canvas client. |
| `Helio.Diagnostics` | DevTools: F12 in a debug build inspects the live control tree. |
| `Application/Helio.Balloon` | Balloon, the visual layout designer. |
| `Samples/` | HelioPos, HelioMobile, HelioPosMobile, BalloonWeb. |
| `Tests/` | xunit tests, the control tour and a frame-time benchmark. |

</details>

## Platform status

| Platform | Status |
|---|---|
| Windows x64 | ✅ Main development platform |
| Linux x64 | ✅ Tested on Arch and WSL |
| Android (arm64, x86_64) | ✅ Tested on a phone and on emulators (API 29–36) |
| Browsers (`web`, `wasm`) | ✅ Tested in Chrome |
| macOS arm64 | ⚠️ Natives ship, but it hasn't run on a real Mac yet |

## Roadmap

**Done:** text input, keyboard, specialized inputs, `DataGrid`, compiled data binding, touch and kiosk mode, performance, library polish (tooltips, cursors, modal windows, charts, i18n, fonts), a validation app, browser and WebAssembly hosts, and one project for every target.

**Next:**
- Grow the Balloon designer: undo, multi-select, snapping, copy and paste, re-parenting.
- Accessibility (UIA / AT-SPI) and IME composition.
- Replace the old `SDL2-CS` binding with `LibraryImport`.

## License

MIT, see [LICENSE](LICENSE). The SDL2, SDL2_ttf and SDL2_image binaries are the official libsdl-org releases; their licenses are in `Helio.Rendering/licenses/`. Helio.Web and Helio.Wasm bundle Noto Sans under the SIL Open Font License.
