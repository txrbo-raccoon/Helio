using System.Globalization;
using Helio.Core;
using HelioPos;

// a Spanish shop: euros and comma decimals on every thread (the web target runs each browser tab on its own)
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

// shortcut: on the web target each tab loads its own catalog and saves over the others', a shared store for a real multi-user app
new HelioApp().Run(() => new SalesWindow(Catalog.Open(Path.Combine(AppContext.BaseDirectory, "catalog.json"))));
