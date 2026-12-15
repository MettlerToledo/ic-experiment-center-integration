// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

/// <summary>
/// A client for the iC Experiment Center public experiments API.
/// </summary>
public interface IExperimentsPublicApiClient
{
    /// <summary>
    /// Opens the experiment state change events stream.
    /// </summary>
    IAsyncEnumerable<ExperimentStateChangeJson> StreamStateChanges(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the experiment without its trend values.
    /// </summary>
    Task<ExperimentJson> GetExperiment(Guid experimentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the experiment report in the requested format.
    /// </summary>
    Task<DownloadedFile> DownloadReport(
        Guid experimentId,
        ReportFileType format,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the experiment as JSON, including its trend values.
    /// </summary>
    Task<DownloadedFile> DownloadExperimentJson(Guid experimentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a planned experiment from the experiment JSON. Requires a user that may create experiments.
    /// </summary>
    Task ImportExperiment(ExperimentJson experiment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the analytical data files (SPC / CSV) across all stages of the experiment.
    /// </summary>
    Task<IReadOnlyList<AnalyticalDataFileJson>> GetAnalyticalDataFiles(
        Guid experimentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads an analytical data file of a stage.
    /// </summary>
    Task<DownloadedFile> DownloadAnalyticalDataFile(
        Guid stageId,
        string instrument,
        string dataName,
        CancellationToken cancellationToken = default);
}
