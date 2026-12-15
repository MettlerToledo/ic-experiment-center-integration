// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Converts planned experiment files of the XML import format to the experiment JSON.
/// </summary>
public interface IPlannedExperimentJsonConverter
{
    /// <summary>
    /// Converts a planned experiment that was validated.
    /// </summary>
    ExperimentJson Convert(XDocument document);
}
