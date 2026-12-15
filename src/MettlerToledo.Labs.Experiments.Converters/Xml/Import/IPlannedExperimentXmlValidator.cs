// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Validates planned experiment files of the XML import format.
/// </summary>
public interface IPlannedExperimentXmlValidator
{
    /// <summary>
    /// Loads and validates a planned experiment file.
    /// </summary>
    IReadOnlyList<string> Validate(Stream xml, out XDocument? document);
}
