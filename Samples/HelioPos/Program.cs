using System.Globalization;
using Helio.Core;
using HelioPos;

// a Spanish shop: euros and comma decimals everywhere
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

var catalog = Catalog.Open(Path.Combine(AppContext.BaseDirectory, "catalog.json"));
new HelioApp().Run(new SalesWindow(catalog));
