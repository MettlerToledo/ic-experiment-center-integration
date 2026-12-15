// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using MettlerToledo.Labs.Experiments.Schemas;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.Import.PlannedExperimentXml;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml.Import;

public class PlannedExperimentJsonConverterTests
{
    private readonly PlannedExperimentJsonConverter _converter = new();

    [Fact]
    public void Convert_ExperimentAttributes_CopiedToTheExperiment()
    {
        var experiment = _converter.Convert(Parse(Create()));

        experiment.TrackingId.ShouldBe(Guid.Parse(ExperimentTrackingId));
        experiment.SchemaVersion.ShouldBe("1.0");
        experiment.UniqueElnId.ShouldBe("Exp 0001");
        experiment.Name.ShouldBe("Planned experiment");
        experiment.User.ShouldBe("scientist@example.com");
        experiment.Project.ShouldBe("PROJ2017");
    }

    [Fact]
    public void Convert_OptionalAttributesMissing_EmptyAndNewTrackingId()
    {
        var experiment = _converter.Convert(Parse(Create(attributes: """UniqueElnId="Exp 0001" User="scientist@example.com" SchemaVersion="3.0" """)));

        experiment.Name.ShouldBeEmpty();
        experiment.Project.ShouldBeEmpty();
        experiment.TrackingId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Convert_ProcessWithStage_ProcessAndStageWithTypesAndTrackingIds()
    {
        var experiment = _converter.Convert(Parse(Create()));

        experiment.Process.TrackingId.ShouldBe(Guid.Parse(ProcessTrackingId));
        experiment.Process.ProcessType.ShouldBe(ProcessTypeJson.Synthesis);
        var stage = experiment.Process.Stages.ShouldHaveSingleItem();
        stage.TrackingId.ShouldBe(Guid.Parse(StageTrackingId));
        stage.StageType.ShouldBe(StageTypeJson.ReactionStage);
    }

    [Theory]
    [MemberData(nameof(StageTypes))]
    public void Convert_StageType_StageTypeWithStageSuffix(string stageType)
    {
        var stages = $"""<Stage StageType="{stageType}"><Phases><Phase><OperationSequences /></Phase></Phases></Stage>""";

        var experiment = _converter.Convert(Parse(Create(stages: stages)));

        experiment.Process.Stages.ShouldHaveSingleItem().StageType.ToString().ShouldBe(stageType + "Stage");
    }

    [Theory]
    [MemberData(nameof(ProcessTypes))]
    public void Convert_ProcessType_ProcessTypeWithSameName(string processType)
    {
        var xml = Create().Replace("ProcessType=\"Synthesis\"", $"ProcessType=\"{processType}\"");

        var experiment = _converter.Convert(Parse(xml));

        experiment.Process.ProcessType.ToString().ShouldBe(processType);
    }

    [Fact]
    public void Convert_PhasesWithOperationSequences_OperationGroupsWithOperationSequences()
    {
        const string stages = """
            <Stage StageType="Reaction">
              <Phases>
                <Phase Name="Charge"><OperationSequences><OperationSequence /><OperationSequence /></OperationSequences></Phase>
                <Phase Name="React"><OperationSequences /></Phase>
              </Phases>
            </Stage>
            """;

        var experiment = _converter.Convert(Parse(Create(stages: stages)));

        var operationGroups = experiment.Process.Stages.ShouldHaveSingleItem().OperationGroups;
        operationGroups.Count.ShouldBe(2);
        operationGroups[0].OperationSequences.Count.ShouldBe(2);
        operationGroups[1].OperationSequences.ShouldBeEmpty();
    }

    [Fact]
    public void Convert_SeveralStages_StagesInTheOrderOfTheFile()
    {
        const string stages = """
            <Stage StageType="Reaction"><Phases><Phase><OperationSequences /></Phase></Phases></Stage>
            <Stage StageType="Filtration"><Phases><Phase><OperationSequences /></Phase></Phases></Stage>
            <Stage StageType="Drying"><Phases><Phase><OperationSequences /></Phase></Phases></Stage>
            """;

        var experiment = _converter.Convert(Parse(Create(stages: stages)));

        experiment.Process.Stages.Select(stage => stage.StageType)
            .ShouldBe([StageTypeJson.ReactionStage, StageTypeJson.FiltrationStage, StageTypeJson.DryingStage]);
    }

    [Fact]
    public void Convert_ProcessAndStageWithoutTrackingId_NewTrackingIds()
    {
        const string stages = """<Stage StageType="Reaction"><Phases><Phase><OperationSequences /></Phase></Phases></Stage>""";
        var xml = Create(stages: stages).Replace($" TrackingId=\"{ProcessTrackingId}\"", "");

        var experiment = _converter.Convert(Parse(xml));

        experiment.Process.TrackingId.ShouldNotBe(Guid.Empty);
        experiment.Process.Stages.ShouldHaveSingleItem().TrackingId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Convert_NoChemicalsAndSubstances_NoMaterials()
    {
        var experiment = _converter.Convert(Parse(Create(chemicals: "", substances: "")));

        experiment.Materials.ShouldBeEmpty();
    }

    [Fact]
    public void Convert_ChemicalWithVolumeAndDensity_MaterialWithDesignVolumeAndDensity()
    {
        var experiment = _converter.Convert(Parse(Create()));

        var material = experiment.Materials.First(material => material.TrackingId == Guid.Parse(ChemicalTrackingId));
        material.Name.ShouldBe("Chemical 1");
        material.Role.ShouldBe(MaterialPortionRoleJson.Solvent);
        material.LotNumber.ShouldBe("Lot123");
        var design = material.Quantity.Design.ShouldNotBeNull();
        design.Value.ShouldBe(2);
        design.Unit.ShouldBe("mL");
        material.Quantity.Actual.ShouldBeNull();
        var density = material.Density.ShouldNotBeNull();
        density.Value.ShouldBe(0.5);
        density.Unit.ShouldBe("g/mL");
    }

    [Theory]
    [InlineData("MassAmount", "ng", 2000, "μg", 2)]
    [InlineData("MassAmount", "ug", 2, "μg", 2)]
    [InlineData("MassAmount", "kg", 2, "kg", 2)]
    [InlineData("VolumeAmount", "nl", 2000, "μL", 2)]
    [InlineData("VolumeAmount", "ul", 2, "μL", 2)]
    [InlineData("VolumeAmount", "cm3", 2, "mL", 2)]
    [InlineData("VolumeAmount", "l", 2, "L", 2)]
    [InlineData("VolumeAmount", "kL", 2, "L", 2000)]
    [InlineData("VolumeAmount", "m3", 2, "L", 2000)]
    public void Convert_AmountUnit_EquivalentJsonUnit(string amount, string unit, double value, string expectedUnit, double expectedValue)
    {
        var chemical = $"""<Chemical Name="Water"><{amount} Value="{value}" Unit="{unit}" /></Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var design = experiment.Materials.ShouldHaveSingleItem().Quantity.Design.ShouldNotBeNull();
        design.Unit.ShouldBe(expectedUnit);
        design.Value.ShouldBe(expectedValue, 1e-9);
    }

    [Theory]
    [InlineData("ng/mL", 2e6, "mg/mL", 2)]
    [InlineData("μg/ml", 2000, "mg/mL", 2)]
    [InlineData("mg/dL", 200, "mg/mL", 2)]
    [InlineData("mg/ml", 2, "mg/mL", 2)]
    [InlineData("g/l", 2, "g/L", 2)]
    [InlineData("kg/m3", 2, "g/L", 2)]
    [InlineData("g/dl", 2, "g/L", 20)]
    [InlineData("g/cm3", 2, "g/mL", 2)]
    public void Convert_DensityUnit_EquivalentJsonUnit(string unit, double value, string expectedUnit, double expectedValue)
    {
        var chemical = $"""<Chemical Name="Water"><MassAmount Value="1" Unit="g"><Density Value="{value}" Unit="{unit}" /></MassAmount></Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var density = experiment.Materials.ShouldHaveSingleItem().Density.ShouldNotBeNull();
        density.Unit.ShouldBe(expectedUnit);
        density.Value.ShouldBe(expectedValue, 1e-9);
    }

    [Fact]
    public void Convert_MassAmountWithDensity_MaterialWithDesignMassAndDensity()
    {
        const string chemical = """
            <Chemical Name="Water">
              <MassAmount Value="3" Unit="g"><Density Value="0.5" Unit="g/ml" /></MassAmount>
            </Chemical>
            """;

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var material = experiment.Materials.ShouldHaveSingleItem();
        var design = material.Quantity.Design.ShouldNotBeNull();
        design.Value.ShouldBe(3);
        design.Unit.ShouldBe("g");
        var density = material.Density.ShouldNotBeNull();
        density.Value.ShouldBe(0.5);
        density.Unit.ShouldBe("g/mL");
    }

    [Theory]
    [InlineData("MassAmount", "g")]
    [InlineData("VolumeAmount", "ml")]
    public void Convert_AmountWithoutOtherAmountAndDensity_MaterialWithoutDensity(string amount, string unit)
    {
        var chemical = $"""<Chemical Name="Water"><{amount} Value="1" Unit="{unit}" /></Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var material = experiment.Materials.ShouldHaveSingleItem();
        material.Quantity.Design.ShouldNotBeNull();
        material.Density.ShouldBeNull();
    }

    [Fact]
    public void Convert_MassAmountWithVolumeAmount_MaterialWithDesignMassAndDensityFromMassAndVolume()
    {
        const string chemical = """
            <Chemical Name="Water">
              <MassAmount Value="1.5E3" Unit="mg"><VolumeAmount Value="1.5" Unit="ml" /></MassAmount>
            </Chemical>
            """;

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var material = experiment.Materials.ShouldHaveSingleItem();
        var design = material.Quantity.Design.ShouldNotBeNull();
        design.Value.ShouldBe(1500);
        design.Unit.ShouldBe("mg");
        var density = material.Density.ShouldNotBeNull();
        density.Value.ShouldBe(1, 1e-9);
        density.Unit.ShouldBe("g/mL");
    }

    [Fact]
    public void Convert_VolumeAmountWithMassAmount_MaterialWithDesignVolumeAndDensityFromMassAndVolume()
    {
        const string chemical = """
            <Chemical Name="Water">
              <VolumeAmount Value="1.5" Unit="ml" ><MassAmount Value="1.5E3" Unit="mg" /></VolumeAmount>
            </Chemical>
            """;

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var material = experiment.Materials.ShouldHaveSingleItem();
        var design = material.Quantity.Design.ShouldNotBeNull();
        design.Value.ShouldBe(1.5);
        design.Unit.ShouldBe("mL");
        var density = material.Density.ShouldNotBeNull();
        density.Value.ShouldBe(1, 1e-9);
        density.Unit.ShouldBe("g/mL");
    }

    [Theory]
    [InlineData("ng", 4e9, "ml", 2)]
    [InlineData("μg", 4e6, "mL", 2)]
    [InlineData("ug", 4e6, "cm3", 2)]
    [InlineData("mg", 4000, "ml", 2)]
    [InlineData("g", 4, "nL", 2e6)]
    [InlineData("g", 4, "ul", 2000)]
    [InlineData("g", 4, "μL", 2000)]
    [InlineData("kg", 4, "l", 2)]
    [InlineData("kg", 4000, "kL", 2)]
    [InlineData("kg", 4000, "m3", 2)]
    public void Convert_MassAndVolumeUnits_DensityInGramsPerMilliliter(string massUnit, double mass, string volumeUnit, double volume)
    {
        var chemical = $"""
            <Chemical Name="Water">
              <MassAmount Value="{mass}" Unit="{massUnit}"><VolumeAmount Value="{volume}" Unit="{volumeUnit}" /></MassAmount>
            </Chemical>
            """;

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var density = experiment.Materials.ShouldHaveSingleItem().Density.ShouldNotBeNull();
        density.Value.ShouldBe(2, 1e-9);
        density.Unit.ShouldBe("g/mL");
    }

    [Theory]
    [InlineData("""<MassAmount Value="0" Unit="g"><VolumeAmount Value="1.5" Unit="ml" /></MassAmount>""")]
    [InlineData("""<MassAmount Value="1.5" Unit="g"><VolumeAmount Value="0" Unit="ml" /></MassAmount>""")]
    [InlineData("""<VolumeAmount Value="0" Unit="ml"><MassAmount Value="1.5" Unit="g" /></VolumeAmount>""")]
    [InlineData("""<VolumeAmount Value="1.5" Unit="ml"><MassAmount Value="0" Unit="g" /></VolumeAmount>""")]
    [InlineData("""<MassAmount Value="1.5" Unit="g"><VolumeAmount Value="1.5" /></MassAmount>""")]
    [InlineData("""<VolumeAmount Value="1.5" Unit="ml"><MassAmount Unit="g" /></VolumeAmount>""")]
    public void Convert_MassOrVolumeZeroOrIncomplete_MaterialWithoutDensity(string amount)
    {
        var chemical = $"""<Chemical Name="Water">{amount}</Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        experiment.Materials.ShouldHaveSingleItem().Density.ShouldBeNull();
    }

    [Theory]
    [InlineData("LimitingReagent", MaterialPortionRoleJson.LimitingReactant)]
    [InlineData("Reagent", MaterialPortionRoleJson.Reactant)]
    [InlineData("Catalyst", MaterialPortionRoleJson.Catalyst)]
    [InlineData("Solvent", MaterialPortionRoleJson.Solvent)]
    [InlineData("QuenchMaterial", MaterialPortionRoleJson.QuenchMaterial)]
    [InlineData("Intermediate", MaterialPortionRoleJson.Intermediate)]
    [InlineData("ByProduct", MaterialPortionRoleJson.ByProduct)]
    [InlineData("Product", MaterialPortionRoleJson.Product)]
    [InlineData("Other", MaterialPortionRoleJson.Other)]
    public void Convert_ChemicalRole_MaterialRole(string role, MaterialPortionRoleJson expectedRole)
    {
        var chemical = $"""<Chemical Name="Water" Role="{role}"><MassAmount Value="1" Unit="g" /></Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        experiment.Materials.ShouldHaveSingleItem().Role.ShouldBe(expectedRole);
    }

    [Theory]
    [InlineData("""<MassAmount Value="1" />""")]
    [InlineData("""<MassAmount Unit="g" />""")]
    [InlineData("""<VolumeAmount Value="1" />""")]
    [InlineData("""<VolumeAmount Unit="ml" />""")]
    public void Convert_AmountWithoutValueOrUnit_MaterialWithoutQuantity(string amount)
    {
        var chemical = $"""<Chemical Name="Water">{amount}</Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        experiment.Materials.ShouldHaveSingleItem().Quantity.Design.ShouldBeNull();
    }

    [Fact]
    public void Convert_ChemicalWithoutRoleAndTrackingId_RoleOtherAndNewTrackingId()
    {
        const string chemical = """<Chemical Name="Water"><MassAmount Value="1" Unit="g" /></Chemical>""";

        var experiment = _converter.Convert(Parse(Create(chemicals: chemical, substances: "")));

        var material = experiment.Materials.ShouldHaveSingleItem();
        material.Role.ShouldBe(MaterialPortionRoleJson.Other);
        material.TrackingId.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Convert_Substance_MaterialWithRoleOtherAndNoQuantity()
    {
        var experiment = _converter.Convert(Parse(Create()));

        var material = experiment.Materials.First(material => material.TrackingId == Guid.Parse(SubstanceTrackingId));
        material.Name.ShouldBe("ID 001");
        material.Role.ShouldBe(MaterialPortionRoleJson.Other);
        material.Quantity.Design.ShouldBeNull();
        material.Density.ShouldBeNull();
    }

    [Fact]
    public async Task Convert_PlannedExperiment_ValidExperimentJson()
    {
        var experiment = _converter.Convert(Parse(Create()));

        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChemicalsWithEveryUnitOfTheXmlSchema_ValidExperimentJson()
    {
        var massChemicals = ImportSchemaEnumeration("MassUnitEnumeration").SelectMany(unit =>
            ImportSchemaEnumeration("DensityUnitEnumeration").Select(densityUnit =>
                $"""<Chemical Name="Water"><MassAmount Value="1" Unit="{unit}"><Density Value="1" Unit="{densityUnit}" /></MassAmount></Chemical>"""));
        var volumeChemicals = ImportSchemaEnumeration("VolumeUnitEnumeration").Select(unit =>
            $"""<Chemical Name="Water"><VolumeAmount Value="1" Unit="{unit}" /></Chemical>""");
        var chemicals = string.Concat(massChemicals.Concat(volumeChemicals));

        var experiment = _converter.Convert(Parse(Create(chemicals: chemicals, substances: "")));

        experiment.Materials.ShouldAllBe(material => material.Quantity.Design != null);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_MassWithVolumeOfEveryUnitOfTheXmlSchema_ValidExperimentJsonWithDensity()
    {
        var chemicals = string.Concat(ImportSchemaEnumeration("MassUnitEnumeration").SelectMany(massUnit =>
            ImportSchemaEnumeration("VolumeUnitEnumeration").SelectMany(volumeUnit => new[]
            {
                $"""<Chemical Name="Water"><MassAmount Value="1" Unit="{massUnit}"><VolumeAmount Value="1" Unit="{volumeUnit}" /></MassAmount></Chemical>""",
                $"""<Chemical Name="Water"><VolumeAmount Value="1" Unit="{volumeUnit}"><MassAmount Value="1" Unit="{massUnit}" /></VolumeAmount></Chemical>""",
            })));

        var experiment = _converter.Convert(Parse(Create(chemicals: chemicals, substances: "")));

        experiment.Materials.ShouldAllBe(material => material.Density != null);
        await ShouldBeValid(experiment);
    }

    public static TheoryData<string> StageTypes() => [.. ImportSchemaEnumeration("StageTypeEnumeration")];

    public static TheoryData<string> ProcessTypes() => [.. ImportSchemaEnumeration("ProcessTypeEnumeration")];

    private static List<string> ImportSchemaEnumeration(string name)
    {
        using var stream = typeof(PlannedExperimentJsonConverter).Assembly.GetManifestResourceStream("ExperimentImportSchema.xsd").ShouldNotBeNull();
        XNamespace xs = "http://www.w3.org/2001/XMLSchema";
        return XDocument.Load(stream)
            .Descendants(xs + "simpleType")
            .Single(simpleType => simpleType.Attribute("name")?.Value == name)
            .Descendants(xs + "enumeration")
            .Select(enumeration => enumeration.Attribute("value").ShouldNotBeNull().Value)
            .ToList();
    }

    private static async Task ShouldBeValid(ExperimentJson experiment)
    {
        await SchemaTestHelpers.RegisterSchemas(typeof(SchemaMarkerObject).Assembly);
        var schema = SchemaTestHelpers.GetSchema(new Uri("http://iC3ng.com/schemas/experiments/experiment"));
        var json = JsonNode.Parse(JsonSerializer.Serialize(experiment, ExperimentJsonSerializer.SerializerOptions));
        var results = SchemaTestHelpers.EvaluateJson(schema, json);
        results.IsValid.ShouldBeTrue(string.Join('\n', SchemaTestHelpers.GetErrorMessages(results)));
    }
}
