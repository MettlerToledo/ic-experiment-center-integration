// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Writes exported files to storage.
/// </summary>
public interface IExportFileWriter
{
    /// <summary>
    /// Writes the content to a new file in the directory and returns the full path it was written to.
    /// </summary>
    Task<string> Write(string directory, string fileName, Stream content, CancellationToken cancellationToken = default);
}
