// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Exports the files of a single experiment.
/// </summary>
public interface IExperimentExporter
{
    /// <summary>
    /// Exports the requested file types of the experiment into a new directory named after the experiment.
    /// </summary>
    Task Export(Guid experimentId, IReadOnlyCollection<ExportFileType> fileTypes, CancellationToken cancellationToken);
}
