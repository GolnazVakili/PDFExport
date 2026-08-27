namespace PDFExport.Models;

public sealed class FileNameOptions
{
    public bool ProgramCode { get; init; } = true;
    public bool SubProgramCode { get; init; } = true;
    public bool Originator { get; init; } = true;
    public bool ProjectLocation { get; init; } = true;
    public bool DisciplineOriginatorCode { get; init; } = true;
    public bool SubDisciplineOriginatorCode { get; init; } = true;
    public bool DocumentType { get; init; } = true;
    public bool SheetNumber { get; init; } = true;
    public bool DrawingTitleLine1 { get; init; }
    public bool DrawingTitleLine2 { get; init; }
    public bool DrawingTitleLine3 { get; init; }
}
