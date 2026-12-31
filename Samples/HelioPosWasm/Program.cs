using System.Globalization;
using Helio.Wasm;
using HelioPos;

// a Spanish shop: euros and comma decimals everywhere
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");

// shortcut: the catalog lives in WebAssembly's in-memory file system, so saved products are lost on reload; localStorage when it matters
HelioWasm.Run(new SalesWindow(Catalog.Open(Path.Combine(AppContext.BaseDirectory, "catalog.json"))));
