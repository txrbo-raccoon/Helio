using System;
using Microsoft.CodeAnalysis;

namespace Helio.Generators;

/// <summary>
/// Turns every <c>*.helio.xml</c> AdditionalFile into a partial class with an <c>InitializeComponent()</c> method
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class LayoutGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var layouts = context.AdditionalTextsProvider
            .Where(file => file.Path.EndsWith(".helio.xml", StringComparison.OrdinalIgnoreCase));

        // shortcut: depends on the whole compilation, so layouts regenerate on every edit; cache resolved symbols if big projects feel slow
        context.RegisterSourceOutput(layouts.Combine(context.CompilationProvider), (spc, pair) =>
        {
            var (file, compilation) = pair;
            var text = file.GetText(spc.CancellationToken)?.ToString();
            if (text is null)
                return;

            var result = LayoutEmitter.Emit(file.Path, text, compilation);

            foreach (var diagnostic in result.Diagnostics)
                spc.ReportDiagnostic(diagnostic);

            if (result.Source is not null)
                spc.AddSource(result.HintName!, result.Source);
        });
    }
}
