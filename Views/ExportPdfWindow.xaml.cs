using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using PDFExport.Models;
using PDFExport.Services;

namespace PDFExport.Views;

public partial class ExportPdfWindow : Window
{
    private readonly UIDocument _uidoc;
    private readonly Document _doc;
    private readonly ObservableCollection<SheetExportItem> _sheets = [];
    private readonly List<PdfSetupChoice> _pdfSetups;
    private readonly List<DwgSetupChoice> _dwgSetups;

    public ExportPdfWindow(UIDocument uidoc)
    {
        InitializeComponent();
        _uidoc = uidoc;
        _doc = uidoc.Document;
        _pdfSetups = PdfExportService.GetModelSetups(_doc).ToList();
        _dwgSetups = PdfExportService.GetDwgSetups(_doc).ToList();

        SheetsGrid.ItemsSource = _sheets;
        BindSetupsForCurrentFormat();

        string? lastFolder = LastFolderStore.Load();
        if (!string.IsNullOrWhiteSpace(lastFolder))
        {
            DestinationBox.Text = lastFolder;
        }

        _sheets.CollectionChanged += (_, _) =>
        {
            UpdateSummary();
            UpdateFileNamePreview();
        };
        UpdateSummary();
        UpdateFileNamePreview();
    }

    private void AddSheets_Click(object sender, RoutedEventArgs e)
    {
        var existingIds = _sheets.Select(item => item.SheetId).ToHashSet();
        if (!PdfExportService.GetSheets(_doc).Any(sheet => !existingIds.Contains(sheet.Id)))
        {
            MessageBox.Show(this, "There are no more sheets to add.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new AddSheetsWindow(_doc, existingIds, CurrentFileNameOptions())
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (ViewSheet sheet in dialog.SelectedSheets)
            {
                AddSheet(sheet);
            }
        }

        UpdateSummary();
    }

    private void AddFromSelection_Click(object sender, RoutedEventArgs e)
    {
        int added = 0;
        foreach (ElementId id in _uidoc.Selection.GetElementIds())
        {
            if (_doc.GetElement(id) is ViewSheet sheet)
            {
                if (AddSheet(sheet))
                {
                    added++;
                }
            }
        }

        if (added == 0)
        {
            MessageBox.Show(
                this,
                "Select one or more sheets in the project browser, then click Add from Selection.",
                "PDF/DWG Exporter",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        UpdateSummary();
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = SheetsGrid.SelectedItems.Cast<SheetExportItem>().ToList();
        foreach (SheetExportItem item in selected)
        {
            _sheets.Remove(item);
        }

        UpdateSummary();
    }

    private void ResetFileNames_Click(object sender, RoutedEventArgs e)
    {
        RefreshDocumentNames();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (SheetExportItem item in _sheets)
        {
            item.Include = true;
        }

        UpdateSummary();
    }

    private void ClearChecks_Click(object sender, RoutedEventArgs e)
    {
        foreach (SheetExportItem item in _sheets)
        {
            item.Include = false;
        }

        UpdateSummary();
    }

    private void SetupCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateSummary();
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select export folder",
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(DestinationBox.Text) && Directory.Exists(DestinationBox.Text))
        {
            dialog.InitialDirectory = DestinationBox.Text;
        }

        if (dialog.ShowDialog(this) == true)
        {
            DestinationBox.Text = dialog.FolderName;
            LastFolderStore.Save(dialog.FolderName);
            UpdateSummary();
        }
    }

    private void Format_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        BindSetupsForCurrentFormat();
        UpdateSummary();
    }

    private bool IsDwgSelected => DwgFormatRadio.IsChecked == true;

