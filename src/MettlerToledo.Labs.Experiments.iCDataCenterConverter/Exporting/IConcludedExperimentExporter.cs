// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Watches an iC Experiment Center for concluded experiments and exports the files of each one.
/// </summary>
public interface IConcludedExperimentExporter
{
    /// <summary>
    /// Monitors the experiment state change stream and exports the given file types
    /// for every experiment that becomes concluded.
    /// </summary>
    Task Run(IReadOnlyCollection<ExportFileType> fileTypes, CancellationToken cancellationToken);
}
