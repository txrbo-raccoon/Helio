using System.Diagnostics;
using Helio.Controls;
using Helio.Core;
using static SDL2.SDL;

// A POS sales screen (60 product buttons with images, a 40-line ticket grid, total, pay button) drawn in a tight loop:
// layout + draw + present per frame. Usage: PosBenchmark [frames]. SDL_RENDER_DRIVER=software simulates a machine without a GPU.
int frames = args.Length > 0 ? int.Parse(args[0]) : 300;

var window = new Window { Title = "POS benchmark", Size = new(1024, 768) };
var products = new FlowPanel { Position = new(8, 8), Size = new(600, 752), Padding = 4, Spacing = 6 };
for (int i = 1; i <= 60; i++)
    products.Add(new Button { Text = $"Producto {i}", Image = "logo.png", Size = new(110, 66), FontSize = 12 });
window.Add(products);

var lines = Enumerable.Range(1, 40).Select(i => new Line($"Producto {i}", i % 3 + 1, 1.5m + i % 7)).ToList();
var ticket = new DataGrid { Position = new(616, 8), Size = new(400, 600), ItemsSource = lines, ReadOnly = true };
ticket.Columns.Add(new DataGridTextColumn { Header = "Artículo", Width = 200 }.Bind<Line>(l => l.Name));
ticket.Columns.Add(new DataGridNumberColumn { Header = "Uds", Width = 60 }.Bind<Line>(l => l.Units));
ticket.Columns.Add(new DataGridNumberColumn { Header = "Importe", Width = 120, Format = "C2", Culture = "es-ES" }.Bind<Line>(l => l.Price * l.Units));
window.Add(ticket);
window.Add(new Label { Text = $"Total: {lines.Sum(l => l.Price * l.Units):C2}", FontSize = 28, Position = new(620, 620) });
window.Add(new Button { Text = "Cobrar", FontSize = 24, Position = new(616, 680), Size = new(400, 80), IsDefault = true });

bool running = false;
window.Add(new Probe(ctx =>
{
    // the first frame runs the benchmark; the draws inside it come back here and are skipped
    if (running)
        return;

    running = true;
    var renderer = SDL_GetRenderer(SDL_GetWindowFromID(1));
    var times = new List<double>();
    for (int i = 0; i < frames; i++)
    {
        var watch = Stopwatch.StartNew();
        SDL_SetRenderDrawColor(renderer, 0, 0, 0, 255);
        SDL_RenderClear(renderer);
        window.Draw(ctx);
        SDL_RenderPresent(renderer);
        times.Add(watch.Elapsed.TotalMilliseconds);
    }

    times.Sort();
    Console.WriteLine($"{frames} frames: avg {times.Average():F2} ms, p50 {times[frames / 2]:F2}, p95 {times[frames * 95 / 100]:F2}, max {times[^1]:F2}");
}) { Size = new(1, 1) });

var runtime = new HelioRuntime();
runtime.Open(window);
runtime.Run();

internal sealed record Line(string Name, int Units, decimal Price);

internal sealed class Probe(Action<Helio.Rendering.IRenderContext> onDraw) : Control
{
    protected override void OnDraw(Helio.Rendering.IRenderContext ctx) => onDraw(ctx);
}
