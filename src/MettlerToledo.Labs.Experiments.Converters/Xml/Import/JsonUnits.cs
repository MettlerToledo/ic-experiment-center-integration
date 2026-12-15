// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Maps the units of the XML import schema to the units the experiment JSON schema allows.
/// </summary>
internal static class JsonUnits
{
    /// <summary>
    /// The unit of a density that is calculated from a mass and a volume.
    /// </summary>
    public const string CalculatedDensityUnit = "g/mL";

    /// <summary>
    /// The mass and volume units of chemical amounts.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> ChemicalAmountUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["ng"] = new("μg", 1e-3),
        ["μg"] = new("μg", 1),
        ["ug"] = new("μg", 1),
        ["mg"] = new("mg", 1),
        ["g"] = new("g", 1),
        ["kg"] = new("kg", 1),
        ["nL"] = new("μL", 1e-3),
        ["nl"] = new("μL", 1e-3),
        ["uL"] = new("μL", 1),
        ["ul"] = new("μL", 1),
        ["μL"] = new("μL", 1),
        ["μl"] = new("μL", 1),
        ["ml"] = new("mL", 1),
        ["mL"] = new("mL", 1),
        ["cm3"] = new("mL", 1),
        ["l"] = new("L", 1),
        ["L"] = new("L", 1),
        ["kl"] = new("L", 1e3),
        ["kL"] = new("L", 1e3),
        ["m3"] = new("L", 1e3),
    };

    /// <summary>
    /// The density units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> DensityUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["ng/ml"] = new("mg/mL", 1e-6),
        ["ng/mL"] = new("mg/mL", 1e-6),
        ["ug/ml"] = new("mg/mL", 1e-3),
        ["ug/mL"] = new("mg/mL", 1e-3),
        ["μg/ml"] = new("mg/mL", 1e-3),
        ["μg/mL"] = new("mg/mL", 1e-3),
        ["mg/dl"] = new("mg/mL", 1e-2),
        ["mg/dL"] = new("mg/mL", 1e-2),
        ["mg/ml"] = new("mg/mL", 1),
        ["mg/mL"] = new("mg/mL", 1),
        ["g/l"] = new("g/L", 1),
        ["g/L"] = new("g/L", 1),
        ["kg/m3"] = new("g/L", 1),
        ["g/dl"] = new("g/L", 10),
        ["g/dL"] = new("g/L", 10),
        ["g/ml"] = new("g/mL", 1),
        ["g/mL"] = new("g/mL", 1),
        ["g/cm3"] = new("g/mL", 1),
    };

    /// <summary>
    /// The factors that convert the mass units of the experiment JSON to g.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, double> MassInGrams = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["μg"] = 1e-6,
        ["mg"] = 1e-3,
        ["g"] = 1,
        ["kg"] = 1e3,
    };

    /// <summary>
    /// The factors that convert the volume units of the experiment JSON to mL.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, double> VolumeInMilliliters = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["μL"] = 1e-3,
        ["mL"] = 1,
        ["L"] = 1e3,
    };
}
