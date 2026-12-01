// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Diagnostics;
using System.Net;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Exports the files of each experiment that becomes concluded on the public experiments API state change stream.
/// </summary>
public sealed class ConcludedExperimentExporter : IConcludedExperimentExporter
{
    private readonly IExperimentsPublicApiClient _client;
    private readonly IExperimentExporter _experimentExporter;
    private readonly ConcludedExperimentExportOptions _options;
    private readonly ILogger<ConcludedExperimentExporter> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ConcludedExperimentExporter"/>.
    /// </summary>
    public ConcludedExperimentExporter(
        IExperimentsPublicApiClient client,
        IExperimentExporter experimentExporter,
        IOptions<ConcludedExperimentExportOptions> options,
        ILogger<ConcludedExperimentExporter> logger)
    {
        _client = client;
        _experimentExporter = experimentExporter;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Run(IReadOnlyCollection<ExportFileType> fileTypes, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Watching for concluded experiments. Exporting {FileTypes}.",
            string.Join(", ", fileTypes));

        var reconnectDelay = _options.InitialReconnectDelay;
        while (!cancellationToken.IsCancellationRequested)
        {
            var connectedAt = Stopwatch.GetTimestamp();
            try
            {
                await ExportConcludedExperiments(fileTypes, cancellationToken);
                _logger.LogWarning("The experiment state change stream was closed by the server.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (HttpRequestException exception) when (IsAccessDenied(exception))
            {
                _logger.LogCritical("The server rejected the API key ({StatusCode}). Stopping.", exception.StatusCode);
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning("Lost connection to the experiment state change stream: {Error}", exception.Message);
            }

            if (Stopwatch.GetElapsedTime(connectedAt) >= _options.MaxReconnectDelay)
            {
                reconnectDelay = _options.InitialReconnectDelay;
            }

            _logger.LogInformation("Reconnecting in {ReconnectDelay}.", reconnectDelay);
            try
            {
                await Task.Delay(reconnectDelay, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            reconnectDelay = reconnectDelay * 2 > _options.MaxReconnectDelay ? _options.MaxReconnectDelay : reconnectDelay * 2;
        }

        _logger.LogInformation("Stopped watching for concluded experiments.");
    }

    private static bool IsAccessDenied(HttpRequestException exception) =>
        exception.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    private async Task ExportConcludedExperiments(IReadOnlyCollection<ExportFileType> fileTypes, CancellationToken cancellationToken)
    {
        await foreach (var stateChange in _client.StreamStateChanges(cancellationToken))
        {
            if (stateChange.State == ExperimentStateJson.Concluded)
            {
                await ExportExperiment(stateChange.ExperimentId, fileTypes, cancellationToken);
            }
        }
    }

    private async Task ExportExperiment(
        Guid experimentId,
        IReadOnlyCollection<ExportFileType> fileTypes,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.ExperimentExportTimeout);

        try
        {
            await _experimentExporter.Export(experimentId, fileTypes, timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            _logger.LogError(
                "Timed out after {Timeout} exporting concluded experiment {ExperimentId}.",
                _options.ExperimentExportTimeout,
                experimentId);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to export concluded experiment {ExperimentId}.", experimentId);
        }
    }
}
