// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Threading.Tasks;
using System.Xml;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Writes the elements and attributes of the export XML.
/// </summary>
internal static class XmlWriterExtensions
{
    public static Task WriteStartElementAsync(this XmlWriter writer, string name) =>
        writer.WriteStartElementAsync(null, name, null);

    public static Task WriteAttribute(this XmlWriter writer, string name, string value) =>
        writer.WriteAttributeStringAsync(null, name, null, value);

    public static async Task WriteOptionalAttribute(this XmlWriter writer, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            await writer.WriteAttribute(name, value);
        }
    }

    public static async Task WriteOptionalAttribute(this XmlWriter writer, string name, DateTime? value)
    {
        if (value is { } time)
        {
            await writer.WriteAttribute(name, XmlValues.FormatDateTime(time));
        }
    }

    public static async Task WriteElementStringAsync(this XmlWriter writer, string name, string value)
    {
        await writer.WriteStartElementAsync(name);
        await writer.WriteStringAsync(value);
        await writer.WriteEndElementAsync();
    }

    public static async Task WriteEmptyElement(this XmlWriter writer, string name)
    {
        await writer.WriteStartElementAsync(name);
        await writer.WriteEndElementAsync();
    }
}
