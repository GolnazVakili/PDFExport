using System.ComponentModel;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;

namespace PDFExport.Models;

public sealed class SheetExportItem : INotifyPropertyChanged
{
    private bool _include = true;
    private string _sheetName = string.Empty;
    private string _title = string.Empty;
    private string _fileName = string.Empty;

    public required ElementId SheetId { get; init; }
    public required string SheetNumber { get; init; }

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value ?? string.Empty);
    }

    public string SheetName
    {
        get => _sheetName;
        set => SetField(ref _sheetName, value ?? string.Empty);
    }

    public bool Include
    {
        get => _include;
        set => SetField(ref _include, value);
    }

    public string FileName
    {
        get => _fileName;
        set => SetField(ref _fileName, value ?? string.Empty);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
