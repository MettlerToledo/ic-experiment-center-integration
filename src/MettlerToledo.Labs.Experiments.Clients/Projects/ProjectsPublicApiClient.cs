// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

namespace MettlerToledo.Labs.Experiments.Clients.Projects;

/// <summary>
/// A client for the iC Experiment Center public projects API.
/// </summary>
public sealed class ProjectsPublicApiClient : IProjectsPublicApiClient
{
    private static readonly JsonSerializerOptions WebSerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance of <see cref="ProjectsPublicApiClient"/>.
    /// </summary>
    public ProjectsPublicApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProjectInfoJson>> GetProjects(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(PublicApiUrlConstants.PublicProjectsPath, cancellationToken);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();
        var projects = await JsonSerializer.DeserializeAsync<List<ProjectInfoJson>>(stream, WebSerializerOptions, cancellationToken);
        return projects ?? new List<ProjectInfoJson>();
    }

    /// <inheritdoc />
    public async Task CreateProject(ProjectImportJson project, CancellationToken cancellationToken = default)
    {
        var projectJson = JsonSerializer.Serialize(project, WebSerializerOptions);
        using var content = new StringContent(projectJson, Encoding.UTF8, PublicApiUrlConstants.JsonMediaType);
        using var response = await _httpClient.PostAsync(PublicApiUrlConstants.PublicProjectsPath, content, cancellationToken);
        await response.EnsureSuccessfulResult();
    }
}
