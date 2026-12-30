using System.Globalization;
using Helio.Web;
using HelioPos;

// every session thread starts in Spanish: euros and comma decimals
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

var app = WebApplication.Create(args);
// shortcut: each tab loads its own catalog and saves over the others', a shared store when it becomes a real multi-user app
app.MapHelio(() => new SalesWindow(Catalog.Open(Path.Combine(AppContext.BaseDirectory, "catalog.json"))));
app.Run();
