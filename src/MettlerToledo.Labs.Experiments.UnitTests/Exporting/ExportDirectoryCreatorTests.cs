// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions.TestingHelpers;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Exporting;

public class ExportDirectoryCreatorTests
{
    private const string OutputDirectory = @"C:\exports";

    private readonly MockFileSystem _fileSystem = new();
    private readonly ExportDirectoryCreator _directoryCreator;

    public ExportDirectoryCreatorTests()
    {
        _fileSystem.AddDirectory(OutputDirectory);
        _directoryCreator = new ExportDirectoryCreator(_fileSystem, OutputDirectory);
    }

    [Fact]
    public void CreateDirectory_NewName_CreatesDirectoryInOutputDirectory()
    {
        var directory = _directoryCreator.CreateDirectory("My Experiment");

        directory.ShouldBe(Path.Combine(OutputDirectory, "My Experiment"));
        _fileSystem.Directory.Exists(directory).ShouldBeTrue();
    }

    [Fact]
    public void CreateDirectory_NameWithInvalidCharacters_CreatesSanitizedDirectory()
    {
        var directory = _directoryCreator.CreateDirectory("pH 7: run 2/3");

        directory.ShouldBe(Path.Combine(OutputDirectory, "pH 7_ run 2_3"));
        _fileSystem.Directory.Exists(directory).ShouldBeTrue();
    }

    [Fact]
    public void CreateDirectory_DirectoryAlreadyExists_ReturnsExistingDirectoryWithItsFiles()
    {
        var existingFile = Path.Combine(OutputDirectory, "My Experiment", "My Experiment.pdf");
        _fileSystem.AddFile(existingFile, new MockFileData([1]));

        var directory = _directoryCreator.CreateDirectory("My Experiment");

        directory.ShouldBe(Path.Combine(OutputDirectory, "My Experiment"));
        _fileSystem.File.Exists(existingFile).ShouldBeTrue();
        _fileSystem.Directory.GetDirectories(OutputDirectory).ShouldHaveSingleItem();
    }
}