    private void BindSetupsForCurrentFormat()
    {
        if (IsDwgSelected)
        {
            SetupHeaderText.Text = "DWG settings from this model";
            SetupHelpText.Text = "Export uses the DWG setup stored in the current Revit model (layers, colors, units, and the rest of the Export DWG options).";
            DestinationHelpText.Text = "Choose the folder where each checked sheet will be saved as its own DWG.";
            ExportButton.Content = "Export DWGs";
            SetupCombo.ItemsSource = _dwgSetups;
            SetupCombo.SelectedItem = PdfExportService.GetDefaultDwgSetup(_dwgSetups, _doc);
        }
        else
        {
            SetupHeaderText.Text = "PDF settings from this model";
            SetupHelpText.Text = "Export uses the PDF setup stored in the current Revit model (quality, color, paper, crop visibility, and the rest of the Export PDF options).";
            DestinationHelpText.Text = "Choose the folder where each checked sheet will be saved as its own PDF.";
            ExportButton.Content = "Export PDFs";
            SetupCombo.ItemsSource = _pdfSetups;
            SetupCombo.SelectedItem = PdfExportService.GetDefaultSetup(_pdfSetups, _doc);
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        SheetsGrid.CommitEdit();
        SheetsGrid.CommitEdit();

        bool exportDwg = IsDwgSelected;
        string extension = exportDwg ? ".dwg" : ".pdf";
        string formatLabel = exportDwg ? "DWG" : "PDF";

        List<SheetExportItem> toExport = _sheets.Where(item => item.Include).ToList();
        if (toExport.Count == 0)
        {
            MainTabs.SelectedIndex = 0;
            MessageBox.Show(this, "Check at least one sheet on the Sheets tab.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(DestinationBox.Text) || !Directory.Exists(DestinationBox.Text))
        {
            MainTabs.SelectedIndex = 1;
            MessageBox.Show(this, "Choose a destination folder on the Export tab.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (exportDwg)
        {
            if (SetupCombo.SelectedItem is not DwgSetupChoice)
            {
                MainTabs.SelectedIndex = 1;
                MessageBox.Show(this, "Select a DWG setup from this model.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
        else if (SetupCombo.SelectedItem is not PdfSetupChoice)
        {
            MainTabs.SelectedIndex = 1;
            MessageBox.Show(this, "Select a PDF setup from this model.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        HashSet<string> usedNames = new(StringComparer.OrdinalIgnoreCase);
        foreach (SheetExportItem item in toExport)
        {
            string name = PdfExportService.SanitizeFileName(item.FileName);
            if (!usedNames.Add(name))
            {
                MainTabs.SelectedIndex = 0;
                MessageBox.Show(
                    this,
                    $"Two sheets would use the same file name: {name}{extension}\nChange one of the names on the Sheets tab before export.",
                    "PDF/DWG Exporter",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            item.FileName = name;
        }

        IsEnabled = false;
        string folder = DestinationBox.Text;
        int ok = 0;
        var failed = new List<string>();
        PDFExportOptions? pdfOptions = exportDwg ? null : ((PdfSetupChoice)SetupCombo.SelectedItem).CreateOptions();
        DWGExportOptions? dwgOptions = exportDwg ? ((DwgSetupChoice)SetupCombo.SelectedItem).CreateOptions() : null;

        try
        {
            for (int i = 0; i < toExport.Count; i++)
            {
                SheetExportItem item = toExport[i];
                StatusText.Text = $"Exporting {i + 1} of {toExport.Count}: {item.SheetName}";
                RefreshUi();

                try
                {
                    bool exported = exportDwg
                        ? PdfExportService.ExportSheetDwg(_doc, folder, item.SheetId, item.FileName, dwgOptions!)
                        : PdfExportService.ExportSheet(_doc, folder, item.SheetId, item.FileName, pdfOptions!);

                    if (exported)
                    {
                        ok++;
                    }
                    else
                    {
                        failed.Add(item.SheetName);
                    }
                }
                catch (Exception ex)
                {
                    failed.Add($"{item.SheetName} ({ex.Message})");
                }
            }
        }
        finally
        {
            IsEnabled = true;
            UpdateSummary();
        }

        string result = $"Exported {ok} of {toExport.Count} {formatLabel}(s) to:\n{folder}";
        if (failed.Count > 0)
        {
            result += "\n\nFailed:\n" + string.Join("\n", failed);
        }

        MessageBox.Show(this, result, "PDF/DWG Exporter", MessageBoxButton.OK,
            failed.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void RefreshDocumentNames()
    {
        foreach (SheetExportItem item in _sheets)
        {
            if (_doc.GetElement(item.SheetId) is ViewSheet sheet)
            {
                PdfExportService.ApplyDocumentName(item, sheet, CurrentFileNameOptions());
            }
        }
    }

    private bool AddSheet(ViewSheet sheet)
    {
        if (sheet.IsPlaceholder || _sheets.Any(item => item.SheetId == sheet.Id))
        {
            return false;
        }

        SheetExportItem item = PdfExportService.CreateItem(sheet, CurrentFileNameOptions());
        item.PropertyChanged += (_, _) => UpdateSummary();
        _sheets.Add(item);
        return true;
    }

    private void UpdateSummary()
    {
        int checkedCount = _sheets.Count(item => item.Include);
        string folder = string.IsNullOrWhiteSpace(DestinationBox.Text) ? "(not set)" : DestinationBox.Text;
        string formatLabel = IsDwgSelected ? "DWG" : "PDF";
        string setupName = SetupCombo.SelectedItem?.ToString() ?? "(none)";

        SummaryText.Text =
            $"{checkedCount} sheet(s) checked for export.\n" +
            $"Format: {formatLabel}\n" +
            $"Destination: {folder}\n" +
            $"{formatLabel} setup: {setupName}\n" +
            $"Each checked sheet is written as its own {formatLabel} using the file name on the Sheets tab.";

        StatusText.Text = _sheets.Count == 0
            ? "Add sheets, check file names, then set format and destination on the Export tab."
            : $"{_sheets.Count} sheet(s) in the list, {checkedCount} checked.";
    }

    private FileNameOptions CurrentFileNameOptions()
    {
        return new FileNameOptions
        {
            ProgramCode = OptProgramCode.IsChecked == true,
            SubProgramCode = OptSubProgramCode.IsChecked == true,
            Originator = OptOriginator.IsChecked == true,
            ProjectLocation = OptProjectLocation.IsChecked == true,
            DisciplineOriginatorCode = OptDiscipline.IsChecked == true,
            SubDisciplineOriginatorCode = OptSubDiscipline.IsChecked == true,
            DocumentType = OptDocumentType.IsChecked == true,
            SheetNumber = OptSheetNumber.IsChecked == true,
            DrawingTitleLine1 = OptTitle1.IsChecked == true,
            DrawingTitleLine2 = OptTitle2.IsChecked == true,
            DrawingTitleLine3 = OptTitle3.IsChecked == true
        };
    }

    private void FileNameOption_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        RefreshDocumentNames();
        UpdateFileNamePreview();
    }

    private void ApplyFileNames_Click(object sender, RoutedEventArgs e)
    {
        RefreshDocumentNames();
        UpdateFileNamePreview();
    }

    private void UpdateFileNamePreview()
    {
        FileNameOptions options = CurrentFileNameOptions();
        ViewSheet? sample = _sheets
            .Select(item => _doc.GetElement(item.SheetId) as ViewSheet)
            .FirstOrDefault(sheet => sheet is not null);

        sample ??= PdfExportService.GetSheets(_doc).FirstOrDefault();
        FileNamePreview.Text = sample is null
            ? "Add sheets to see a file name preview."
            : PdfExportService.BuildDocumentName(sample, options);
    }
    private static void RefreshUi()
    {
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
    }
}
