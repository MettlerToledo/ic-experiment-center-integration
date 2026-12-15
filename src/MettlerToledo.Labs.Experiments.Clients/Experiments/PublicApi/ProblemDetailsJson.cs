// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

namespace MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

/// <summary>
/// The problem details the public API returns for a bad request.
/// </summary>
internal sealed class ProblemDetailsJson
{
    /// <summary>
    /// The short description of the problem.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// The explanation of the problem.
    /// </summary>
    public string? Detail { get; set; }
}
