// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Equipments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Trends;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;
using MettlerToledo.Labs.Experiments.Converters.Xml;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.XmlTestHelpers;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml;

public class ExperimentXmlConverterTests
{
    private static readonly Guid ExperimentTrackingId = Guid.Parse("69c92382-5ef9-4c1e-95c8-f588a77dce4f");
    private static readonly Guid StageTrackingId = Guid.Parse("eb93776f-edb5-404a-8343-abed47705391");
    private static readonly Guid EquipmentTrackingId = Guid.Parse("814655c5-ace5-4555-8c33-03d82fd0eaaa");
    private static readonly DateTime ExperimentStart = new(2026, 11, 24, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StageStart = new(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StageCompletion = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExperimentCompletion = new(2026, 11, 24, 13, 0, 0, DateTimeKind.Utc);

    private readonly ExperimentXmlConverter _converter = new();

    [Fact]
    public async Task Convert_ExperimentWithStagesMaterialsEquipmentAndTrends_IsValidAgainstSchema()
    {
        var experiment = FullExperiment();

        var xml = await Convert(experiment, withTrends: true);

        ShouldBeValid(xml);
    }

    [Fact]
    public async Task Convert_ExperimentWithoutOperationsAndEmptyProcessTrackingId_IsValidAgainstSchema()
    {
        var experiment = MinimalExperiment();

        var xml = await Convert(experiment, withTrends: false);

        ShouldBeValid(xml);
    }

    [Fact]
    public async Task Convert_Experiment_WritesExperimentAttributes()
    {
        var experiment = FullExperiment();

        var root = (await ConvertToDocument(experiment)).Root.ShouldNotBeNull();

        root.Name.LocalName.ShouldBe("Experiment");
        Attribute(root, "SchemaVersion").ShouldBe("3.0");
        Attribute(root, "UniqueElnId").ShouldBe("ELN-42");
        Attribute(root, "Name").ShouldBe("My Experiment");
        Attribute(root, "Project").ShouldBe("Default Project");
        Attribute(root, "TrackingId").ShouldBe(ExperimentTrackingId.ToString());
        Attribute(root, "StartTimeUTC").ShouldBe("2026-11-24T09:00:00Z");
        Attribute(root, "CompletionTimeUTC").ShouldBe("2026-11-24T13:00:00Z");
        Attribute(root, "Application").ShouldBe("iControl");
        Attribute(root, "ExperimentStatus").ShouldBe("Analyze");
        root.Attribute("User").ShouldBeNull();
        root.Attribute("Suffix").ShouldBeNull();
    }

    [Theory]
    [InlineData(StageTypeJson.DistillationOfProductStage, "DistillationOfProduct")]
    [InlineData(StageTypeJson.CrystallizationStage, "Crystallization")]
    [InlineData(StageTypeJson.Unknown, "None")]
    public async Task Convert_StageType_WritesSchemaStageTypeName(StageTypeJson stageType, string expected)
    {
        var experiment = MinimalExperiment();
        experiment.Process.Stages[0].StageType = stageType;

        var stage = (await ConvertToDocument(experiment)).Descendants("Stage").ShouldHaveSingleItem();

        Attribute(stage, "StageType").ShouldBe(expected);
        Attribute(stage, "TrackingId").ShouldBe(StageTrackingId.ToString());
    }

    [Fact]
    public async Task Convert_StageWithOperationGroups_WritesPhasePerGroupWithOperationTimes()
    {
        var experiment = FullExperiment();

        var reactionStage = (await ConvertToDocument(experiment)).Descendants("Stage").First();

        var phases = reactionStage.Descendants("Phase").ToList();

        phases.Count.ShouldBe(2);
        Attribute(phases[0], "Name").ShouldBe("Phase 1");
        Attribute(phases[0], "StartTimeUTC").ShouldBe("2026-11-24T10:10:00Z");
        Attribute(phases[0], "StartTimeRelative").ShouldBe("PT1H10M");
        Attribute(phases[0], "CompletionTimeUTC").ShouldBe("2026-11-24T10:40:00Z");
        Attribute(phases[0], "CompletionTimeRelative").ShouldBe("PT1H40M");
        Attribute(phases[0], "CompletionStatus").ShouldBe("Succeeded");
        phases[0].Descendants("OperationSequence").Count().ShouldBe(2);
        Attribute(phases[1], "StartTimeUTC").ShouldBe("2026-11-24T10:00:00Z");
        Attribute(phases[1], "CompletionTimeUTC").ShouldBe("2026-11-24T12:00:00Z");
    }

    [Fact]
    public async Task Convert_StageWithoutOperationGroups_WritesOnePhaseWithStageTimes()
    {
        var experiment = MinimalExperiment();

        var phase = (await ConvertToDocument(experiment)).Descendants("Phase").ShouldHaveSingleItem();

        Attribute(phase, "StartTimeUTC").ShouldBe("2026-11-24T10:00:00Z");
        Attribute(phase, "StartTimeRelative").ShouldBe("PT1H");
        Attribute(phase, "CompletionTimeUTC").ShouldBe("2026-11-24T12:00:00Z");
        Attribute(phase, "CompletionTimeRelative").ShouldBe("PT3H");
    }

    [Fact]
    public async Task Convert_StageNeverStarted_WritesNoStage()
    {
        var experiment = FullExperiment();
        var crystallization = experiment.Process.Stages[1];
        crystallization.StartTimeUtc = null;
        crystallization.CompletionTimeUtc = null;

        var stages = (await ConvertToDocument(experiment)).Descendants("Stage").ToList();

        stages.ShouldHaveSingleItem();
        Attribute(stages[0], "StageType").ShouldBe("Reaction");
    }

    [Fact]
    public async Task Convert_StageNeverStarted_WritesNoEquipmentOfStage()
    {
        var experiment = FullExperiment();
        var crystallization = experiment.Process.Stages[1];
        crystallization.StartTimeUtc = null;
        crystallization.CompletionTimeUtc = null;
        crystallization.EquipmentCollection.Clear();
        crystallization.EquipmentCollection.Add(new InstrumentJson { TrackingId = Guid.NewGuid(), Model = "OptiMax" });

        var equipment = (await ConvertToDocument(experiment)).Descendants("Equipment").ShouldHaveSingleItem();

        Attribute(equipment, "Name").ShouldBe("EasyMax 102");
    }

    [Fact]
    public async Task Convert_FirstPhaseNeverStarted_NumbersWrittenPhasesFromOne()
    {
        var experiment = MinimalExperiment();
        var stage = experiment.Process.Stages[0];
        stage.StartTimeUtc = null;
        stage.CompletionTimeUtc = null;
        stage.OperationGroups.Add(new OperationGroupJson());
        stage.OperationGroups.Add(OperationGroup(Operation(StageStart, StageCompletion)));

        var phase = (await ConvertToDocument(experiment)).Descendants("Phase").ShouldHaveSingleItem();

        Attribute(phase, "Name").ShouldBe("Phase 1");
        Attribute(phase, "StartTimeUTC").ShouldBe("2026-11-24T10:00:00Z");
    }

    [Fact]
    public async Task Convert_PhaseStartedButNotCompleted_Throws()
    {
        var experiment = MinimalExperiment();
        experiment.Process.Stages[0].CompletionTimeUtc = null;
        using var output = new MemoryStream();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            _converter.Convert(experiment, experimentJsonWithTrends: null, output, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Convert_ExperimentWithoutTimes_WritesEarliestAndLatestRecordedTimes()
    {
        var experiment = FullExperiment();
        experiment.InProgressTime = null;
        experiment.ConcludedTime = null;

        var root = (await ConvertToDocument(experiment)).Root.ShouldNotBeNull();

        Attribute(root, "StartTimeUTC").ShouldBe("2026-11-24T10:00:00Z");
        Attribute(root, "CompletionTimeUTC").ShouldBe("2026-11-24T12:00:00Z");
    }

    [Fact]
    public async Task Convert_EmptyProcessTrackingId_WritesNewTrackingId()
    {
        var process = (await ConvertToDocument(MinimalExperiment())).Descendants("Process").ShouldHaveSingleItem();

        Guid.Parse(Attribute(process, "TrackingId")).ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task Convert_Materials_WritesChemicalsWithRoleAndAmount()
    {
        var experiment = FullExperiment();

        var chemicals = (await ConvertToDocument(experiment)).Descendants("Chemical").ToList();

        chemicals.Count.ShouldBe(3);
        Attribute(chemicals[0], "Name").ShouldBe("Toluene");
        Attribute(chemicals[0], "Role").ShouldBe("Solvent");
        Attribute(chemicals[0], "LotNumber").ShouldBe("Lot123");
        var volume = chemicals[0].Element("VolumeAmount").ShouldNotBeNull();
        Attribute(volume, "Value").ShouldBe("50");
        Attribute(volume, "Unit").ShouldBe("mL");
        var density = volume.Element("Density").ShouldNotBeNull();
        Attribute(density, "Value").ShouldBe("0.87");
        Attribute(density, "Unit").ShouldBe("g/mL");

        Attribute(chemicals[1], "Role").ShouldBe("LimitingReagent");
        var mass = chemicals[1].Element("MassAmount").ShouldNotBeNull();
        Attribute(mass, "Value").ShouldBe("2.5");
        Attribute(mass, "Unit").ShouldBe("μg");

        chemicals[2].Attribute("Role").ShouldBeNull();
        chemicals[2].Element("MassAmount").ShouldNotBeNull().HasAttributes.ShouldBeFalse();
    }

    [Theory]
    [InlineData("ng", "MassAmount")]
    [InlineData("ug", "MassAmount")]
    [InlineData("kL", "VolumeAmount")]
    [InlineData("cm3", "VolumeAmount")]
    public async Task Convert_SchemaAmountUnit_WritesAmountWithUnit(string unit, string expectedElement)
    {
        var experiment = MinimalExperiment();
        experiment.Materials.Add(Material("Water", MaterialPortionRoleJson.Solvent, new UnitValueJson { Value = 1, Unit = unit }));

        var xml = await Convert(experiment, withTrends: false);

        ShouldBeValid(xml);
        var chemical = XDocument.Parse(xml).Descendants("Chemical").ShouldHaveSingleItem();
        Attribute(chemical.Element(expectedElement).ShouldNotBeNull(), "Unit").ShouldBe(unit);
    }

    [Theory]
    [InlineData("g/cm3", "g/cm3")]
    [InlineData("μg/mL", "μg/mL")]
    [InlineData("kg/L", "g/mL")]
    public async Task Convert_DensityUnit_WritesSchemaDensityUnit(string unit, string expectedUnit)
    {
        var experiment = MinimalExperiment();
        experiment.Materials.Add(Material(
            "Water",
            MaterialPortionRoleJson.Solvent,
            new UnitValueJson { Value = 1, Unit = "mL" },
            density: new UnitValueJson { Value = 1, Unit = unit }));

        var xml = await Convert(experiment, withTrends: false);

        ShouldBeValid(xml);
        var density = XDocument.Parse(xml).Descendants("Density").ShouldHaveSingleItem();
        Attribute(density, "Unit").ShouldBe(expectedUnit);
    }

    [Fact]
    public async Task Convert_EquipmentUsedInSeveralStages_WritesItOnce()
    {
        var experiment = FullExperiment();
        var crystallization = experiment.Process.Stages[1];
        crystallization.StartTimeUtc = StageCompletion;
        crystallization.CompletionTimeUtc = ExperimentCompletion;

        var equipment = (await ConvertToDocument(experiment)).Descendants("Equipment").ShouldHaveSingleItem();

        Attribute(equipment, "Name").ShouldBe("EasyMax 102");
        Attribute(equipment, "SerialNumber").ShouldBe("14357");
        Attribute(equipment, "Description").ShouldBe("EasyMax 102 Workstation");
        Attribute(equipment, "TrackingId").ShouldBe(EquipmentTrackingId.ToString());
    }

    [Fact]
    public async Task Convert_InstrumentWithOwnEntryInEachStage_WritesItOnce()
    {
        var experiment = FullExperiment();
        var crystallization = experiment.Process.Stages[1];
        crystallization.StartTimeUtc = StageCompletion;
        crystallization.CompletionTimeUtc = ExperimentCompletion;
        crystallization.EquipmentCollection[0].TrackingId = Guid.NewGuid();

        var equipment = (await ConvertToDocument(experiment)).Descendants("Equipment").ShouldHaveSingleItem();

        Attribute(equipment, "SerialNumber").ShouldBe("14357");
        Attribute(equipment, "TrackingId").ShouldBe(EquipmentTrackingId.ToString());
    }

    [Fact]
    public async Task Convert_InstrumentsWithDifferentSerialNumbers_WritesBoth()
    {
        var experiment = FullExperiment();
        var crystallization = experiment.Process.Stages[1];
        crystallization.StartTimeUtc = StageCompletion;
        crystallization.CompletionTimeUtc = ExperimentCompletion;
        crystallization.EquipmentCollection[0].TrackingId = Guid.NewGuid();
        crystallization.EquipmentCollection[0].SerialNumber = "20891";

        var equipment = (await ConvertToDocument(experiment)).Descendants("Equipment").ToList();

        equipment.Select(item => Attribute(item, "SerialNumber")).ShouldBe(["14357", "20891"]);
    }

    [Fact]
    public async Task Convert_TrendStream_WritesTrendValuesWithTrendTimes()
    {
        var experiment = FullExperiment();

        var trend = (await ConvertToDocument(experiment, withTrends: true)).Descendants("Trend").ShouldHaveSingleItem();

        Attribute(trend, "Name").ShouldBe("Tr");
        Attribute(trend, "Unit").ShouldBe("°C");
        Attribute(trend, "StartTimeUTC").ShouldBe("2026-11-24T10:00:00Z");
        var values = trend.Elements("V").ToList();
        values.Select(value => Attribute(value, "T")).ShouldBe(new[] { "00:00:02", "01:30:00", "100:00:01" });
        values.Select(value => value.Value).ShouldBe(new[] { "20.5", "1.25", "-3" });
    }

    [Fact]
    public async Task Convert_NoTrendStream_WritesNoTrends()
    {
        var experiment = FullExperiment();

        var document = await ConvertToDocument(experiment, withTrends: false);

        document.Descendants("Trends").ShouldBeEmpty();
    }

    private async Task<string> Convert(ExperimentJson experiment, bool withTrends)
    {
        using var output = new MemoryStream();
        using var trends = withTrends ? await SerializeWithTrends(experiment) : null;

        await _converter.Convert(experiment, trends, output, TestContext.Current.CancellationToken);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private async Task<XDocument> ConvertToDocument(ExperimentJson experiment, bool withTrends = false) =>
        XDocument.Parse(await Convert(experiment, withTrends));

    private static async Task<MemoryStream> SerializeWithTrends(ExperimentJson experiment)
    {
        var stream = new MemoryStream();
        await ExperimentJsonSerializer.Serialize(
            stream,
            experiment,
            path => Task.FromResult<IEnumerable<TrendValueJson>>(
            [
                new TrendValueJson { RelativeTime = TimeSpan.FromSeconds(2.4), Value = 20.5 },
                new TrendValueJson { RelativeTime = TimeSpan.FromMinutes(90), Value = 1.25 },
                new TrendValueJson { RelativeTime = TimeSpan.FromHours(100) + TimeSpan.FromSeconds(0.5), Value = -3 },
            ]));
        stream.Position = 0;
        return stream;
    }

    private static ExperimentJson MinimalExperiment()
    {
        var experiment = new ExperimentJson
        {
            Id = Guid.Parse("476f149f-da39-4d4b-a852-2aae881eb0cf"),
            TrackingId = ExperimentTrackingId,
            Name = "E2E Export",
            Project = "Default Project",
            InProgressTime = ExperimentStart,
            ConcludedTime = ExperimentCompletion,
        };
        experiment.Process.ProcessType = ProcessTypeJson.Synthesis;
        experiment.Process.Stages.Add(new StageJson
        {
            TrackingId = StageTrackingId,
            StageType = StageTypeJson.CrystallizationStage,
            StartTimeUtc = StageStart,
            CompletionTimeUtc = StageCompletion,
        });
        return experiment;
    }

    private static ExperimentJson FullExperiment()
    {
        var experiment = new ExperimentJson
        {
            Id = Guid.Parse("476f149f-da39-4d4b-a852-2aae881eb0cf"),
            TrackingId = ExperimentTrackingId,
            UniqueElnId = "ELN-42",
            Name = "My Experiment",
            Project = "Default Project",
            InProgressTime = ExperimentStart,
            ConcludedTime = ExperimentCompletion,
        };
        experiment.Process.ProcessType = ProcessTypeJson.Synthesis;
        experiment.Process.TrackingId = Guid.Parse("b491988a-8c30-4302-a842-27bca28ad3a0");

        var reaction = new StageJson
        {
            TrackingId = StageTrackingId,
            StageType = StageTypeJson.ReactionStage,
            StartTimeUtc = StageStart,
            CompletionTimeUtc = StageCompletion,
        };
        reaction.OperationGroups.Add(OperationGroup(
            Operation(StageStart.AddMinutes(10), StageStart.AddMinutes(20)),
            Operation(StageStart.AddMinutes(30), StageStart.AddMinutes(40))));
        reaction.OperationGroups.Add(new OperationGroupJson());
        reaction.EquipmentCollection.Add(Instrument());
        experiment.Process.Stages.Add(reaction);

        var crystallization = new StageJson
        {
            TrackingId = Guid.Parse("c1d2e3f4-0000-4000-8000-000000000001"),
            StageType = StageTypeJson.CrystallizationStage,
        };
        crystallization.EquipmentCollection.Add(Instrument(withTrend: false));
        experiment.Process.Stages.Add(crystallization);

        experiment.Materials.Add(Material("Toluene", MaterialPortionRoleJson.Solvent, new UnitValueJson { Value = 50, Unit = "mL" }, "Lot123", new UnitValueJson { Value = 0.87, Unit = "kg/L" }));
        experiment.Materials.Add(Material("Bromine", MaterialPortionRoleJson.LimitingReactant, new UnitValueJson { Value = 2.5, Unit = "μg" }));
        experiment.Materials.Add(Material("Sodium", MaterialPortionRoleJson.Undefined, amount: null));

        return experiment;
    }

    private static OperationGroupJson OperationGroup(params OperationJson[] operations)
    {
        var group = new OperationGroupJson();
        foreach (var operation in operations)
        {
            var sequence = new OperationSequenceJson();
            sequence.Operations.Add(operation);
            group.OperationSequences.Add(sequence);
        }

        return group;
    }

    private static WaitOperationJson Operation(DateTime start, DateTime completion) =>
        new() { TrackingId = Guid.NewGuid(), StartTimeUtc = start, CompletionTimeUtc = completion };

    private static InstrumentJson Instrument(bool withTrend = true)
    {
        var instrument = new InstrumentJson
        {
            TrackingId = EquipmentTrackingId,
            Model = "EasyMax 102",
            SerialNumber = "14357",
            Description = "EasyMax 102 Workstation",
        };
        var occupation = new OccupationJson { TrackingId = Guid.NewGuid(), StartTimeUtc = StageStart, ReleaseTimeUtc = StageCompletion };
        if (withTrend)
        {
            occupation.Trends.Add(new TrendJson { Name = "Tr", Unit = "°C", StartTimeUtc = StageStart });
        }

        instrument.Zones.Add(new InstrumentZoneJson { Occupations = { occupation } });
        return instrument;
    }

    private static MaterialPortionJson Material(
        string name,
        MaterialPortionRoleJson role,
        UnitValueJson? amount,
        string lotNumber = "",
        UnitValueJson? density = null) =>
        new()
        {
            TrackingId = Guid.NewGuid(),
            Name = name,
            Role = role,
            LotNumber = lotNumber,
            Density = density,
            Quantity = new UnitValueParameterJson { Actual = amount },
        };
}
