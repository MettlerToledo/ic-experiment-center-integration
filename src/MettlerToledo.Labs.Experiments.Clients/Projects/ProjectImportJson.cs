// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.Clients.Projects;

/// <summary>
/// A project to create through the public projects API.
/// </summary>
public class ProjectImportJson
{
    /// <summary>
    /// The name of the project.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// True when the project status is Active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// True when the project access is Public, false when Private.
    /// </summary>
    public bool IsPublic { get; set; }
}
