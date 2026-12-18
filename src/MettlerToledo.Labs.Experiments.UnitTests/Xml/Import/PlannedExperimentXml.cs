// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using MettlerToledo.Labs.Experiments.Schemas;
using Shouldly;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml.Import;

/// <summary>
/// Builds planned experiment files of the iC Data Center XML import format for tests.
/// </summary>
internal static class PlannedExperimentXml
{
    public const string ExperimentTrackingId = "030a27de-0000-494f-b8e6-9ab0d7ba9a75";
    public const string ProcessTrackingId = "8ce19828-e06f-48fd-986f-d12b3eb285ff";
    public const string StageTrackingId = "585474f7-fc93-430d-beb2-a028b0a260a0";
    public const string ChemicalTrackingId = "ff2c6ec4-be50-41c6-97a7-ea8cd3ee3831";
    public const string SubstanceTrackingId = "e700899a-7f3d-457e-bd93-735f0a75cdd8";

    public const string Stage = $"""
        <Stage StageType="Reaction" TrackingId="{StageTrackingId}">
          <Phases>
            <Phase Name="Charge">
              <OperationSequences>
                <OperationSequence />
              </OperationSequences>
            </Phase>
          </Phases>
        </Stage>
        """;

    public const string Chemical = $"""
        <Chemical Name="Chemical 1" Role="Solvent" LotNumber="Lot123" TrackingId="{ChemicalTrackingId}">
          <VolumeAmount Value="2" Unit="ml">
            <Density Value="0.5" Unit="g/ml" />
          </VolumeAmount>
          <MolWeight Value="1" Unit="g/mol" />
        </Chemical>
        """;

    public const string Substance = $"""<Substance Name="ID 001" TrackingId="{SubstanceTrackingId}" />""";

    /// <summary>
    /// The planned experiment attached to the user story, which iC Data Center rejects because a stage has no phase.
    /// </summary>
    public const string StorySample = $"""
        <?xml version="1.0" encoding="utf-8"?>
        <Experiment UniqueElnId="Exp 0000" User="user000" Project="PROJ2017" SchemaVersion="3.0" TrackingId="{ExperimentTrackingId}" p1:noNamespaceSchemaLocation="file:.\XML%20Import%20Schema%20-%20V3.xsd" xmlns:p1="http://www.w3.org/2001/XMLSchema-instance">
          <Process ProcessType="ParticleTuning" TrackingId="{ProcessTrackingId}">
            <Stages>
              <Stage StageType="ChromatographicSeparation" Comment="" TrackingId="{StageTrackingId}">
                <Phases />
              </Stage>
            </Stages>
          </Process>
          <Chemicals>
            <Chemical Name="Chemical 1" LotNumber="Lot123" TrackingId="{ChemicalTrackingId}">
              <VolumeAmount Value="2" Unit="ml">
                <Density Value="0.500" Unit="g/ml" />
              </VolumeAmount>
              <MolWeight Value="1.000" Unit="g/mol" />
              <Concentration Value="100" Unit="%" />
            </Chemical>
          </Chemicals>
          <Substances>
            <Substance Name="ID 001" TrackingId="{SubstanceTrackingId}" />
          </Substances>
        </Experiment>
        """;

    public static string Create(
        string stages = Stage,
        string chemicals = Chemical,
        string substances = Substance,
        string attributes = $"""UniqueElnId="Exp 0001" Name="Planned experiment" User="scientist@example.com" Project="PROJ2017" SchemaVersion="3.0" TrackingId="{ExperimentTrackingId}" """) =>
        $"""
        <?xml version="1.0" encoding="utf-8"?>
        <Experiment {attributes}>
          <Process ProcessType="Synthesis" TrackingId="{ProcessTrackingId}">
            <Stages>
              {stages}
            </Stages>
          </Process>
          <Chemicals>
            {chemicals}
          </Chemicals>
          <Substances>
            {substances}
          </Substances>
        </Experiment>
        """;

    public static XDocument Parse(string xml) => XDocument.Parse(xml, LoadOptions.SetLineInfo);

    public static MemoryStream ToStream(string xml) => new(Encoding.UTF8.GetBytes(xml));

    /// <summary>
    /// A stage with the operations in one operation sequence.
    /// </summary>
    public static string StageWithOperations(string operations) =>
        $"""
        <Stage StageType="Reaction" TrackingId="{StageTrackingId}">
          <Phases>
            <Phase>
              <OperationSequences>
                <OperationSequence>
                  {operations}
                </OperationSequence>
              </OperationSequences>
            </Phase>
          </Phases>
        </Stage>
        """;

    public static List<string> ImportSchemaEnumeration(string name) =>
        ImportSchema()
            .Descendants(Xs + "simpleType")
            .Single(simpleType => simpleType.Attribute("name")?.Value == name)
            .Descendants(Xs + "enumeration")
            .Select(enumeration => enumeration.Attribute("value").ShouldNotBeNull().Value)
            .ToList();

    public static List<string> ImportSchemaOperations() =>
        ImportSchema()
            .Descendants(Xs + "complexType")
            .Single(complexType => complexType.Attribute("name")?.Value == "OperationSequenceType")
            .Descendants(Xs + "element")
            .Select(element => element.Attribute("name").ShouldNotBeNull().Value)
            .ToList();

    public static async Task ShouldBeValid(ExperimentJson experiment)
    {
        await SchemaTestHelpers.RegisterSchemas(typeof(SchemaMarkerObject).Assembly);
        var schema = SchemaTestHelpers.GetSchema(new Uri("http://iC3ng.com/schemas/experiments/experiment"));
        var json = JsonNode.Parse(JsonSerializer.Serialize(experiment, ExperimentJsonSerializer.SerializerOptions));
        var results = SchemaTestHelpers.EvaluateJson(schema, json);
        results.IsValid.ShouldBeTrue(string.Join('\n', SchemaTestHelpers.GetErrorMessages(results)));
    }

    private static XNamespace Xs => "http://www.w3.org/2001/XMLSchema";

    private static XDocument ImportSchema()
    {
        using var stream = typeof(PlannedExperimentJsonConverter).Assembly.GetManifestResourceStream("ExperimentImportSchema.xsd").ShouldNotBeNull();
        return XDocument.Load(stream);
    }
}
