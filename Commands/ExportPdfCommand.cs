using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using PDFExport.Views;

namespace PDFExport.Commands;

[Transaction(TransactionMode.Manual)]
public class ExportPdfCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        UIDocument? uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc?.Document is null)
        {
            TaskDialog.Show("PDF/DWG Exporter", "Open a Revit model first.");
            return Result.Cancelled;
        }

        var window = new ExportPdfWindow(uidoc);
        new WindowInteropHelper(window)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        window.ShowDialog();
        return Result.Succeeded;
    }
}
