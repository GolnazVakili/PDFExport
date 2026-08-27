using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PDFExport.Models;

public sealed class FileNamePart : INotifyPropertyChanged
{
    private string _parameterName = "Program_Code";
    private string _separator = "-";

    public string ParameterName
    {
        get => _parameterName;
        set => SetField(ref _parameterName, value ?? string.Empty);
    }

    /// <summary>
    /// Text inserted after this parameter, before the next one.
    /// </summary>
    public string Separator
    {
        get => _separator;
        set => SetField(ref _separator, value ?? string.Empty);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField(ref string field, string value, [CallerMemberName] string? propertyName = null)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
