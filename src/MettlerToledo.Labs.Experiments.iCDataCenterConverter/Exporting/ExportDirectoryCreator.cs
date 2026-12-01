// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;

/// <summary>
/// Creates directories under the output directory.
/// Characters that are not valid in a directory name are replaced, and an existing directory is reused.
/// </summary>
public sealed class ExportDirectoryCreator : IExportDirectoryCreator
{
    private readonly IFileSystem _fileSystem;
    private readonly string _outputDirectory;

    /// <summary>
    /// Initializes a new instance of <see cref="ExportDirectoryCreator"/>.
    /// </summary>
    public ExportDirectoryCreator(IFileSystem fileSystem, string outputDirectory)
    {
        _fileSystem = fileSystem;
        _outputDirectory = outputDirectory;
    }

    /// <inheritdoc />
    public string CreateDirectory(string name)
    {
        var directory = _fileSystem.Path.Combine(_outputDirectory, FileNameSanitizer.Sanitize(name));
        _fileSystem.Directory.CreateDirectory(directory);
        return directory;
    }
}
