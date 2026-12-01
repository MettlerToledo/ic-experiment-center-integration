// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Converters.Xml;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Exporting;

public class ExperimentExporterTests
{
    private const string ExperimentName = "My Experiment";
    private const string ExperimentDirectory = @"C:\exports\My Experiment";

    private static readonly Guid ExperimentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FirstStageId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SecondStageId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly IExperimentsPublicApiClient _client = Substitute.For<IExperimentsPublicApiClient>();
    private readonly IExportDirectoryCreator _directoryCreator = Substitute.For<IExportDirectoryCreator>();
    private readonly IExportFileWriter _fileWriter = Substitute.For<IExportFileWriter>();
    private readonly IExperimentXmlConverter _xmlConverter = Substitute.For<IExperimentXmlConverter>();
    private readonly ExperimentJson _experiment = Experiment(StageTypeJson.CrystallizationStage, StageTypeJson.DistillationOfProductStage);

    public ExperimentExporterTests()
    {
        _client.GetExperiment(ExperimentId, Arg.Any<CancellationToken>()).Returns(_experiment);
        _client.DownloadReport(ExperimentId, Arg.Any<ReportFileType>(), Arg.Any<CancellationToken>())
            .Returns(_ => NewFile());
        _client.DownloadExperimentJson(ExperimentId, Arg.Any<CancellationToken>())
            .Returns(_ => NewFile());
        _client.DownloadAnalyticalDataFile(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => NewFile());
        _directoryCreator.CreateDirectory(ExperimentName).Returns(ExperimentDirectory);
    }

