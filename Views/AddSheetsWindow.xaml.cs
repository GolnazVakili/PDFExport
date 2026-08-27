using System.Collections.ObjectModel;
using System.Windows;
using Autodesk.Revit.DB;
using PDFExport.Models;
using PDFExport.Services;

namespace PDFExport.Views;

public partial class AddSheetsWindow : Window
{
    private readonly Document _doc;
    private readonly List<SheetExportItem> _allItems;
    private readonly ObservableCollection<SheetExportItem> _visibleItems = [];

    public List<ViewSheet> SelectedSheets { get; } = [];

    public AddSheetsWindow(Document doc, ISet<ElementId> alreadyAdded, FileNameOptions? fileNameOptions = null)
    {
        _doc = doc;
        FileNameOptions options = fileNameOptions ?? new FileNameOptions();
        _allItems = PdfExportService.GetSheets(doc)
            .Where(sheet => !alreadyAdded.Contains(sheet.Id))
            .Select(sheet =>
            {
                SheetExportItem item = PdfExportService.CreateItem(sheet, options);
                item.Include = false;
                return item;
            })
            .ToList();

        InitializeComponent();
        ApplyFilter();
        AvailableGrid.ItemsSource = _visibleItems;
    }

    private void FilterBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyFilter();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (SheetExportItem item in _visibleItems)
        {
            item.Include = true;
        }
    }

    private void AddChecked_Click(object sender, RoutedEventArgs e)
    {
        foreach (SheetExportItem item in _allItems.Where(sheet => sheet.Include))
        {
            if (_doc.GetElement(item.SheetId) is ViewSheet sheet)
            {
                SelectedSheets.Add(sheet);
            }
        }

        if (SelectedSheets.Count == 0)
        {
            MessageBox.Show(this, "Check at least one sheet to add.", "Add Sheets", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ApplyFilter()
    {
        if (FilterBox is null)
        {
            return;
        }
        string filter = FilterBox?.Text?.Trim() ?? string.Empty;
        _visibleItems.Clear();

        IEnumerable<SheetExportItem> query = _allItems;
        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = _allItems.Where(item =>
                item.SheetNumber.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.SheetName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.FileName.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        foreach (SheetExportItem item in query)
        {
            _visibleItems.Add(item);
        }
    }
}
