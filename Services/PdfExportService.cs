using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using PDFExport.Models;

namespace PDFExport.Services;

public static class PdfExportService
{
    public static IReadOnlyList<PdfSetupChoice> GetModelSetups(Document doc)
    {
        var setups = new List<PdfSetupChoice>();

        try
        {
            ExportPDFSettings? active = ExportPDFSettings.GetActivePredefinedSettings(doc);

            foreach (ExportPDFSettings settings in new FilteredElementCollector(doc)
                         .OfClass(typeof(ExportPDFSettings))
                         .Cast<ExportPDFSettings>()
                         .OrderBy(item => item.Name))
            {
                string name = settings.Name;
                if (active is not null && settings.Id == active.Id)
                {
                    name += " (active in model)";
                }

                setups.Add(new PdfSetupChoice
                {
                    Name = name,
                    Settings = settings
                });
            }
        }
        catch
        {
            setups.Clear();
        }

        if (setups.Count == 0)
        {
            setups.Add(new PdfSetupChoice
            {
                Name = "Revit default PDF settings",
                Settings = null
            });
        }

        return setups;
    }

    public static PdfSetupChoice GetDefaultSetup(IReadOnlyList<PdfSetupChoice> setups, Document doc)
    {
        ExportPDFSettings? active = ExportPDFSettings.GetActivePredefinedSettings(doc);
        if (active is not null)
        {
            PdfSetupChoice? match = setups.FirstOrDefault(item => item.Settings?.Id == active.Id);
            if (match is not null)
            {
                return match;
            }
        }

        return setups[0];
    }

