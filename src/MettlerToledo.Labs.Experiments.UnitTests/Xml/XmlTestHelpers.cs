// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using MettlerToledo.Labs.Experiments.Converters.Xml;
using Shouldly;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml;

internal static class XmlTestHelpers
{
    private static readonly XmlSchemaSet Schema = LoadSchema();

    public static string Attribute(XElement element, string name) =>
        element.Attribute(name).ShouldNotBeNull().Value;

    public static void ShouldBeValid(string xml)
    {
        var errors = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = Schema };
        settings.ValidationEventHandler += (_, args) => errors.Add($"{args.Severity}: {args.Message}");

        using var reader = XmlReader.Create(new StringReader(xml), settings);
        while (reader.Read())
        {
        }

        errors.ShouldBeEmpty(xml);
    }

    private static XmlSchemaSet LoadSchema()
    {
        var schemas = new XmlSchemaSet();
        using var stream = typeof(ExperimentXmlConverter).Assembly.GetManifestResourceStream("ExperimentExportSchema.xsd")
            .ShouldNotBeNull();
        using var reader = XmlReader.Create(stream);
        schemas.Add(null, reader);
        schemas.Compile();
        return schemas;
    }
}
