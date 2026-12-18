// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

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
    /// The unit of a rotation speed.
    /// </summary>
    public const string RotationSpeedUnit = "min⁻¹";

    /// <summary>
    /// The unit of a pH value.
    /// </summary>
    public const string PhUnit = "pH";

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

    /// <summary>
    /// The time units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TimeUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["ms"] = new("s", 1e-3),
        ["sec"] = new("s", 1),
        ["secs"] = new("s", 1),
        ["s"] = new("s", 1),
        ["min"] = new("min", 1),
        ["mins"] = new("min", 1),
        ["hour"] = new("h", 1),
        ["hours"] = new("h", 1),
        ["h"] = new("h", 1),
        ["day"] = new("h", 24),
        ["days"] = new("h", 24),
        ["d"] = new("h", 24),
        ["week"] = new("h", 168),
        ["weeks"] = new("h", 168),
        ["wk"] = new("h", 168),
    };

    /// <summary>
    /// The temperature units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["C"] = new("°C", 1),
        ["°C"] = new("°C", 1),
        ["F"] = new("°C", 5.0 / 9, -160.0 / 9),
        ["°F"] = new("°C", 5.0 / 9, -160.0 / 9),
        ["K"] = new("°C", 1, -273.15),
    };

    /// <summary>
    /// The temperature difference units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureDifferenceUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["°C"] = new("K", 1),
        ["°F"] = new("K", 5.0 / 9),
        ["K"] = new("K", 1),
    };

    /// <summary>
    /// The temperature rate units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureRateUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["K/s"] = new("K/s", 1),
        ["K/sec"] = new("K/s", 1),
        ["K/min"] = new("K/min", 1),
        ["K/h"] = new("K/min", 1.0 / 60),
        ["K/hour"] = new("K/min", 1.0 / 60),
    };

    /// <summary>
    /// The rotation speed units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> RotationSpeedUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["rpm"] = new(RotationSpeedUnit, 1),
        ["rad/s"] = new(RotationSpeedUnit, 30 / Math.PI),
        ["Hz"] = new(RotationSpeedUnit, 60),
        ["1/h"] = new(RotationSpeedUnit, 1.0 / 60),
    };

    /// <summary>
    /// The mass and volume rate units of chemical amounts.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> AmountRateUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["cm3/s"] = new("mL/min", 60),
        ["m3/s"] = new("L/min", 6e4),
        ["ml/s"] = new("mL/min", 60),
        ["ml/sec"] = new("mL/min", 60),
        ["ml/min"] = new("mL/min", 1),
        ["mL/min"] = new("mL/min", 1),
        ["ml/hour"] = new("mL/min", 1.0 / 60),
        ["ml/h"] = new("mL/min", 1.0 / 60),
        ["L/s"] = new("L/min", 60),
        ["l/s"] = new("L/min", 60),
        ["L/min"] = new("L/min", 1),
        ["l/min"] = new("L/min", 1),
        ["L/h"] = new("L/min", 1.0 / 60),
        ["l/h"] = new("L/min", 1.0 / 60),
        ["L/d"] = new("L/min", 1.0 / 1440),
        ["l/d"] = new("L/min", 1.0 / 1440),
        ["m3/h"] = new("L/min", 1e3 / 60),
        ["g/s"] = new("g/min", 60),
        ["g/sec"] = new("g/min", 60),
        ["g/min"] = new("g/min", 1),
        ["g/d"] = new("g/min", 1.0 / 1440),
        ["kg/s"] = new("kg/min", 60),
        ["kg/h"] = new("kg/min", 1.0 / 60),
        ["kg/d"] = new("kg/min", 1.0 / 1440),
    };

    /// <summary>
    /// The pH rate units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> PhRateUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["pH/s"] = new("pH/min", 60),
        ["pH/sec"] = new("pH/min", 60),
        ["pH/min"] = new("pH/min", 1),
        ["pH/hour"] = new("pH/min", 1.0 / 60),
        ["pH/h"] = new("pH/min", 1.0 / 60),
    };

    /// <summary>
    /// The torque units.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TorqueUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal)
    {
        ["Nm"] = new("N*m", 1),
    };

    /// <summary>
    /// Reads the value of a parameter in the unit of the experiment JSON, without units the unit of the file is kept.
    /// </summary>
    public static UnitValueJson? ToUnitValue(XElement? parameter, IReadOnlyDictionary<string, SchemaUnit>? units = null)
    {
        var value = parameter?.Attribute("Value")?.Value;
        var unit = parameter?.Attribute("Unit")?.Value;
        if (value is null || unit is null)
        {
            return null;
        }

        var jsonUnit = units is null ? new SchemaUnit(unit, 1) : units[unit];
        return new UnitValueJson
        {
            Value = XmlConvert.ToDouble(value) * jsonUnit.Factor + jsonUnit.Offset,
            Unit = jsonUnit.Unit,
        };
    }
}
