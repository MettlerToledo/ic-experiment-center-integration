// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Collections.Concurrent;
using System.IO.Abstractions;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Importing;

public sealed class ImportFolderWatcherTests : IDisposable
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"import-{Guid.NewGuid():N}");
    private readonly IPlannedExperimentImporter _importer = Substitute.For<IPlannedExperimentImporter>();
    private readonly ConcurrentQueue<string> _importedFiles = new();
    private readonly SemaphoreSlim _imported = new(0);

    public ImportFolderWatcherTests()
    {
        Directory.CreateDirectory(_folder);
        _importer.Import(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(callInfo =>
        {
            _importedFiles.Enqueue(callInfo.Arg<string>());
            _imported.Release();
            return Task.CompletedTask;
        });
    }

    public void Dispose()
    {
        _imported.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task StartAsync_FilesInFolderAndSubfolder_FilesImported()
    {
        var filePath = WriteFile("Exp 0001.xml");
        var subfolderFilePath = WriteFile(Path.Combine("Project A", "Exp 0002.xml"));
        using var watcher = CreateWatcher();

        await watcher.StartAsync(TestContext.Current.CancellationToken);
        await WaitForImports(2);
        await watcher.StopAsync(TestContext.Current.CancellationToken);

        _importedFiles.ShouldBe([filePath, subfolderFilePath], ignoreOrder: true);
    }

    [Fact]
    public async Task StartAsync_FileAddedLater_FileImported()
    {
        using var watcher = CreateWatcher();
        await watcher.StartAsync(TestContext.Current.CancellationToken);

        var filePath = WriteFile("Exp 0001.xml");
        await WaitForImports(1);
        await watcher.StopAsync(TestContext.Current.CancellationToken);

        _importedFiles.ShouldContain(filePath);
    }

    [Fact]
    public async Task StartAsync_ErrorFilesAndFileBeingWritten_OnlyCompleteXmlFileImported()
    {
        WriteFile("Exp 0000.xml.error");
        WriteFile("Exp 0000.xml.error.log");
        var lockedFilePath = WriteFile("Exp 0002.xml");
        var filePath = WriteFile("Exp 0001.xml");
        using var watcher = CreateWatcher();

        using (File.Open(lockedFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await watcher.StartAsync(TestContext.Current.CancellationToken);
            await WaitForImports(1);
            await watcher.StopAsync(TestContext.Current.CancellationToken);
        }

        _importedFiles.ShouldBe([filePath]);
    }

    [Fact]
    public async Task StartAsync_FolderDoesNotExist_NothingImported()
    {
        using var watcher = CreateWatcher(Path.Combine(_folder, "missing"));

        await watcher.StartAsync(TestContext.Current.CancellationToken);
        await watcher.ExecuteTask.ShouldNotBeNull();

        await _importer.DidNotReceive().Import(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private ImportFolderWatcher CreateWatcher(string? folder = null) =>
        new(
            new FileSystem(),
            _importer,
            Options.Create(new PlannedExperimentImportOptions { ImportFolder = folder ?? _folder }),
            NullLogger<ImportFolderWatcher>.Instance);

    private string WriteFile(string relativePath)
    {
        var filePath = Path.Combine(_folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath).ShouldNotBeNull());
        File.WriteAllText(filePath, "<Experiment />");
        return filePath;
    }

    private async Task WaitForImports(int count)
    {
        for (var import = 0; import < count; import++)
        {
            (await _imported.WaitAsync(WaitTimeout, TestContext.Current.CancellationToken)).ShouldBeTrue("The file was not imported in time.");
        }
    }
}
