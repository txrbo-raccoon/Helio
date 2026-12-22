using Helio.Balloon;
using Helio.Core;

if (args.Length > 1)
{
    Console.Error.WriteLine("usage: Balloon [file.helio.xml]");
    return 1;
}

new HelioApp().Run(new DesignerWindow(args.Length == 1 ? Path.GetFullPath(args[0]) : null));
return 0;
