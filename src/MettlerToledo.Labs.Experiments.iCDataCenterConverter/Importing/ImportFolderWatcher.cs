// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Imports the planned experiment files that appear in the import folder and its subfolders.
/// </summary>
public sealed class ImportFolderWatcher : BackgroundService
{
    private const string FileExtension = ".xml";
    private const string FileFilter = "*" + FileExtension;

    private readonly IFileSystem _fileSystem;
    private readonly IPlannedExperimentImporter _importer;
    private readonly PlannedExperimentImportOptions _options;
    private readonly ILogger<ImportFolderWatcher> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ImportFolderWatcher"/>.
    /// </summary>
    public ImportFolderWatcher(
        IFileSystem fileSystem,
        IPlannedExperimentImporter importer,
        IOptions<PlannedExperimentImportOptions> options,
        ILogger<ImportFolderWatcher> logger)
    {
        _fileSystem = fileSystem;
        _importer = importer;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var folder = _options.ImportFolder;
        if (!_fileSystem.Directory.Exists(folder))
        {
            _logger.LogError("The import folder '{Folder}' does not exist. Planned experiments are not imported.", folder);
            return;
        }

        _logger.LogInformation("Watching '{Folder}' for planned experiments to import.", folder);

        var files = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
        using var watcher = CreateWatcher(folder, files.Writer);
        var rescan = Rescan(folder, files.Writer, stoppingToken);

        try
        {
            await foreach (var filePath in files.Reader.ReadAllAsync(stoppingToken))
            {
                await ImportIfComplete(filePath, stoppingToken);
            }
        }
        finally
        {
            await rescan;
        }
    }

    private IFileSystemWatcher CreateWatcher(string folder, ChannelWriter<string> files)
    {
        var watcher = _fileSystem.FileSystemWatcher.New(folder, FileFilter);
        watcher.IncludeSubdirectories = true;
        watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size;
        watcher.Created += (_, eventArgs) => files.TryWrite(eventArgs.FullPath);
        watcher.Changed += (_, eventArgs) => files.TryWrite(eventArgs.FullPath);
        watcher.Renamed += (_, eventArgs) => files.TryWrite(eventArgs.FullPath);
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private async Task Rescan(string folder, ChannelWriter<string> files, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.RescanInterval);
        try
        {
            do
            {
                QueueFiles(folder, files);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException)
        {
            // Stopped.
        }
    }

    private void QueueFiles(string folder, ChannelWriter<string> files)
    {
        try
        {
            foreach (var filePath in _fileSystem.Directory.EnumerateFiles(folder, FileFilter, SearchOption.AllDirectories))
            {
                files.TryWrite(filePath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "Searching the import folder '{Folder}' failed.", folder);
        }
    }

    private async Task ImportIfComplete(string filePath, CancellationToken cancellationToken)
    {
        // A file can be queued several times and is gone once it was imported or renamed to .xml.error.
        if (!string.Equals(_fileSystem.Path.GetExtension(filePath), FileExtension, StringComparison.OrdinalIgnoreCase) ||
            !_fileSystem.File.Exists(filePath) ||
            IsBeingWritten(filePath))
        {
            return;
        }

        try
        {
            await _importer.Import(filePath, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Importing '{File}' failed.", filePath);
        }
    }

    // A file that is still open is imported by a later event or the next scan of the folder.
    private bool IsBeingWritten(string filePath)
    {
        try
        {
            using var _ = _fileSystem.FileStream.New(filePath, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
