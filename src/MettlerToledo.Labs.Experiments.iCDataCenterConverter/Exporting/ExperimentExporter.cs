// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text.RegularExpressions;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Converters.Xml;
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
    private readonly IExperimentXmlConverter _xmlConverter;
    private readonly ILogger<ExperimentExporter> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ExperimentExporter"/>.
    /// </summary>
    public ExperimentExporter(
        IExperimentsPublicApiClient client,
        IExportDirectoryCreator directoryCreator,
        IExportFileWriter fileWriter,
        IExperimentXmlConverter xmlConverter,
        ILogger<ExperimentExporter> logger)
    {
        _client = client;
        _directoryCreator = directoryCreator;
        _fileWriter = fileWriter;
        _xmlConverter = xmlConverter;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Export(Guid experimentId, IReadOnlyCollection<ExportFileType> fileTypes, CancellationToken cancellationToken)
    {
        var experiment = await _client.GetExperiment(experimentId, cancellationToken);
        var experimentName = string.IsNullOrWhiteSpace(experiment.Name) ? experimentId.ToString() : experiment.Name;

        var fileExports = await GetFileExports(experimentId, experimentName, experiment, fileTypes, cancellationToken);
        if (fileExports.Count == 0)
        {
            _logger.LogInformation("Concluded experiment {ExperimentName} has no files to export.", experimentName);
            return;
        }

        foreach (var fileExport in fileExports)
        {
            await fileExport();
        }

        _logger.LogInformation("Finished exporting concluded experiment {ExperimentName}.", experimentName);
    }

    /// <summary>
    /// Gathers what to export without downloading anything yet, each returned function downloads and writes one file.
    /// </summary>
    private async Task<IReadOnlyList<Func<Task>>> GetFileExports(
        Guid experimentId,
        string experimentName,
        ExperimentJson experiment,
        IReadOnlyCollection<ExportFileType> fileTypes,
        CancellationToken cancellationToken)
    {
        var fileExports = new List<Func<Task>>();

        if (fileTypes.Contains(ExportFileType.Pdf))
        {
            fileExports.Add(ReportFileExport(experimentId, experimentName, ReportFileType.Pdf, cancellationToken));
        }

        if (fileTypes.Contains(ExportFileType.Docx))
        {
            fileExports.Add(ReportFileExport(experimentId, experimentName, ReportFileType.Docx, cancellationToken));
        }

        if (fileTypes.Contains(ExportFileType.Json))
        {
            fileExports.Add(() => ExportFile(
                experimentId,
                experimentName,
                $"{experimentName}.json",
                () => _client.DownloadExperimentJson(experimentId, cancellationToken),
                cancellationToken));
        }

        if (fileTypes.Contains(ExportFileType.Xml))
        {
            fileExports.Add(() => ExportFile(
                experimentId,
                experimentName,
                $"{experimentName}.xml",
                () => _client.DownloadExperimentJson(experimentId, cancellationToken),
                cancellationToken,
                (experimentJson, output, token) => _xmlConverter.Convert(experiment, experimentJson, output, token)));
        }

        if (fileTypes.Contains(ExportFileType.Spc) || fileTypes.Contains(ExportFileType.Csv))
        {
            fileExports.AddRange(await GetAnalyticalDataFileExports(experimentId, experimentName, experiment, fileTypes, cancellationToken));
        }

        return fileExports;
    }

    private Func<Task> ReportFileExport(
        Guid experimentId,
        string experimentName,
        ReportFileType format,
        CancellationToken cancellationToken) =>
        () => ExportFile(
            experimentId,
            experimentName,
            $"{experimentName}{format.GetFileExtension()}",
            () => _client.DownloadReport(experimentId, format, cancellationToken),
            cancellationToken);

    /// <summary>
    /// Downloads the file and writes it into the experiment directory, which is created when the first file is written.
    /// </summary>
    private async Task ExportFile(
        Guid experimentId,
        string experimentName,
        string fileName,
        Func<Task<DownloadedFile>> download,
        CancellationToken cancellationToken,
        Func<Stream, Stream, CancellationToken, Task>? convert = null)
    {
        try
        {
            using var downloadedFile = await download();
            var directory = _directoryCreator.CreateDirectory(experimentName);
            var filePath = convert is null
                ? await _fileWriter.Write(directory, fileName, downloadedFile.Content, cancellationToken)
                : await _fileWriter.Write(
                    directory,
                    fileName,
                    (output, token) => convert(downloadedFile.Content, output, token),
                    cancellationToken);

            _logger.LogDebug("Exported {FilePath}.", filePath);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Failed to export {FileName} of concluded experiment {ExperimentId}.", fileName, experimentId);
        }
    }

    private async Task<IEnumerable<Func<Task>>> GetAnalyticalDataFileExports(
        Guid experimentId,
        string experimentName,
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
            .Select(dataFile => (Func<Task>)(() => ExportFile(
                experimentId,
                experimentName,
                GetAnalyticalDataFileName(experiment, dataFile),
                () => _client.DownloadAnalyticalDataFile(dataFile.StageId, dataFile.Instrument, dataFile.DataName, cancellationToken),
                cancellationToken)))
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
}