    [Fact]
    public async Task Export_ReportsAndJson_WritesFilesNamedAfterExperiment()
    {
        await Export(ExportFileType.Pdf, ExportFileType.Docx, ExportFileType.Json);

        await ShouldHaveWritten("My Experiment.pdf");
        await ShouldHaveWritten("My Experiment.docx");
        await ShouldHaveWritten("My Experiment.json");
        await _client.Received(1).DownloadReport(ExperimentId, ReportFileType.Pdf, Arg.Any<CancellationToken>());
        await _client.Received(1).DownloadReport(ExperimentId, ReportFileType.Docx, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_Xml_ConvertsDownloadedExperimentJsonIntoXmlFile()
    {
        var downloadedJson = NewFile();
        _client.DownloadExperimentJson(ExperimentId, Arg.Any<CancellationToken>()).Returns(downloadedJson);
        Func<Stream, CancellationToken, Task>? writeContent = null;
        _fileWriter.Write(ExperimentDirectory, "My Experiment.xml", Arg.Do<Func<Stream, CancellationToken, Task>>(write => writeContent = write), Arg.Any<CancellationToken>())
            .Returns(Path.Combine(ExperimentDirectory, "My Experiment.xml"));

        await Export(ExportFileType.Xml);
        using var output = new MemoryStream();
        await writeContent.ShouldNotBeNull()(output, TestContext.Current.CancellationToken);

        await _xmlConverter.Received(1).Convert(_experiment, downloadedJson.Content, output, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_OnlyReportTypes_DoesNotListAnalyticalData()
    {
        await Export(ExportFileType.Pdf);

        await _client.DidNotReceive().GetAnalyticalDataFiles(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_Spc_WritesSpcFilesNamedByStageAndInstrumentAndSkipsCsv()
    {
        GivenAnalyticalDataFiles(
            DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.SpcDataName),
            DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.BackgroundSpcDataName),
            DataFile(SecondStageId, PublicApiUrlConstants.RamanInstrumentName, PublicApiUrlConstants.SpcDataName),
            DataFile(SecondStageId, PublicApiUrlConstants.FbrmInstrumentName, PublicApiUrlConstants.CsvDataName));

        await Export(ExportFileType.Spc);

        await ShouldHaveWritten("Stage 1 - Crystallization - IR.spc");
        await ShouldHaveWritten("Stage 1 - Crystallization - IR background.spc");
        await ShouldHaveWritten("Stage 2 - Distillation Of Product - Raman.spc");
        await _client.Received(1).DownloadAnalyticalDataFile(
            FirstStageId,
            PublicApiUrlConstants.IrInstrumentName,
            PublicApiUrlConstants.BackgroundSpcDataName,
            Arg.Any<CancellationToken>());
        await _client.DidNotReceive().DownloadAnalyticalDataFile(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            PublicApiUrlConstants.CsvDataName,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_Csv_WritesFbrmCsvOnly()
    {
        GivenAnalyticalDataFiles(
            DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.SpcDataName),
            DataFile(SecondStageId, PublicApiUrlConstants.FbrmInstrumentName, PublicApiUrlConstants.CsvDataName));

        await Export(ExportFileType.Csv);

        await ShouldHaveWritten("Stage 2 - Distillation Of Product - FBRM.csv");
        await _fileWriter.Received(1).Write(ExperimentDirectory, Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_SameStageFileFromSeveralRuns_WritesItOnce()
    {
        GivenAnalyticalDataFiles(
            DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.SpcDataName),
            DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.SpcDataName));

        await Export(ExportFileType.Spc);

        await _fileWriter.Received(1).Write(ExperimentDirectory, Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_UnknownStageType_NamesFileByStageNumberOnly()
    {
        _client.GetExperiment(ExperimentId, Arg.Any<CancellationToken>()).Returns(Experiment(StageTypeJson.Unknown));
        GivenAnalyticalDataFiles(DataFile(FirstStageId, PublicApiUrlConstants.IrInstrumentName, PublicApiUrlConstants.SpcDataName));

        await Export(ExportFileType.Spc);

        await ShouldHaveWritten("Stage 1 - IR.spc");
    }

    [Fact]
    public async Task Export_DownloadFails_LogsAndWritesOtherFiles()
    {
        _client.DownloadReport(ExperimentId, ReportFileType.Pdf, Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("boom"));

        await Export(ExportFileType.Pdf, ExportFileType.Json);

        await ShouldHaveWritten("My Experiment.json");
        await _fileWriter.Received(1).Write(ExperimentDirectory, Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Export_SeveralFiles_DownloadsEachFileOnlyAfterThePreviousOneIsWritten()
    {
        await Export(ExportFileType.Pdf, ExportFileType.Json);

        Received.InOrder(() =>
        {
            _client.DownloadReport(ExperimentId, ReportFileType.Pdf, Arg.Any<CancellationToken>());
            _directoryCreator.CreateDirectory(ExperimentName);
            _fileWriter.Write(ExperimentDirectory, "My Experiment.pdf", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
            _client.DownloadExperimentJson(ExperimentId, Arg.Any<CancellationToken>());
            _directoryCreator.CreateDirectory(ExperimentName);
            _fileWriter.Write(ExperimentDirectory, "My Experiment.json", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Export_AllDownloadsFail_DoesNotCreateDirectory()
    {
        _client.DownloadReport(ExperimentId, Arg.Any<ReportFileType>(), Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("boom"));

        await Export(ExportFileType.Pdf, ExportFileType.Docx);

        _directoryCreator.DidNotReceive().CreateDirectory(Arg.Any<string>());
    }

    [Fact]
    public async Task Export_ListingAnalyticalDataFails_StillWritesReport()
    {
        _client.GetAnalyticalDataFiles(ExperimentId, Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("boom"));

        await Export(ExportFileType.Pdf, ExportFileType.Spc);

        await ShouldHaveWritten("My Experiment.pdf");
    }

    [Fact]
    public async Task Export_NoFilesToExport_DoesNotCreateDirectory()
    {
        GivenAnalyticalDataFiles();

        await Export(ExportFileType.Csv);

        _directoryCreator.DidNotReceive().CreateDirectory(Arg.Any<string>());
    }

    private Task Export(params ExportFileType[] fileTypes) =>
        new ExperimentExporter(_client, _directoryCreator, _fileWriter, _xmlConverter, NullLogger<ExperimentExporter>.Instance)
            .Export(ExperimentId, fileTypes, TestContext.Current.CancellationToken);

    private Task<string> ShouldHaveWritten(string fileName) =>
        _fileWriter.Received(1).Write(ExperimentDirectory, fileName, Arg.Any<Stream>(), Arg.Any<CancellationToken>());

    private void GivenAnalyticalDataFiles(params AnalyticalDataFileJson[] files) =>
        _client.GetAnalyticalDataFiles(ExperimentId, Arg.Any<CancellationToken>()).Returns(files);

    private static ExperimentJson Experiment(params StageTypeJson[] stageTypes)
    {
        var experiment = new ExperimentJson { Id = ExperimentId, Name = ExperimentName };
        Guid[] stageIds = [FirstStageId, SecondStageId];
        for (var index = 0; index < stageTypes.Length; index++)
        {
            experiment.Process.Stages.Add(new StageJson { Id = stageIds[index], StageType = stageTypes[index] });
        }

        return experiment;
    }

    private static AnalyticalDataFileJson DataFile(Guid stageId, string instrument, string dataName) =>
        new() { InstrumentRunId = Guid.NewGuid(), StageId = stageId, Instrument = instrument, DataName = dataName };

    private static DownloadedFile NewFile() =>
        new("server-name", new MemoryStream(new byte[] { 1, 2, 3 }));
}
