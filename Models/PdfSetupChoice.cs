using Autodesk.Revit.DB;

namespace PDFExport.Models;

public sealed class PdfSetupChoice
{
    public required string Name { get; init; }
    public ExportPDFSettings? Settings { get; init; }

    public PDFExportOptions CreateOptions()
    {
        PDFExportOptions options = Settings?.GetOptions() ?? new PDFExportOptions();
        options.Combine = true;
        return options;
    }

    public IList<TableCellCombinedParameterData>? GetNamingRule()
    {
        try
        {
            IList<TableCellCombinedParameterData>? rule = Settings?.GetOptions()?.GetNamingRule();
            return rule is { Count: > 0 } ? rule : null;
        }
        catch
        {
            return null;
        }
    }

    public override string ToString() => Name;
}
