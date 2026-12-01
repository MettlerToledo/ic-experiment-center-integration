// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MettlerToledo.Labs.Experiments.Clients.Experiments;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Converts experiments to export XML format.
/// </summary>
public interface IExperimentXmlConverter
{
    /// <summary>
    /// Writes the experiment to the output XML.
    /// </summary>
    Task Convert(
        ExperimentJson experiment,
        Stream? experimentJsonWithTrends,
        Stream output,
        CancellationToken cancellationToken = default);
}
