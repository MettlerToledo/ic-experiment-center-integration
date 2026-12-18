// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Formats values the way the export XML schema requires them.
/// </summary>
internal static class XmlValues
{
    private const string KilogramsPerLiter = "kg/L";
    private const string GramsPerMilliliter = "g/mL";
    private const int EndConditionDescriptionMaxLength = 150;

    private static readonly HashSet<string> MassUnits = new(StringComparer.Ordinal)
    {
        "ng", "μg", "ug", "mg", "g", "kg",
    };

    private static readonly HashSet<string> DensityUnits = new(StringComparer.Ordinal)
    {
        "mg/mL", "mg/ml", "g/cm3", "kg/m3", "g/ml", "g/mL", "ug/ml", "ug/mL", "μg/ml", "μg/mL",
        "ng/ml", "ng/mL", "mg/dl", "mg/dL", "g/dl", "g/dL", "g/l", "g/L",
    };

    /// <summary>
    /// The volume units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> VolumeUnits = Units(
        "nL", "nl", "uL", "ul", "μL", "μl", "ml", "mL", "l", "L", "kl", "kL", "cm3", "m3");

    /// <summary>
    /// The time units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TimeUnits = Units(
        "ms", "sec", "secs", "s", "min", "mins", "hour", "hours", "h", "day", "days", "d", "week", "weeks", "wk");

    /// <summary>
    /// The temperature units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureUnits = Units("C", "°C", "F", "°F", "K");

    /// <summary>
    /// The temperature difference units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureDifferenceUnits = Units("°C", "°F", "K");

    /// <summary>
    /// The temperature rate units of the schema, and the °C/min of iC EC which is the same rate as K/min.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TemperatureRateUnits = Units("K/s", "K/sec", "K/min", "K/h", "K/hour")
        .With("°C/min", "K/min");

    /// <summary>
    /// The amount units of the schema, and the cubic volume units of iC EC converted to mL.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> AmountUnits = Units(
            "ul", "μl", "ml", "l", "uL", "μL", "mL", "L", "mg", "μg", "ug", "g", "kg")
        .With("cm^3", "mL")
        .With("m^3", "mL", 1e6);

    /// <summary>
    /// The amount rate units of the schema, and the charge rate units of iC EC converted to g/min, mL/min or ml/s.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> AmountRateUnits = Units(
            "cm3/s", "m3/s", "ml/s", "ml/sec", "ml/min", "mL/min", "ml/hour", "ml/h", "L/s", "l/s", "L/min", "l/min",
            "L/h", "l/h", "L/d", "l/d", "m3/h", "g/s", "g/sec", "g/min", "g/d", "kg/s", "kg/h", "kg/d")
        .With("μg/min", "g/min", 1e-6)
        .With("mg/min", "g/min", 1e-3)
        .With("kg/min", "g/min", 1e3)
        .With("g/h", "g/min", 1.0 / 60)
        .With("μL/min", "mL/min", 1e-3)
        .With("mL/s", "ml/s");

    /// <summary>
    /// The pH rate units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> PhRateUnits = Units("pH/s", "pH/sec", "pH/min", "pH/hour", "pH/h");

    /// <summary>
    /// The rotation speed units of the schema, and the min⁻¹ of iC EC which is the same speed as rpm, s⁻¹ and rps as Hz.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> RotationSpeedUnits = Units("rpm", "rad/s", "Hz", "1/h")
        .With("min⁻¹", "rpm")
        .With("s⁻¹", "Hz")
        .With("rps", "Hz");

    /// <summary>
    /// The pressure units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> PressureUnits = Units(
        "bar", "mbar", "Pa", "kPa", "MPa", "mmHg", "torr", "atm", "psig", "psi");

    /// <summary>
    /// The flow rate units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> FlowRateUnits = Units(
        "l/s", "L/s", "l/h", "L/h", "l/min", "L/min", "mL/min", "ml/min", "m^3/h", "cm3/s", "m3/s", "m3/h", "l/d", "L/d");

    /// <summary>
    /// The length units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> LengthUnits = Units("nm", "um", "μm", "mm", "cm", "m");

    /// <summary>
    /// The mass rate units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> MassRateUnits = Units(
        "g/s", "g/sec", "g/min", "g/d", "kg/s", "kg/h", "kg/d");

    /// <summary>
    /// The frequency units of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> FrequencyUnits = Units("Hz", "kHz", "MHz", "GHz");

    /// <summary>
    /// The torque unit of the schema.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SchemaUnit> TorqueUnits = Units("Nm")
        .With("N*m", "Nm");

    /// <summary>
    /// Formats a UTC time as xs:dateTime.
    /// </summary>
    public static string FormatDateTime(DateTime time) =>
        XmlConvert.ToString(time, XmlDateTimeSerializationMode.Utc);

    /// <summary>
    /// Formats a duration as xs:duration.
    /// </summary>
    public static string FormatDuration(TimeSpan duration) => XmlConvert.ToString(duration);

    /// <summary>
    /// Formats a number as xs:double, including NaN and infinity.
    /// </summary>
    public static string FormatDouble(double value) => XmlConvert.ToString(value);

    /// <summary>
    /// Formats a time relative to the trend start as the "hh:mm:ss" trend time.
    /// </summary>
    public static string FormatTrendTime(TimeSpan time)
    {
        var totalSeconds = (long)Math.Round(time.TotalSeconds, MidpointRounding.AwayFromZero);
        var sign = totalSeconds < 0 ? "-" : string.Empty;
        totalSeconds = Math.Abs(totalSeconds);

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}{1:00}:{2:00}:{3:00}",
            sign,
            totalSeconds / 3600,
            totalSeconds / 60 % 60,
            totalSeconds % 60);
    }

    /// <summary>
    /// Returns true when the unit is a mass unit.
    /// </summary>
    public static bool IsMassUnit(string unit) => MassUnits.Contains(unit);

    /// <summary>
    /// Returns true when the unit is a volume unit.
    /// </summary>
    public static bool IsVolumeUnit(string unit) => VolumeUnits.ContainsKey(unit);

    /// <summary>
    /// Gets the density unit of the schema, or null when the schema has no such unit.
    /// </summary>
    public static string? DensityUnit(string unit)
    {
        var schemaUnit = unit == KilogramsPerLiter ? GramsPerMilliliter : unit;
        return DensityUnits.Contains(schemaUnit) ? schemaUnit : null;
    }

    /// <summary>
    /// Formats the tracking id.
    /// </summary>
    public static string TrackingId(Guid trackingId) =>
        (trackingId == Guid.Empty ? Guid.NewGuid() : trackingId).ToString();

    /// <summary>
    /// Gets the duration of an operation.
    /// </summary>
    public static (double Value, string Unit) MeasuredDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.FromMinutes(1))
        {
            return (Math.Round(duration.TotalSeconds, 1), "s");
        }

        return duration < TimeSpan.FromHours(1)
            ? (Math.Round(duration.TotalMinutes, 2), "min")
            : (Math.Round(duration.TotalHours, 2), "h");
    }

    /// <summary>
    /// Shortens the text to the maximum length of an end condition description.
    /// </summary>
    public static string EndConditionDescription(string text) =>
        text.Length <= EndConditionDescriptionMaxLength ? text : text.Substring(0, EndConditionDescriptionMaxLength);

    private static Dictionary<string, SchemaUnit> Units(params string[] units)
    {
        var schemaUnits = new Dictionary<string, SchemaUnit>(StringComparer.Ordinal);
        foreach (var unit in units)
        {
            schemaUnits[unit] = new SchemaUnit(unit, 1);
        }

        return schemaUnits;
    }

    private static Dictionary<string, SchemaUnit> With(this Dictionary<string, SchemaUnit> units, string unit, string schemaUnit, double factor = 1)
    {
        units[unit] = new SchemaUnit(schemaUnit, factor);
        return units;
    }
}

/// <summary>
/// The unit of the schema a value is written in, and the factor and offset to convert the value to it.
/// </summary>
internal record struct SchemaUnit(string Unit, double Factor, double Offset = 0);
