# Helio

A lightweight UI library for C# on top of SDL2, built for **NativeAOT**. One project runs on the desktop, on Android, in browsers through a server, and on WebAssembly.

It offers WinForms-style controls (anchoring, docking, menus, data grid, dialogs) together with XML layouts compiled to C#, compiled data binding, CSS-like styling with light and dark themes, touch input and High-DPI scaling. No reflection is used to build or bind the UI.

## Packages

| Package | Use it for |
|---|---|
| `Helio.Sdk` | One project for every target: `<Project Sdk="Helio.Sdk/1.1.0">`, then `dotnet run` (desktop), `dotnet run -p:HelioTarget=web` (browsers, served by ASP.NET Core), `dotnet publish -p:HelioTarget=wasm` (static WebAssembly site) or `dotnet build -p:HelioTarget=android` (APK). Start the app with `new HelioApp().Run(() => new MainWindow())`. |
| `Helio.Core` | Apps. It brings the controls, the SDL2 renderer with native binaries, and the layout source generator. |
| `Helio.Controls` | Libraries of custom controls. It has no SDL dependency. |
| `Helio.Rendering` | The SDL2 backend, including SDL2, SDL2_ttf and SDL2_image for win-x64, linux-x64 and osx-arm64. |
| `Helio.Android` | Android apps (`net11.0-android`). With `Helio.Sdk` the launcher activity is generated; otherwise derive your activity from `HelioActivity` and return your window from `CreateWindow()`. It brings `Helio.Core`. |
| `Helio.Web` | Serves a Helio app to browsers from ASP.NET Core: `app.MapHelio(() => new MainWindow())`. Each tab gets its own session; the browser only paints. It brings `Helio.Core`. |
| `Helio.Wasm` | Runs a Helio app in the browser on WebAssembly, without a server: `HelioWasm.Run(new MainWindow())` in a `Microsoft.NET.Sdk.WebAssembly` project whose `index.html` loads `_content/Helio.Wasm/helio-wasm.js`. It brings `Helio.Core`. |
| `Helio.Diagnostics` | DevTools for debug builds: press F12 to inspect the live control tree. |

## Quick start

`MyApp.csproj`:

```xml
<Project Sdk="Helio.Sdk/1.1.0">
    <PropertyGroup>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
    </PropertyGroup>
</Project>
```

`MainWindow.helio.xml` (every `*.helio.xml` in the project is compiled automatically):

```xml
<Window xmlns="urn:helio:ui" xmlns:x="urn:helio:x"
        x:Class="MyApp.MainWindow" Title="Hello" Size="320,160">
    <Button x:Name="ok" Text="Click me" Position="100,60" Size="120,32" Click="OnClick" />
</Window>
```

`MainWindow.cs`:

```csharp
using Helio.Controls;

namespace MyApp;

public partial class MainWindow
{
    public MainWindow() => InitializeComponent();

    private void OnClick(object? sender, EventArgs e) => MessageBox.Show(this, "Hello from Helio", "Helio");
}
```

`Program.cs`:

```csharp
new Helio.Core.HelioApp().Run(() => new MyApp.MainWindow());
```

Then `dotnet run`, or add `-p:HelioTarget=web`, `wasm` or `android`. A desktop-only app can reference the `Helio.Core` package from a plain `Microsoft.NET.Sdk` project instead. With the SDK, `dotnet publish -c Release -r win-x64` gives a NativeAOT executable.

Documentation, samples and source: https://github.com/txrbo-raccoon/Helio

## License

MIT. The bundled SDL2, SDL2_ttf and SDL2_image binaries are the official libsdl-org releases; their licenses are in the `licenses` folder of `Helio.Rendering`. Helio.Web and Helio.Wasm bundle Noto Sans (SIL Open Font License).