    public static IEnumerable<ViewSheet> GetSheets(Document doc)
    {
        return new FilteredElementCollector(doc)
            .OfClass(typeof(ViewSheet))
            .Cast<ViewSheet>()
            .Where(sheet => !sheet.IsPlaceholder)
            .OrderBy(sheet => sheet.SheetNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(sheet => sheet.Name, StringComparer.OrdinalIgnoreCase);
    }

    public static SheetExportItem CreateItem(ViewSheet sheet, FileNameOptions? options = null)
    {
        options ??= new FileNameOptions();
        string documentName = BuildDocumentName(sheet, options);
        return new SheetExportItem
        {
            SheetId = sheet.Id,
            SheetNumber = sheet.SheetNumber,
            SheetName = documentName,
            Title = BuildDrawingTitle(sheet),
            FileName = SanitizeFileName(documentName)
        };
    }

    public static void ApplyDocumentName(SheetExportItem item, ViewSheet sheet, FileNameOptions? options = null)
    {
        options ??= new FileNameOptions();
        string documentName = BuildDocumentName(sheet, options);
        item.SheetName = documentName;
        item.Title = BuildDrawingTitle(sheet);
        item.FileName = SanitizeFileName(documentName);
    }

    public static string BuildDocumentName(ViewSheet sheet, FileNameOptions? options = null)
    {
        options ??= new FileNameOptions();
        Document doc = sheet.Document;
        Element? projectInfo = doc.ProjectInformation;

        string program = options.ProgramCode ? GetValue(projectInfo, sheet, "Program_Code") : string.Empty;
        string subProgram = options.SubProgramCode ? GetValue(projectInfo, sheet, "Sub-Program_Code") : string.Empty;
        string originator = options.Originator ? GetValue(projectInfo, sheet, "Originator") : string.Empty;
        string location = options.ProjectLocation ? GetValue(projectInfo, sheet, "Project Location") : string.Empty;
        string discipline = options.DisciplineOriginatorCode ? GetValue(sheet, projectInfo, "Discipline Originator_Code") : string.Empty;
        string subDiscipline = options.SubDisciplineOriginatorCode ? GetValue(sheet, projectInfo, "Sub-Discipline Orginator_Code") : string.Empty;
        string documentType = options.DocumentType ? GetValue(sheet, projectInfo, "Document Type") : string.Empty;
        string sheetNumber = options.SheetNumber ? GetValue(sheet, projectInfo, "Sheet Number") : string.Empty;
        if (options.SheetNumber && string.IsNullOrWhiteSpace(sheetNumber))
        {
            sheetNumber = sheet.SheetNumber ?? string.Empty;
        }

        string title = string.Concat(
            options.DrawingTitleLine1 ? GetValue(sheet, null, "Drawing Title_Line1") : string.Empty,
            options.DrawingTitleLine2 ? GetValue(sheet, null, "Drawing Title_Line2") : string.Empty,
            options.DrawingTitleLine3 ? GetValue(sheet, null, "Drawing Title_Line3") : string.Empty).Trim();

        string projectPart = JoinDashed(program, subProgram, originator, location);
        string sheetPart = string.Concat(discipline, subDiscipline);
        string combined = JoinDashed(projectPart, sheetPart, documentType, sheetNumber, title);

        if (!string.IsNullOrWhiteSpace(combined))
        {
            return combined;
        }

        return string.IsNullOrWhiteSpace(sheet.Name)
            ? (sheet.SheetNumber ?? "Sheet")
            : sheet.Name;
    }

    public static string BuildDrawingTitle(ViewSheet sheet)
    {
        return string.Concat(
            GetValue(sheet, null, "Drawing Title_Line1"),
            GetValue(sheet, null, "Drawing Title_Line2"),
            GetValue(sheet, null, "Drawing Title_Line3")).Trim();
    }

    private static string JoinDashed(params string[] parts)
    {
        return string.Join("-", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    private static string GetValue(Element? primary, Element? secondary, string parameterName)
    {
        foreach (Element host in EnumerateHosts(primary, secondary))
        {
            string value = ReadNamedParameter(host, parameterName);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    private static IEnumerable<Element> EnumerateHosts(Element? primary, Element? secondary)
    {
        if (primary is not null)
        {
            yield return primary;
        }

        if (secondary is not null && !ReferenceEquals(secondary, primary))
        {
            yield return secondary;
        }

        if (primary is ViewSheet sheet)
        {
            foreach (FamilyInstance titleBlock in TitleBlocksOn(sheet))
            {
                yield return titleBlock;
                if (titleBlock.Symbol is { } symbol)
                {
                    yield return symbol;
                }
            }
        }
        else if (secondary is ViewSheet secondarySheet)
        {
            foreach (FamilyInstance titleBlock in TitleBlocksOn(secondarySheet))
            {
                yield return titleBlock;
                if (titleBlock.Symbol is { } symbol)
                {
                    yield return symbol;
                }
            }
        }
    }

    private static IEnumerable<FamilyInstance> TitleBlocksOn(ViewSheet sheet)
    {
        return new FilteredElementCollector(sheet.Document, sheet.Id)
            .OfCategory(BuiltInCategory.OST_TitleBlocks)
            .WhereElementIsNotElementType()
            .OfType<FamilyInstance>();
    }

    private static string ReadNamedParameter(Element host, string parameterName)
    {
        Parameter? parameter = host.LookupParameter(parameterName);
        if (parameter is null)
        {
            string alternate = parameterName.Contains("Orginator", StringComparison.OrdinalIgnoreCase)
                ? parameterName.Replace("Orginator", "Originator", StringComparison.OrdinalIgnoreCase)
                : parameterName.Replace("Originator", "Orginator", StringComparison.OrdinalIgnoreCase);

            parameter = host.LookupParameter(alternate)
                        ?? host.Parameters.Cast<Parameter>().FirstOrDefault(item =>
                        {
                            string? name = item.Definition?.Name;
                            return NamesEqual(name, parameterName) || NamesEqual(name, alternate);
                        });
        }

        return ReadParameter(parameter);
    }

    private static bool NamesEqual(string? actual, string expected)
    {
        return !string.IsNullOrWhiteSpace(actual)
               && actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadParameter(Parameter? parameter)
    {
        if (parameter is null)
        {
            return string.Empty;
        }

        if (parameter.StorageType == StorageType.Integer)
        {
            if (!parameter.HasValue)
            {
                return string.Empty;
            }

            string? displayed = parameter.AsValueString();
            return string.IsNullOrWhiteSpace(displayed)
                ? parameter.AsInteger().ToString()
                : displayed.Trim();
        }

        if (!parameter.HasValue)
        {
            return string.Empty;
        }

        string? text = parameter.StorageType switch
        {
            StorageType.String => parameter.AsString() ?? parameter.AsValueString(),
            StorageType.Double => parameter.AsValueString(),
            StorageType.ElementId => parameter.AsValueString(),
            _ => parameter.AsValueString()
        };

        return string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim();
    }

    public static string SanitizeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Sheet";
        }

        var builder = new StringBuilder(name.Trim());
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            builder.Replace(invalid, '_');
        }

        string cleaned = builder.ToString().Trim().TrimEnd('.');
        if (cleaned.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
            || cleaned.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[..^4];
        }

        return string.IsNullOrWhiteSpace(cleaned) ? "Sheet" : cleaned;
    }

    public static bool ExportSheet(Document doc, string folder, ElementId sheetId, string fileName, PDFExportOptions options)
    {
        options.Combine = true;
        options.FileName = SanitizeFileName(fileName);

        var ids = new List<ElementId> { sheetId };
        return doc.Export(folder, ids, options);
    }

    public static IReadOnlyList<DwgSetupChoice> GetDwgSetups(Document doc)
    {
        var setups = new List<DwgSetupChoice>();

        try
        {
            ExportDWGSettings? active = ExportDWGSettings.GetActivePredefinedSettings(doc);

            IEnumerable<ExportDWGSettings> stored = new FilteredElementCollector(doc)
                .OfClass(typeof(ExportDWGSettings))
                .Cast<ExportDWGSettings>();

            IEnumerable<string> names = ExportDWGSettings.ListNames(doc);
            if (names.Any())
            {
                stored = names
                    .Select(name => ExportDWGSettings.FindByName(doc, name))
                    .Where(settings => settings is not null)
                    .Cast<ExportDWGSettings>();
            }

            foreach (ExportDWGSettings settings in stored.OrderBy(item => item.Name))
            {
                string name = settings.Name;
                if (active is not null && settings.Id == active.Id)
                {
                    name += " (active in model)";
                }

                setups.Add(new DwgSetupChoice
                {
                    Name = name,
                    Settings = settings
                });
            }
        }
        catch
        {
            setups.Clear();
        }

        if (setups.Count == 0)
        {
            setups.Add(new DwgSetupChoice
            {
                Name = "Revit default DWG settings",
                Settings = null
            });
        }

        return setups;
    }

    public static DwgSetupChoice GetDefaultDwgSetup(IReadOnlyList<DwgSetupChoice> setups, Document doc)
    {
        ExportDWGSettings? active = ExportDWGSettings.GetActivePredefinedSettings(doc);
        if (active is not null)
        {
            DwgSetupChoice? match = setups.FirstOrDefault(item => item.Settings?.Id == active.Id);
            if (match is not null)
            {
                return match;
            }
        }

        return setups[0];
    }

    public static bool ExportSheetDwg(Document doc, string folder, ElementId sheetId, string fileName, DWGExportOptions options)
    {
        var ids = new List<ElementId> { sheetId };
        return doc.Export(folder, SanitizeFileName(fileName), ids, options);
    }
}
