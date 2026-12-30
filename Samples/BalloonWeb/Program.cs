using Helio.Balloon;
using Helio.Web;

// usage: BalloonWeb [file.helio.xml]; every tab opens the designer on that file
// shortcut: the designer's FileDialog browses the server's disk and Assets.BaseDirectory is shared by all tabs, so keep it on localhost
string? file = args.FirstOrDefault(x => x.EndsWith(".helio.xml", StringComparison.OrdinalIgnoreCase)) is { } path ? Path.GetFullPath(path) : null;

var app = WebApplication.Create(args);
app.MapHelio(() => new DesignerWindow(file));
app.Run();
