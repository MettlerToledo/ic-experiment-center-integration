// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Writes exported files into a directory.
/// </summary>
public sealed class ExportFileWriter : IExportFileWriter
{
    private readonly IFileSystem _fileSystem;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportFileWriter"/>.
    /// </summary>
    public ExportFileWriter(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    /// <inheritdoc />
    public Task<string> Write(string directory, string fileName, Stream content, CancellationToken cancellationToken = default) =>
        Write(directory, fileName, (file, token) => content.CopyToAsync(file, token), cancellationToken);

    /// <inheritdoc />
    public async Task<string> Write(
        string directory,
        string fileName,
        Func<Stream, CancellationToken, Task> writeContent,
        CancellationToken cancellationToken = default)
    {
        var (fileStream, filePath) = CreateNewFile(directory, FileNameSanitizer.Sanitize(fileName));

        try
        {
            using (fileStream)
            {
                await writeContent(fileStream, cancellationToken);
            }
        }
        catch
        {
            _fileSystem.File.Delete(filePath);
            throw;
        }

        return filePath;
    }

    private (FileSystemStream Stream, string Path) CreateNewFile(string directory, string fileName)
    {
        var name = _fileSystem.Path.GetFileNameWithoutExtension(fileName);
        var extension = _fileSystem.Path.GetExtension(fileName);

        for (var copy = 0; ; copy++)
        {
            var filePath = _fileSystem.Path.Combine(directory, copy == 0 ? fileName : $"{name} ({copy}){extension}");
            try
            {
                return (_fileSystem.FileStream.New(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None), filePath);
            }
            catch (IOException) when (_fileSystem.File.Exists(filePath))
            {
                // Name already taken, try the next suffix.
            }
        }
    }
}
