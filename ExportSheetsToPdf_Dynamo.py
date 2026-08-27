# Dynamo Python Script (CPython3) — Revit 2025
# Input:  IN[0] = sheets from your existing graph (single sheet or list)
# Output: OUT  = list of export results
# Setup:  Python node engine = CPython3, one input wired to your sheets.

import os
import re
import clr

clr.AddReference("RevitAPI")
clr.AddReference("RevitServices")
clr.AddReference("System")
clr.AddReference("System.Windows.Forms")

from System.Collections.Generic import List
from System.Windows.Forms import (
    DialogResult,
    FolderBrowserDialog,
    Form,
    FormStartPosition,
)

from Autodesk.Revit.DB import (
    ColorDepthType,
    ElementId,
    ExportPaperFormat,
    PDFExportOptions,
    PDFExportQualityType,
    PageOrientationType,
    PaperPlacementType,
    RasterQualityType,
    ViewSheet,
    ZoomType,
)
from RevitServices.Persistence import DocumentManager

doc = DocumentManager.Instance.CurrentDBDocument


def to_list(value):
    if value is None:
        return []
    if isinstance(value, (list, tuple)):
        return list(value)
    try:
        return list(value)
    except TypeError:
        return [value]


def sanitize_filename(name):
    cleaned = re.sub(r'[<>:"/\\|?*]', "_", str(name)).strip().rstrip(".")
    return cleaned or "Sheet"


def pick_folder():
    owner = Form()
    owner.TopMost = True
    owner.StartPosition = FormStartPosition.Manual
    owner.Width = 0
    owner.Height = 0
    owner.Show()
    owner.Activate()

    dialog = FolderBrowserDialog()
    dialog.Description = "Select folder for individual PDF export"
    dialog.ShowNewFolderButton = True

    result = dialog.ShowDialog(owner)
    folder = dialog.SelectedPath if result == DialogResult.OK else None
    owner.Dispose()
    return folder


def make_options():
    options = PDFExportOptions()
    options.Combine = True
    options.HideCropBoundaries = True
    options.HideReferencePlane = True
    options.HideScopeBoxes = True
    options.HideUnreferencedViewTags = True
    options.ColorDepth = ColorDepthType.Color
    options.ExportQuality = PDFExportQualityType.DPI300
    options.PaperFormat = ExportPaperFormat.Default
    options.PaperOrientation = PageOrientationType.Auto
    options.PaperPlacement = PaperPlacementType.Center
    options.RasterQuality = RasterQualityType.High
    options.AlwaysUseRaster = False
    options.StopOnError = False
    options.ViewLinksInBlue = False
    options.ZoomType = ZoomType.FitToPage
    return options


sheets = []
for item in to_list(IN[0]):
    element = UnwrapElement(item)
    if isinstance(element, ViewSheet):
        sheets.append(element)

if not sheets:
    OUT = "No sheets received. Wire your sheet list into IN[0]."
else:
    folder = pick_folder()
    if not folder:
        OUT = "Folder picker cancelled. No PDFs exported."
    else:
        options = make_options()
        results = []
        used_names = set()

        for sheet in sheets:
            sheet_name = (sheet.Name or "").strip()
            file_name = sanitize_filename(sheet_name or sheet.SheetNumber)
            if file_name.lower() in used_names:
                file_name = sanitize_filename(
                    "{} - {}".format(sheet_name or "Sheet", sheet.SheetNumber)
                )
            suffix = 1
            unique_name = file_name
            while unique_name.lower() in used_names:
                suffix += 1
                unique_name = "{}_{}".format(file_name, suffix)
            file_name = unique_name
            used_names.add(file_name.lower())

            options.FileName = file_name
            view_ids = List[ElementId]()
            view_ids.Add(sheet.Id)

            try:
                exported = doc.Export(folder, view_ids, options)
                pdf_path = os.path.join(folder, file_name + ".pdf")
                if exported:
                    results.append("OK: {}".format(pdf_path))
                else:
                    results.append("FAIL: {} - {}".format(sheet.SheetNumber, sheet.Name))
            except Exception as ex:
                results.append(
                    "FAIL: {} - {} ({})".format(sheet.SheetNumber, sheet.Name, ex)
                )

        OUT = results
