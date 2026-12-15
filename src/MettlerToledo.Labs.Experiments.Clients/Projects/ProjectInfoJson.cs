// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;

namespace MettlerToledo.Labs.Experiments.Clients.Projects;

/// <summary>
/// A project of the iC Experiment Center as returned by the public projects API.
/// </summary>
public class ProjectInfoJson
{
    /// <summary>
    /// The id of the project.
    /// </summary>
    public Guid Id { get; set; }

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
