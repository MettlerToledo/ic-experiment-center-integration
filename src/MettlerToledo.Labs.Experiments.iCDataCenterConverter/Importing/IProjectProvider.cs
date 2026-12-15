// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.iCDataCenterConverter.Importing;

/// <summary>
/// Provides the projects the planned experiments are imported into.
/// </summary>
public interface IProjectProvider
{
    /// <summary>
    /// Creates the project if it doesn't exist and the API user may create projects.
    /// </summary>
    Task EnsureProjectExists(string projectName, CancellationToken cancellationToken = default);
}
