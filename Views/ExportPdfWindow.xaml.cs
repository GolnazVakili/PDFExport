using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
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
    private readonly ObservableCollection<FileNamePart> _fileNameParts;
    private readonly List<PdfSetupChoice> _pdfSetups;
    private readonly List<DwgSetupChoice> _dwgSetups;

    private readonly ObservableCollection<string> _availableParameters = new(FileNameOptions.AvailableParameters);
    private IReadOnlyList<SharedParameterGroup> _sharedParameterGroups = [];
    private bool _updatingParameterList;

    public ObservableCollection<string> AvailableParameters => _availableParameters;
    public IReadOnlyList<string> AvailableSeparators => FileNameOptions.AvailableSeparators;

    public ExportPdfWindow(UIDocument uidoc)
    {
        InitializeComponent();
        DataContext = this;
        _uidoc = uidoc;
        _doc = uidoc.Document;
        _pdfSetups = PdfExportService.GetModelSetups(_doc).ToList();
        _dwgSetups = PdfExportService.GetDwgSetups(_doc).ToList();
        _fileNameParts = new ObservableCollection<FileNamePart>(FileNameOptions.CreateDefaultParts());
        foreach (FileNamePart part in _fileNameParts)
        {
            part.PropertyChanged += FileNamePart_Changed;
        }

        _fileNameParts.CollectionChanged += FileNameParts_CollectionChanged;
        FileNameRows.ItemsSource = _fileNameParts;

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
        LoadLastSharedParameterFile();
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
            MainTabs.SelectedIndex = 2;
            MessageBox.Show(this, "Choose a destination folder on the Export tab.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (exportDwg)
        {
            if (SetupCombo.SelectedItem is not DwgSetupChoice)
            {
                MainTabs.SelectedIndex = 2;
                MessageBox.Show(this, "Select a DWG setup from this model.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
        else if (SetupCombo.SelectedItem is not PdfSetupChoice)
        {
            MainTabs.SelectedIndex = 2;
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
            Parts = _fileNameParts.ToList()
        };
    }

    private void BrowseSharedParameter_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select shared parameter file",
            Filter = "Shared parameter files (*.txt)|*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (!string.IsNullOrWhiteSpace(SharedParameterPathBox.Text) && File.Exists(SharedParameterPathBox.Text))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(SharedParameterPathBox.Text);
            dialog.FileName = SharedParameterPathBox.Text;
        }

        if (dialog.ShowDialog(this) == true)
        {
            LoadSharedParameterFile(dialog.FileName, preferredGroup: null);
        }
    }

    private void LoadLastSharedParameterFile()
    {
        (string? path, string? group) = LastSharedParameterStore.Load();
        if (!string.IsNullOrWhiteSpace(path))
        {
            LoadSharedParameterFile(path, group);
        }
    }

    private void LoadSharedParameterFile(string path, string? preferredGroup)
    {
        try
        {
            _sharedParameterGroups = SharedParameterFileParser.Parse(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not read the shared parameter file.\n{ex.Message}",
                "PDF/DWG Exporter",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        SharedParameterPathBox.Text = path;
        SharedParameterGroupCombo.ItemsSource = _sharedParameterGroups;
        if (_sharedParameterGroups.Count == 0)
        {
            MessageBox.Show(this, "No parameter groups were found in that file.", "PDF/DWG Exporter", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SharedParameterGroup? selected = _sharedParameterGroups.FirstOrDefault(group =>
            preferredGroup is not null
            && group.Name.Equals(preferredGroup, StringComparison.OrdinalIgnoreCase));

        SharedParameterGroupCombo.SelectedItem = selected ?? _sharedParameterGroups.FirstOrDefault();
        LastSharedParameterStore.Save(path, (SharedParameterGroupCombo.SelectedItem as SharedParameterGroup)?.Name);
    }

    private void SharedParameterGroup_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SharedParameterGroupCombo.SelectedItem is not SharedParameterGroup group)
        {
            return;
        }

        SetAvailableParameters(group.Parameters);
        if (!string.IsNullOrWhiteSpace(SharedParameterPathBox.Text))
        {
            LastSharedParameterStore.Save(SharedParameterPathBox.Text, group.Name);
        }

        RefreshDocumentNames();
        UpdateFileNamePreview();
    }

    private void SetAvailableParameters(IEnumerable<string> groupParameters)
    {
        var names = groupParameters
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (string extra in new[] { "Sheet Number", "Sheet Name" })
        {
            if (!names.Contains(extra, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(extra);
            }
        }

        List<string> previous = _fileNameParts.Select(part => part.ParameterName).ToList();
        foreach (string selected in previous.Where(name => !string.IsNullOrWhiteSpace(name)))
        {
            if (!names.Contains(selected, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(selected);
            }
        }

        _updatingParameterList = true;
        try
        {
            _availableParameters.Clear();
            foreach (string name in names)
            {
                _availableParameters.Add(name);
            }

            for (int i = 0; i < _fileNameParts.Count && i < previous.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(previous[i]))
                {
                    _fileNameParts[i].ParameterName = previous[i];
                }
            }
        }
        finally
        {
            _updatingParameterList = false;
        }
    }

    private void AddFileNameRow_Click(object sender, RoutedEventArgs e)
    {
        int index = _fileNameParts.Count;
        if (sender is Button { Tag: FileNamePart current })
        {
            int currentIndex = _fileNameParts.IndexOf(current);
            if (currentIndex >= 0)
            {
                index = currentIndex + 1;
            }
        }

        var part = new FileNamePart
        {
            ParameterName = _availableParameters.FirstOrDefault() ?? FileNameOptions.AvailableParameters[0],
            Separator = "-"
        };
        _fileNameParts.Insert(index, part);
        RefreshDocumentNames();
        UpdateFileNamePreview();
    }

    private void RemoveFileNameRow_Click(object sender, RoutedEventArgs e)
    {
        if (_fileNameParts.Count <= 1)
        {
            return;
        }

        if (sender is Button { Tag: FileNamePart current })
        {
            _fileNameParts.Remove(current);
            RefreshDocumentNames();
            UpdateFileNamePreview();
        }
    }

    private void FileNameParts_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (FileNamePart part in e.NewItems.OfType<FileNamePart>())
            {
                part.PropertyChanged += FileNamePart_Changed;
            }
        }

        if (e.OldItems is not null)
        {
            foreach (FileNamePart part in e.OldItems.OfType<FileNamePart>())
            {
                part.PropertyChanged -= FileNamePart_Changed;
            }
        }
    }

    private void FileNamePart_Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsLoaded || _updatingParameterList)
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
