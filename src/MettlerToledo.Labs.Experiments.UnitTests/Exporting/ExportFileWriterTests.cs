// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions.TestingHelpers;
using System.Text;
using MettlerToledo.Labs.Experiments.iCDataCenterConverter.Exporting;
using Shouldly;
using Xunit;

namespace MettlerToledo.Labs.Experiments.UnitTests.Exporting;

public class ExportFileWriterTests
{
    private const string ExperimentDirectory = @"C:\exports\My Experiment";

    private readonly MockFileSystem _fileSystem = new();
    private readonly ExportFileWriter _writer;

    public ExportFileWriterTests()
    {
        _fileSystem.AddDirectory(ExperimentDirectory);
        _writer = new ExportFileWriter(_fileSystem);
    }

    [Fact]
    public async Task Write_ValidFileName_WritesContentToDirectory()
    {
        var content = Encoding.UTF8.GetBytes("report contents");

        var path = await Write("My Experiment.pdf", content);

        path.ShouldBe(Path.Combine(ExperimentDirectory, "My Experiment.pdf"));
        _fileSystem.File.ReadAllBytes(path).ShouldBe(content);
    }

    [Theory]
    [InlineData("pH 7: run 2.pdf", "pH 7_ run 2.pdf")]
    [InlineData("Batch 2026/11/25.pdf", "Batch 2026_11_25.pdf")]
    [InlineData("What? <test>|*.pdf", "What_ _test___.pdf")]
    [InlineData("Tab\there.pdf", "Tab_here.pdf")]
    [InlineData("..\\escape.pdf", ".._escape.pdf")]
    [InlineData("../escape.pdf", ".._escape.pdf")]
    [InlineData("..", "_")]
    public async Task Write_FileNameWithInvalidCharacters_WritesSanitizedFileInDirectory(
        string fileName,
        string expectedFileName)
    {
        var path = await Write(fileName, [1]);

        path.ShouldBe(Path.Combine(ExperimentDirectory, expectedFileName));
        _fileSystem.File.Exists(path).ShouldBeTrue();
    }

    [Fact]
    public async Task Write_FileNameAlreadyExists_AppendsNextFreeNumber()
    {
        await Write("My Experiment.pdf", [1]);
        await Write("My Experiment.pdf", [2]);

        var path = await Write("My Experiment.pdf", [3]);

        path.ShouldBe(Path.Combine(ExperimentDirectory, "My Experiment (2).pdf"));
        ReadFile("My Experiment.pdf").ShouldBe(new byte[] { 1 });
        ReadFile("My Experiment (1).pdf").ShouldBe(new byte[] { 2 });
        ReadFile("My Experiment (2).pdf").ShouldBe(new byte[] { 3 });
    }

    [Fact]
    public async Task Write_Cancelled_DoesNotLeavePartialFile()
    {
        using var content = new MemoryStream(new byte[] { 1 });

        await Should.ThrowAsync<OperationCanceledException>(() =>
            _writer.Write(ExperimentDirectory, "My Experiment.pdf", content, new CancellationToken(canceled: true)));

        _fileSystem.Directory.EnumerateFileSystemEntries(ExperimentDirectory).ShouldBeEmpty();
    }

    [Fact]
    public async Task Write_ContentWriter_WritesContentToDirectory()
    {
        var path = await _writer.Write(
            ExperimentDirectory,
            "My Experiment.xml",
            (file, token) => file.WriteAsync(Encoding.UTF8.GetBytes("<Experiment />"), token).AsTask(),
            TestContext.Current.CancellationToken);

        path.ShouldBe(Path.Combine(ExperimentDirectory, "My Experiment.xml"));
        _fileSystem.File.ReadAllText(path).ShouldBe("<Experiment />");
    }

    [Fact]
    public async Task Write_ContentWriterFails_DoesNotLeavePartialFile()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => _writer.Write(
            ExperimentDirectory,
            "My Experiment.xml",
            async (file, token) =>
            {
                await file.WriteAsync(new byte[] { 1 }, token);
                throw new InvalidOperationException("Conversion failed.");
            },
            TestContext.Current.CancellationToken));

        _fileSystem.Directory.EnumerateFileSystemEntries(ExperimentDirectory).ShouldBeEmpty();
    }

    private async Task<string> Write(string fileName, byte[] content)
    {
        using var stream = new MemoryStream(content);
        return await _writer.Write(ExperimentDirectory, fileName, stream, TestContext.Current.CancellationToken);
    }

    private byte[] ReadFile(string fileName) =>
        _fileSystem.File.ReadAllBytes(Path.Combine(ExperimentDirectory, fileName));
}
