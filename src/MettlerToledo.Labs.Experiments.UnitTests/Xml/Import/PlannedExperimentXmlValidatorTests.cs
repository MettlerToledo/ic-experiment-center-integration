// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.Import.PlannedExperimentXml;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml.Import;

public class PlannedExperimentXmlValidatorTests
{
    private readonly PlannedExperimentXmlValidator _validator = new();

    [Fact]
    public void Validate_ValidFile_NoErrorsAndDocument()
    {
        var errors = Validate(Create(), out var document);

        errors.ShouldBeEmpty();
        document.ShouldNotBeNull().Root.ShouldNotBeNull().Name.LocalName.ShouldBe("Experiment");
    }

    [Fact]
    public void Validate_StorySampleWithStageWithoutPhase_LineAndPositionOfThePhases()
    {
        var errors = Validate(StorySample, out var document);

        errors.ShouldHaveSingleItem().ShouldStartWith("Line 6, Position 10: Error: ");
        errors[0].ShouldContain("'Phases'");
        document.ShouldBeNull();
    }

    [Fact]
    public void Validate_NotWellFormedXml_NotWellFormedError()
    {
        var errors = Validate("<Experiment SchemaVersion=\"3.0\">", out var document);

        errors.ShouldBe(["File is not well formed XML."]);
        document.ShouldBeNull();
    }

    [Fact]
    public void Validate_NoSchemaVersion_SchemaVersionNotPresentError()
    {
        var errors = Validate(Create(attributes: """UniqueElnId="Exp 0001" User="scientist@example.com" """), out _);

        errors.ShouldBe(["The SchemaVersion attribute is not present."]);
    }

    [Theory]
    [InlineData("2.0", "2.0")]
    [InlineData("4.0", "4.0")]
    [InlineData("3.1.5", "3.1")]
    [InlineData("three", "three")]
    public void Validate_UnsupportedSchemaVersion_NotSupportedError(string schemaVersion, string reportedSchemaVersion)
    {
        var errors = Validate(Create(attributes: $"""UniqueElnId="Exp 0001" User="scientist@example.com" SchemaVersion="{schemaVersion}" """), out _);

        errors.ShouldBe([$"The Schema Version [{reportedSchemaVersion}] is not supported."]);
    }

    [Fact]
    public void Validate_SchemaVersionWithPatch_NoErrors()
    {
        var errors = Validate(Create(attributes: """UniqueElnId="Exp 0001" User="scientist@example.com" SchemaVersion="3.0.1" """), out _);

        errors.ShouldBeEmpty();
    }

    [Fact]
    public void Validate_MissingRequiredAttribute_ErrorPerSchemaViolation()
    {
        var errors = Validate(Create(attributes: """UniqueElnId="Exp 0001" SchemaVersion="3.0" """), out var document);

        errors.ShouldHaveSingleItem().ShouldStartWith("Line 2, Position 2: Error: ");
        errors[0].ShouldContain("'User'");
        document.ShouldBeNull();
    }

    [Fact]
    public void Validate_TrackingIdUsedTwice_NotUniqueError()
    {
        var substance = $"""<Substance Name="ID 001" TrackingId="{ChemicalTrackingId.ToUpperInvariant()}" />""";

        var errors = Validate(Create(substances: substance), out var document);

        errors.ShouldBe([$"A tracking ID [{ChemicalTrackingId}] within the file is not unique."]);
        document.ShouldBeNull();
    }

    [Fact]
    public void Validate_OperationWithTrackingIdOfStage_NotUniqueError()
    {
        var operation = $"""<PauseOperation TrackingId="{StageTrackingId}"><DesignValues /></PauseOperation>""";

        var errors = Validate(Create(stages: StageWithOperations(operation)), out var document);

        errors.ShouldBe([$"A tracking ID [{StageTrackingId}] within the file is not unique."]);
        document.ShouldBeNull();
    }

    [Fact]
    public void Validate_OperationsReferencingTheSameChemical_NoErrors()
    {
        var operation = $"""
            <AddAtOnceOperation>
              <DesignValues>
                <RequiresUserInteraction>true</RequiresUserInteraction>
                <Chemical TrackingId="{ChemicalTrackingId}" />
              </DesignValues>
            </AddAtOnceOperation>
            """;

        var errors = Validate(Create(stages: StageWithOperations(operation + operation)), out var document);

        errors.ShouldBeEmpty();
        document.ShouldNotBeNull();
    }

    private IReadOnlyList<string> Validate(string xml, out XDocument? document)
    {
        using var stream = ToStream(xml);
        return _validator.Validate(stream, out document);
    }
}
