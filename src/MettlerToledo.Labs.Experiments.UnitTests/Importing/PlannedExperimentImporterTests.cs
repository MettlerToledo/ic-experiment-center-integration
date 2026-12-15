// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions.TestingHelpers;
using System.Net;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.Import.PlannedExperimentXml;

namespace MettlerToledo.Labs.Experiments.UnitTests.Importing;

public class PlannedExperimentImporterTests
{
    private const string FilePath = @"C:\import\Exp 0001.xml";
    private const string ErrorFilePath = FilePath + ".error";
    private const string ErrorLogFilePath = FilePath + ".error.log";

    private readonly MockFileSystem _fileSystem = new();
    private readonly IProjectProvider _projectProvider = Substitute.For<IProjectProvider>();
    private readonly IExperimentsPublicApiClient _client = Substitute.For<IExperimentsPublicApiClient>();
    private readonly PlannedExperimentImporter _importer;

    public PlannedExperimentImporterTests()
    {
        _importer = new PlannedExperimentImporter(
            _fileSystem,
            new PlannedExperimentXmlValidator(),
            new PlannedExperimentJsonConverter(),
            _projectProvider,
            _client,
            Options.Create(new PlannedExperimentImportOptions()),
            NullLogger<PlannedExperimentImporter>.Instance);
    }

    [Fact]
    public async Task Import_ValidFile_ProjectEnsuredExperimentImportedAndFileDeleted()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(Create()));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        await _projectProvider.Received(1).EnsureProjectExists("PROJ2017", Arg.Any<CancellationToken>());
        await _client.Received(1).ImportExperiment(
            Arg.Is<ExperimentJson>(experiment => experiment.UniqueElnId == "Exp 0001" && experiment.Project == "PROJ2017"),
            Arg.Any<CancellationToken>());
        _fileSystem.File.Exists(FilePath).ShouldBeFalse();
        _fileSystem.File.Exists(ErrorFilePath).ShouldBeFalse();
        _fileSystem.File.Exists(ErrorLogFilePath).ShouldBeFalse();
    }

    [Fact]
    public async Task Import_FileWithoutProject_ProjectNotEnsuredAndExperimentImported()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(Create(attributes: """UniqueElnId="Exp 0001" User="scientist@example.com" SchemaVersion="3.0" """)));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        await _projectProvider.DidNotReceive().EnsureProjectExists(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _client.Received(1).ImportExperiment(Arg.Any<ExperimentJson>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Import_InvalidFile_RenamedToErrorWithValidationErrorsInLog()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(StorySample));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        await _client.DidNotReceive().ImportExperiment(Arg.Any<ExperimentJson>(), Arg.Any<CancellationToken>());
        _fileSystem.File.Exists(FilePath).ShouldBeFalse();
        _fileSystem.File.ReadAllText(ErrorFilePath).ShouldBe(StorySample);
        _fileSystem.File.ReadAllLines(ErrorLogFilePath).ShouldHaveSingleItem().ShouldStartWith("Line 6, Position 10: Error: ");
    }

    [Fact]
    public async Task Import_ServerRejectsExperiment_RenamedToErrorWithServerReasonInLog()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(Create()));
        _client.ImportExperiment(Arg.Any<ExperimentJson>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidDataException("The user 'scientist@example.com' does not exist"));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        _fileSystem.File.Exists(FilePath).ShouldBeFalse();
        _fileSystem.File.Exists(ErrorFilePath).ShouldBeTrue();
        _fileSystem.File.ReadAllLines(ErrorLogFilePath).ShouldBe(["The user 'scientist@example.com' does not exist"]);
    }

    [Fact]
    public async Task Import_ErrorFileOfEarlierImport_ErrorFileAndLogReplaced()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(StorySample));
        _fileSystem.AddFile(ErrorFilePath, new MockFileData("earlier file"));
        _fileSystem.AddFile(ErrorLogFilePath, new MockFileData("earlier error"));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        _fileSystem.File.ReadAllText(ErrorFilePath).ShouldBe(StorySample);
        _fileSystem.File.ReadAllText(ErrorLogFilePath).ShouldNotContain("earlier error");
    }

    [Fact]
    public async Task Import_UnexpectedException_RenamedToErrorWithUnexpectedExceptionInLog()
    {
        _fileSystem.AddFile(FilePath, new MockFileData(Create()));
        _projectProvider.EnsureProjectExists(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Something broke"));

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        _fileSystem.File.ReadAllLines(ErrorLogFilePath)
            .ShouldBe(["Unexpected exception while processing the file: Something broke"]);
    }

    public static TheoryData<Exception> TemporaryFailures() =>
    [
        new HttpRequestException("No connection"),
        new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden),
        new HttpRequestException("Failed", null, HttpStatusCode.InternalServerError),
        new TaskCanceledException("Timed out"),
        new IOException("The file is in use"),
    ];

    [Theory]
    [MemberData(nameof(TemporaryFailures))]
    public async Task Import_ServerOrFileNotAvailable_FileLeftToImportAgain(Exception failure)
    {
        _fileSystem.AddFile(FilePath, new MockFileData(Create()));
        _client.ImportExperiment(Arg.Any<ExperimentJson>(), Arg.Any<CancellationToken>()).ThrowsAsync(failure);

        await _importer.Import(FilePath, TestContext.Current.CancellationToken);

        _fileSystem.File.Exists(FilePath).ShouldBeTrue();
        _fileSystem.File.Exists(ErrorFilePath).ShouldBeFalse();
        _fileSystem.File.Exists(ErrorLogFilePath).ShouldBeFalse();
    }
}
