using Helio.Core;
using Helio.Diagnostics;
using SampleHelioApp;

var window = new MainWindow();
DevTools.Attach(window);
new HelioApp().Run(window);
