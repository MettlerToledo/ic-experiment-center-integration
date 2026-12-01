// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// The file types that can be exported for a concluded experiment.
/// </summary>
public enum ExportFileType
{
    /// <summary>
    /// The experiment report as PDF.
    /// </summary>
    Pdf,

    /// <summary>
    /// The experiment report as Word document.
    /// </summary>
    Docx,

    /// <summary>
    /// The experiment, including its trend values, as JSON.
    /// </summary>
    Json,

    /// <summary>
    /// The iC IR and iC Raman SPC files of each stage.
    /// </summary>
    Spc,

    /// <summary>
    /// The iC FBRM CSV files of each stage.
    /// </summary>
    Csv,

    /// <summary>
    /// XML report of experiment.
    /// </summary>
    Xml,
}
