// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO.Abstractions;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Imports planned experiment files through the public API.
/// </summary>
public sealed class PlannedExperimentImporter : IPlannedExperimentImporter
{
    private const string ErrorFileExtension = ".error";
    private const string ErrorLogFileExtension = ".error.log";

    private readonly IFileSystem _fileSystem;
    private readonly IPlannedExperimentXmlValidator _validator;
    private readonly IPlannedExperimentJsonConverter _converter;
    private readonly IProjectProvider _projectProvider;
    private readonly IExperimentsPublicApiClient _client;
    private readonly PlannedExperimentImportOptions _options;
    private readonly ILogger<PlannedExperimentImporter> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="PlannedExperimentImporter"/>.
    /// </summary>
    public PlannedExperimentImporter(
        IFileSystem fileSystem,
        IPlannedExperimentXmlValidator validator,
        IPlannedExperimentJsonConverter converter,
        IProjectProvider projectProvider,
        IExperimentsPublicApiClient client,
        IOptions<PlannedExperimentImportOptions> options,
        ILogger<PlannedExperimentImporter> logger)
    {
        _fileSystem = fileSystem;
        _validator = validator;
        _converter = converter;
        _projectProvider = projectProvider;
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Import(string filePath, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> errors;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.ExperimentImportTimeout);
            errors = await TryImport(filePath, timeout.Token);
        }
        catch (InvalidDataException exception)
        {
            errors = [exception.Message];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            _logger.LogWarning("Could not import '{File}', it is imported again later: {Error}", filePath, exception.Message);
            return;
        }
        catch (Exception exception)
        {
            errors = [$"Unexpected exception while processing the file: {exception.Message}"];
        }

        if (errors.Count == 0)
        {
            _fileSystem.File.Delete(filePath);
            _logger.LogInformation("Imported '{File}'.", filePath);
            return;
        }

        WriteErrors(filePath, errors);
        _logger.LogWarning("Could not import '{File}': {Errors}", filePath, string.Join(" ", errors));
    }

    private async Task<IReadOnlyList<string>> TryImport(string filePath, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> errors;
        XDocument? document;
        using (var stream = _fileSystem.File.OpenRead(filePath))
        {
            errors = _validator.Validate(stream, out document);
        }

        if (document is null)
        {
            return errors;
        }

        var experiment = _converter.Convert(document);

        if (!string.IsNullOrEmpty(experiment.Project))
        {
            await _projectProvider.EnsureProjectExists(experiment.Project, cancellationToken);
        }

        await _client.ImportExperiment(experiment, cancellationToken);
        return [];
    }

    private void WriteErrors(string filePath, IReadOnlyList<string> errors)
    {
        _fileSystem.File.WriteAllLines(filePath + ErrorLogFileExtension, errors);
        _fileSystem.File.Move(filePath, filePath + ErrorFileExtension, overwrite: true);
    }
}
