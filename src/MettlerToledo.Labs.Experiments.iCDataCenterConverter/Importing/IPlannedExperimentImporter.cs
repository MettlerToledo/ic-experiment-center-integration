// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Imports planned experiment files into the iC Experiment Center.
/// </summary>
public interface IPlannedExperimentImporter
{
    /// <summary>
    /// Imports the file and deletes it. A file that can't be imported is renamed to .xml.error and the reasons are
    /// written to .xml.error.log.
    /// </summary>
    Task Import(string filePath, CancellationToken cancellationToken = default);
}
