using Autodesk.Revit.DB;

namespace PDFExport.Models;

public sealed class DwgSetupChoice
{
    public required string Name { get; init; }
    public ExportDWGSettings? Settings { get; init; }

    public DWGExportOptions CreateOptions()
    {
        return Settings?.GetDWGExportOptions() ?? new DWGExportOptions();
    }

    public override string ToString() => Name;
}
