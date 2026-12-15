// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Options for the import of planned experiment files.
/// </summary>
public sealed class PlannedExperimentImportOptions
{
    /// <summary>
    /// The folder watched for planned experiment files.
    /// </summary>
    public string ImportFolder { get; set; } = string.Empty;

    /// <summary>
    /// How often the folder is searched for files the watcher missed or that were still being written.
    /// </summary>
    public TimeSpan RescanInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The maximum time for the import of one experiment.
    /// </summary>
    public TimeSpan ExperimentImportTimeout { get; set; } = TimeSpan.FromMinutes(5);
}
