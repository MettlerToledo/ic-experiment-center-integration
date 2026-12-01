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
    private static readonly HashSet<string> MassUnits = new(StringComparer.Ordinal) { "μg", "mg", "g", "kg" };
    private static readonly HashSet<string> VolumeUnits = new(StringComparer.Ordinal) { "μL", "mL", "L" };
    private static readonly HashSet<string> DensityUnits = new(StringComparer.Ordinal) { "mg/mL", "g/mL", "g/L" };

    /// <summary>
    /// Formats a UTC time as xs:dateTime.
    /// </summary>
    public static string FormatDateTime(DateTime time) =>
        XmlConvert.ToString(ToUtc(time), XmlDateTimeSerializationMode.Utc);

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
    /// Converts the time to UTC.
    /// </summary>
    public static DateTime ToUtc(DateTime time) => time.Kind switch
    {
        DateTimeKind.Local => time.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(time, DateTimeKind.Utc),
        _ => time,
    };

    /// <summary>
    /// Returns true when the unit is a mass unit.
    /// </summary>
    public static bool IsMassUnit(string unit) => MassUnits.Contains(unit);

    /// <summary>
    /// Returns true when the unit is a volume unit.
    /// </summary>
    public static bool IsVolumeUnit(string unit) => VolumeUnits.Contains(unit);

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
}
