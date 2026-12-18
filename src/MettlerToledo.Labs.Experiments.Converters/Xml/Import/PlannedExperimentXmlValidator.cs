// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Validates planned experiment.
/// </summary>
public sealed class PlannedExperimentXmlValidator : IPlannedExperimentXmlValidator
{
    private const string SupportedSchemaVersion = "3.0";

    private static readonly XmlSchemaSet Schema = LoadSchema();

    /// <inheritdoc />
    public IReadOnlyList<string> Validate(Stream xml, out XDocument? document)
    {
        document = null;

        XDocument experimentDocument;
        try
        {
            experimentDocument = XDocument.Load(xml, LoadOptions.SetLineInfo);
        }
        catch (XmlException)
        {
            return new[] { "File is not well formed XML." };
        }

        var schemaVersion = experimentDocument.Root?.Attribute("SchemaVersion")?.Value;
        if (schemaVersion is null)
        {
            return new[] { "The SchemaVersion attribute is not present." };
        }

        if (Version.TryParse(schemaVersion, out var version))
        {
            schemaVersion = $"{version.Major}.{version.Minor}";
        }

        if (schemaVersion != SupportedSchemaVersion)
        {
            return new[] { $"The Schema Version [{schemaVersion}] is not supported." };
        }

        var errors = new List<string>();
        experimentDocument.Validate(Schema, (_, eventArgs) => errors.Add(
            $"Line {eventArgs.Exception.LineNumber}, Position {eventArgs.Exception.LinePosition}: Error: {eventArgs.Message}"));
        if (errors.Count > 0)
        {
            return errors;
        }

        var duplicateTrackingId = FindDuplicateTrackingId(experimentDocument);
        if (duplicateTrackingId is not null)
        {
            return new[] { $"A tracking ID [{duplicateTrackingId}] within the file is not unique." };
        }

        document = experimentDocument;
        return Array.Empty<string>();
    }

    /// <summary>
    /// Finds a tracking ID that is used twice, the  values of an operation refer to chemicals by their tracking ID.
    /// </summary>
    private static string? FindDuplicateTrackingId(XDocument document) =>
        document.Descendants()
            .Where(element => !element.Ancestors("DesignValues").Any())
            .Select(element => element.Attribute("TrackingId")?.Value)
            .Where(trackingId => trackingId is not null)
            .GroupBy(trackingId => trackingId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1)?.Key;

    private static XmlSchemaSet LoadSchema()
    {
        var schemas = new XmlSchemaSet();
        using var stream = typeof(PlannedExperimentXmlValidator).Assembly.GetManifestResourceStream("ExperimentImportSchema.xsd")
            ?? throw new InvalidOperationException("The XML import schema is not embedded.");
        using var reader = XmlReader.Create(stream);
        schemas.Add(null, reader);
        schemas.Compile();
        return schemas;
    }
}
