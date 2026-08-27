using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace PDFExport;

public class App : IExternalApplication
{
    public const string TabName = "Automation";
    public const string PanelName = "PDF/DWG Exporter";

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            application.CreateRibbonTab(TabName);
        }
        catch
        {
            // Tab already exists.
        }

        RibbonPanel panel = GetOrCreatePanel(application);
        string assemblyPath = Assembly.GetExecutingAssembly().Location;

        var buttonData = new PushButtonData(
            "PDFExportCommand",
            "PDF/DWG\nExporter",
            assemblyPath,
            "PDFExport.Commands.ExportPdfCommand")
        {
            ToolTip = "Export selected sheets to individual PDFs or DWGs using this model's export settings.",
            LongDescription = "Add sheets, choose file-name parameters, pick PDF or DWG, and export one file per sheet."
        };

        try
        {
            buttonData.LargeImage = LoadPng("Resources/pdf_32.png");
            buttonData.Image = LoadPng("Resources/pdf_16.png");
        }
        catch
        {
            // Button still works without icons.
        }

        panel.AddItem(buttonData);
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

    private static RibbonPanel GetOrCreatePanel(UIControlledApplication application)
    {
        RibbonPanel? existing = application
            .GetRibbonPanels(TabName)
            .FirstOrDefault(panel => panel.Name == PanelName);

        return existing ?? application.CreateRibbonPanel(TabName, PanelName);
    }

    private static BitmapImage LoadPng(string relativePath)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/PDFExport;component/{relativePath}");
        image.EndInit();
        image.Freeze();
        return image;
    }
}
