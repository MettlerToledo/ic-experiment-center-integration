// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Creates directories that exported files are written into.
/// </summary>
public interface IExportDirectoryCreator
{
    /// <summary>
    /// Creates a new directory with the name under the output directory and returns its full path.
    /// </summary>
    string CreateDirectory(string name);
}
