// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Net;
using MettlerToledo.Labs.Experiments.Clients.Projects;
using Microsoft.Extensions.Logging;

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Creates missing projects through the public projects API.
/// </summary>
public sealed class ProjectProvider : IProjectProvider
{
    private readonly IProjectsPublicApiClient _client;
    private readonly ILogger<ProjectProvider> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ProjectProvider"/>.
    /// </summary>
    public ProjectProvider(IProjectsPublicApiClient client, ILogger<ProjectProvider> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task EnsureProjectExists(string projectName, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ProjectInfoJson> projects;
        try
        {
            projects = await _client.GetProjects(cancellationToken);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Forbidden)
        {
            _logger.LogInformation("The API user may not create projects, project '{Project}' is used as is.", projectName);
            return;
        }

        if (projects.Any(project => string.Equals(project.Name, projectName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        await _client.CreateProject(new ProjectImportJson { Name = projectName, IsActive = true, IsPublic = true }, cancellationToken);
        _logger.LogInformation("Created project '{Project}'.", projectName);
    }
}
