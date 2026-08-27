namespace PDFExport.Models;

public sealed class FileNameOptions
{
    public List<FileNamePart> Parts { get; init; } = CreateDefaultParts();

    public static readonly IReadOnlyList<string> AvailableParameters =
    [
        "Program_Code",
        "Sub-Program_Code",
        "Originator",
        "Project Location",
        "Discipline Originator_Code",
        "Sub-Discipline Orginator_Code",
        "Document Type",
        "Sheet Number",
        "Sheet Name",
        "Drawing Title_Line1",
        "Drawing Title_Line2",
        "Drawing Title_Line3"
    ];

    public static readonly IReadOnlyList<string> AvailableSeparators =
    [
        "-",
        ",",
        "'",
        "_",
        " "
    ];

    public static List<FileNamePart> CreateDefaultParts()
    {
        return
        [
            new FileNamePart { ParameterName = "Program_Code", Separator = "-" },
            new FileNamePart { ParameterName = "Sub-Program_Code", Separator = "-" },
            new FileNamePart { ParameterName = "Originator", Separator = "-" },
            new FileNamePart { ParameterName = "Project Location", Separator = "-" },
            new FileNamePart { ParameterName = "Discipline Originator_Code", Separator = "" },
            new FileNamePart { ParameterName = "Sub-Discipline Orginator_Code", Separator = "-" },
            new FileNamePart { ParameterName = "Document Type", Separator = "-" },
            new FileNamePart { ParameterName = "Sheet Number", Separator = "" }
        ];
    }
}
