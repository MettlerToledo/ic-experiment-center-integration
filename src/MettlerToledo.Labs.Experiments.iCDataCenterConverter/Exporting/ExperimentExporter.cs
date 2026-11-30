// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text.RegularExpressions;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using Microsoft.Extensions.Logging;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Exports the experiment reports.
/// </summary>
public sealed partial class ExperimentExporter : IExperimentExporter
{
    private const string StageTypeSuffix = "Stage";

    private readonly IExperimentsPublicApiClient _client;
    private readonly IExportDirectoryCreator _directoryCreator;
    private readonly IExportFileWriter _fileWriter;
    private readonly ILogger<ExperimentExporter> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ExperimentExporter"/>.
    /// </summary>
    public ExperimentExporter(
        IExperimentsPublicApiClient client,
        IExportDirectoryCreator directoryCreator,
        IExportFileWriter fileWriter,
        ILogger<ExperimentExporter> logger)
    {
        _client = client;
        _directoryCreator = directoryCreator;
        _fileWriter = fileWriter;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Export(
        Guid experimentId,
        IReadOnlyCollection<ExportFileType> fileTypes,
        CancellationToken cancellationToken)
    {
        var experiment = await _client.GetExperiment(experimentId, cancellationToken);
        var experimentName = string.IsNullOrWhiteSpace(experiment.Name) ? experimentId.ToString() : experiment.Name;

        var files = await GetExportFiles(experimentId, experimentName, experiment, fileTypes, cancellationToken);
        if (files.Count == 0)
        {
            _logger.LogInformation("Concluded experiment {ExperimentName} has no files to export.", experimentName);
            return;
        }

        var directory = _directoryCreator.CreateDirectory(experimentName);
        foreach (var file in files)
        {
            await WriteFile(experimentId, directory, file, cancellationToken);
        }

        _logger.LogInformation("Exported concluded experiment {ExperimentName} to {Directory}.", experimentName, directory);
    }

    private async Task WriteFile(Guid experimentId, string directory, ExportFile file, CancellationToken cancellationToken)
    {
        try
        {
            using var download = await file.Download(cancellationToken);
            var filePath = await _fileWriter.Write(directory, file.FileName, download.Content, cancellationToken);

            _logger.LogDebug("Exported {FilePath}.", filePath);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Failed to export {FileName} of concluded experiment {ExperimentId}.", file.FileName, experimentId);
        }
    }

    private async Task<IReadOnlyList<ExportFile>> GetExportFiles(
        Guid experimentId,
        string experimentName,
        ExperimentJson experiment,
        IReadOnlyCollection<ExportFileType> fileTypes,
        CancellationToken cancellationToken)
    {
        var files = new List<ExportFile>();

        if (fileTypes.Contains(ExportFileType.Pdf))
        {
            files.Add(ReportFile(experimentId, experimentName, ReportFileType.Pdf));
        }

        if (fileTypes.Contains(ExportFileType.Docx))
        {
            files.Add(ReportFile(experimentId, experimentName, ReportFileType.Docx));
        }

        if (fileTypes.Contains(ExportFileType.Json))
        {
            files.Add(new ExportFile(
                $"{experimentName}.json",
                token => _client.DownloadExperimentJson(experimentId, token)));
        }

        if (fileTypes.Contains(ExportFileType.Spc) || fileTypes.Contains(ExportFileType.Csv))
        {
            files.AddRange(await GetAnalyticalDataExportFiles(experimentId, experiment, fileTypes, cancellationToken));
        }

        return files;
    }

    private ExportFile ReportFile(Guid experimentId, string experimentName, ReportFileType format) =>
        new($"{experimentName}{format.GetFileExtension()}", token => _client.DownloadReport(experimentId, format, token));

    private async Task<IEnumerable<ExportFile>> GetAnalyticalDataExportFiles(
        Guid experimentId,
        ExperimentJson experiment,
        IReadOnlyCollection<ExportFileType> fileTypes,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AnalyticalDataFileJson> dataFiles;
        try
        {
            dataFiles = await _client.GetAnalyticalDataFiles(experimentId, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Failed to list the analytical data files of concluded experiment {ExperimentId}.", experimentId);
            return [];
        }

        return dataFiles
            .Where(dataFile => GetExportFileType(dataFile.DataName) is { } fileType && fileTypes.Contains(fileType))
            .DistinctBy(dataFile => (dataFile.StageId, dataFile.Instrument, dataFile.DataName))
            .Select(dataFile => new ExportFile(
                GetAnalyticalDataFileName(experiment, dataFile),
                token => _client.DownloadAnalyticalDataFile(dataFile.StageId, dataFile.Instrument, dataFile.DataName, token)))
            .ToList();
    }

    private static ExportFileType? GetExportFileType(string dataName) => dataName switch
    {
        PublicApiUrlConstants.SpcDataName or PublicApiUrlConstants.BackgroundSpcDataName => ExportFileType.Spc,
        PublicApiUrlConstants.CsvDataName => ExportFileType.Csv,
        _ => null,
    };

    private static string GetAnalyticalDataFileName(ExperimentJson experiment, AnalyticalDataFileJson dataFile)
    {
        var stages = experiment.Process.Stages;
        var stageIndex = stages.Select(stage => stage.Id).ToList().IndexOf(dataFile.StageId);
        var stageName = stageIndex < 0
            ? $"Stage {dataFile.StageId}"
            : GetStageName(stageIndex + 1, stages[stageIndex].StageType);

        var instrumentName = dataFile.Instrument switch
        {
            PublicApiUrlConstants.IrInstrumentName => "IR",
            PublicApiUrlConstants.RamanInstrumentName => "Raman",
            PublicApiUrlConstants.FbrmInstrumentName => "FBRM",
            _ => dataFile.Instrument,
        };

        return dataFile.DataName switch
        {
            PublicApiUrlConstants.BackgroundSpcDataName => $"{stageName} - {instrumentName} background.spc",
            PublicApiUrlConstants.CsvDataName => $"{stageName} - {instrumentName}.csv",
            _ => $"{stageName} - {instrumentName}.spc",
        };
    }

    private static string GetStageName(int stageNumber, StageTypeJson stageType)
    {
        if (stageType == StageTypeJson.Unknown)
        {
            return $"Stage {stageNumber}";
        }

        var typeName = stageType.ToString();
        if (typeName.EndsWith(StageTypeSuffix, StringComparison.Ordinal))
        {
            typeName = typeName[..^StageTypeSuffix.Length];
        }

        return $"Stage {stageNumber} - {WordBoundary().Replace(typeName, " ")}";
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex WordBoundary();

    private sealed record ExportFile(string FileName, Func<CancellationToken, Task<DownloadedFile>> Download);
}
