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

    /// <summary>
    /// Creates a new file in the directory to write the content into it, and returns the full path it was written to.
    /// </summary>
    Task<string> Write(
        string directory,
        string fileName,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken = default);
}
