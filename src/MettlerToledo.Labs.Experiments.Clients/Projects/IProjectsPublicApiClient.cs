// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MettlerToledo.Labs.Experiments.Clients.Projects;

/// <summary>
/// A client for the iC Experiment Center public projects API.
/// </summary>
public interface IProjectsPublicApiClient
{
    /// <summary>
    /// Gets all projects.
    /// </summary>
    Task<IReadOnlyList<ProjectInfoJson>> GetProjects(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a project.
    /// </summary>
    Task CreateProject(ProjectImportJson project, CancellationToken cancellationToken = default);
}
