// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System.Text;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Equipments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Samples;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;
using MettlerToledo.Labs.Experiments.Converters.Xml;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.XmlTestHelpers;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml;

public class OperationXmlWriterTests
{
    private static readonly DateTime ExperimentStart = new(2026, 11, 24, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StageStart = new(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime StageCompletion = new(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExperimentCompletion = new(2026, 11, 24, 13, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime OperationStart = new(2026, 11, 24, 10, 10, 0, DateTimeKind.Utc);
    private static readonly DateTime OperationCompletion = new(2026, 11, 24, 10, 40, 0, DateTimeKind.Utc);
    private static readonly Guid MaterialTrackingId = Guid.Parse("2f1c5a8e-3b4d-4e6f-9a7b-1c2d3e4f5a6b");
    private static readonly MaterialPortionReferenceJson Material = new() { TrackingId = MaterialTrackingId };
    private static readonly EquipmentReferenceJson Instrument = new() { TrackingId = Guid.NewGuid() };
    private static readonly EquipmentReferenceJson Peripheral = new() { TrackingId = Guid.NewGuid() };

    private readonly ExperimentXmlConverter _converter = new();

    [Fact]
    public async Task Convert_OperationsWithoutParameterValues_AreValidAgainstSchema()
    {
        var xml = await Convert(
            Ran(new WaitOperationJson { Parameters = new WaitParametersByDuration() }),
            Ran(new TimeMarkerOperationJson { Name = "Marker" }),
            Ran(new ResetQrtcIntegralOperationJson()),
            Ran(new RecordVirtualVolumeOperationJson { ObservedVolume = new UnitValueJson { Value = 10, Unit = "mL" } }),
            Ran(new HFCalorimetryDeterminationOperationJson { Parameters = new HFCalorimetryDeterminationParametersQuickJson() }),
            Ran(new RTCalorimetryDeterminationOperationJson { Parameters = new RTCalorimetryDeterminationParametersJson() }),
            Ran(new AgitateOperationJson { Parameters = new StirParametersJson() }),
            Ran(new TemperatureControlOperationJson { Parameters = new TemperatureControlParametersRampByDurationJson() }),
            Ran(new TemperatureControlOperationJson { Parameters = new TemperatureControlParametersNonLinearJson() }),
            Ran(new ReleaseOperationJson { Parameters = new ReleaseParametersCurrentJson() }));

        ShouldBeValid(xml);
        XDocument.Parse(xml).Descendants("OperationSequence").Single().Elements().Count().ShouldBe(10);
    }

    [Fact]
    public async Task Convert_Operation_WritesTimesStatusAndTrackingId()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByDuration() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var wait = XDocument.Parse(xml).Descendants("WaitOperation").ShouldHaveSingleItem();
        Attribute(wait, "TrackingId").ShouldBe(operation.TrackingId.ToString());
        Attribute(wait, "StartTimeUTC").ShouldBe("2026-11-24T10:10:00Z");
        Attribute(wait, "StartTimeRelative").ShouldBe("PT1H10M");
        Attribute(wait, "CompletionTimeUTC").ShouldBe("2026-11-24T10:40:00Z");
        Attribute(wait, "CompletionTimeRelative").ShouldBe("PT1H40M");
        Attribute(wait, "CompletionStatus").ShouldBe("Succeeded");
    }

    [Fact]
    public async Task Convert_AbortedOperation_WritesCompletionStatusAborted()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByDuration() });
        operation.CompletionStatus = OperationJson.CompletionStatusEnum.Aborted;

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var wait = XDocument.Parse(xml).Descendants("WaitOperation").ShouldHaveSingleItem();
        Attribute(wait, "CompletionStatus").ShouldBe("Aborted");
    }

    [Fact]
    public async Task Convert_OperationNotCompleted_WritesNoOperation()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByDuration() });
        operation.CompletionTimeUtc = null;

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        XDocument.Parse(xml).Descendants("WaitOperation").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OperationTypeJson.TakePicture)]
    [InlineData(OperationTypeJson.Charge)]
    public async Task Convert_DynamicOperationTypeNotInSchema_WritesNoOperation(OperationTypeJson? operationType)
    {
        var xml = await Convert(Ran(new DynamicOperationJson { OperationType = operationType }));

        ShouldBeValid(xml);
        XDocument.Parse(xml).Descendants("OperationSequence").Single().HasElements.ShouldBeFalse();
    }

    [Theory]
    [InlineData(OperationTypeJson.Centrifuge, "CentrifugeOperation")]
    [InlineData(OperationTypeJson.Chromatography, "ChromatographyOperation")]
    [InlineData(OperationTypeJson.Concentrate, "ConcentrateOperation")]
    [InlineData(OperationTypeJson.Discharge, "DischargeOperation")]
    [InlineData(OperationTypeJson.Dry, "DryOperation")]
    [InlineData(OperationTypeJson.Filter, "FilterOperation")]
    [InlineData(OperationTypeJson.Homogenize, "HomogenizeOperation")]
    [InlineData(OperationTypeJson.Hydrocyclone, "HydrocycloneOperation")]
    [InlineData(OperationTypeJson.Inert, "InertOperation")]
    [InlineData(OperationTypeJson.Mill, "MillOperation")]
    [InlineData(OperationTypeJson.PackAndLabel, "PackAndLabelOperation")]
    [InlineData(OperationTypeJson.PressureAdjust, "PressureAdjustOperation")]
    [InlineData(OperationTypeJson.Recirculate, "RecirculateOperation")]
    [InlineData(OperationTypeJson.Rinse, "RinseOperation")]
    [InlineData(OperationTypeJson.Separate, "SeparateOperation")]
    [InlineData(OperationTypeJson.Sieve, "SieveOperation")]
    [InlineData(OperationTypeJson.Transfer, "TransferOperation")]
    [InlineData(OperationTypeJson.Wash, "WashOperation")]
    [InlineData(OperationTypeJson.WetMill, "WetMillOperation")]
    [InlineData(OperationTypeJson.Settle, "SettleOperation")]
    [InlineData(OperationTypeJson.Wait, "WaitOperation")]
    [InlineData(OperationTypeJson.ResetIntegralQrRtc, "ResetIntegralQrRtcOperation")]
    public async Task Convert_DynamicOperationWithoutParameters_WritesOperationOfItsType(OperationTypeJson operationType, string expectedElementName)
    {
        var xml = await Convert(Ran(new DynamicOperationJson { OperationType = operationType }));

        ShouldBeValid(xml);
        XDocument.Parse(xml).Descendants("OperationSequence").Single().Elements().ShouldHaveSingleItem()
            .Name.LocalName.ShouldBe(expectedElementName);
    }

    [Fact]
    public async Task Convert_SeparateOperationWithParameters_WritesParametersInSchemaOrder()
    {
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Separate,
            Parameters =
            {
                Minutes("Duration", design: 15, actual: 20),
                new DynamicStringParameterJson { InternalName = "LowerLayer", StringValue = "Aqueous" },
                new DynamicStringParameterJson { InternalName = "LowerLayerDescription", StringValue = string.Empty },
                new DynamicStringParameterJson { InternalName = "UpperLayerDescription", StringValue = "Product in toluene" },
                new DynamicMaterialReferenceParameterJson
                {
                    InternalName = "UpperLayerContent",
                    Material = Material,
                    MaterialPortionUsage = MaterialPortionUsageJson.Output,
                },
                new DynamicStringParameterJson { InternalName = "UpperLayer", StringValue = "Organic with product" },
            },
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "SeparateOperation");
        actualValues.Elements().Select(element => element.Name.LocalName).ShouldBe(
        [
            "RequiresUserInteraction", "UpperLayer", "UpperLayerContent", "UpperLayerDescription", "UpperLayerAmount", "LowerLayer", "Duration",
        ]);
        actualValues.Element("UpperLayer").ShouldNotBeNull().Value.ShouldBe("Organic with product");
        Attribute(actualValues.Element("UpperLayerContent").ShouldNotBeNull(), "TrackingId").ShouldBe(MaterialTrackingId.ToString());
        actualValues.Element("UpperLayerDescription").ShouldNotBeNull().Value.ShouldBe("Product in toluene");
        ShouldHaveValue(actualValues.Element("UpperLayerAmount"), "48.5", "mL");
        ShouldHaveValue(actualValues.Element("Duration"), "20", "min");
    }

    [Fact]
    public async Task Convert_MillOperationWithUnitValues_WritesValuesInSchemaUnits()
    {
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Mill,
            Parameters =
            {
                Parameter("Speed", 3000, "rpm"),
                Parameter("SolidFeedRate", 2, "kg/h"),
                Parameter("MillPressure", 500, "mbar"),
                Parameter("VibrationFrequency", 50, "Hz"),
                Parameter("Torque", 12, "N*m"),
                Parameter("Temperature", 25, "°C"),
                new DynamicStringParameterJson { InternalName = "EndCondition", StringValue = "Particles below 10 μm" },
            },
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "MillOperation");
        ShouldHaveValue(actualValues.Element("Speed"), "3000", "rpm");
        ShouldHaveValue(actualValues.Element("SolidFeedRate"), "2", "kg/h");
        ShouldHaveValue(actualValues.Element("MillPressure"), "500", "mbar");
        ShouldHaveValue(actualValues.Element("VibrationFrequency"), "50", "Hz");
        ShouldHaveValue(actualValues.Element("Torque"), "12", "Nm");
        ShouldHaveValue(actualValues.Element("Temperature"), "25", "°C");
        actualValues.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe("Particles below 10 μm");
    }

    [Fact]
    public async Task Convert_FilterOperationWithBooleansAndChoices_WritesThem()
    {
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Filter,
            Parameters =
            {
                new DynamicBooleanParameterJson { InternalName = "Recirculate", Value = true },
                new DynamicBooleanParameterJson { InternalName = "WithVacuum", Value = false },
                new DynamicStringParameterJson { InternalName = "Solid", StringValue = "Waste" },
                Parameter("CakeHeight", 2.5, "cm"),
            },
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "FilterOperation");
        actualValues.Element("Recirculate").ShouldNotBeNull().Value.ShouldBe("true");
        actualValues.Element("WithVacuum").ShouldNotBeNull().Value.ShouldBe("false");
        actualValues.Element("Solid").ShouldNotBeNull().Value.ShouldBe("Waste");
        ShouldHaveValue(actualValues.Element("CakeHeight"), "2.5", "cm");
    }

    [Fact]
    public async Task Convert_RecirculateOperationWithCycles_WritesCyclesAsNumber()
    {
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Recirculate,
            Parameters = { Parameter("Cycles", 3, string.Empty), Parameter("FlowRate", 120, "L/h") },
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "RecirculateOperation");
        actualValues.Element("Cycles").ShouldNotBeNull().Value.ShouldBe("3");
        ShouldHaveValue(actualValues.Element("FlowRate"), "120", "L/h");
    }

    [Fact]
    public async Task Convert_ChemicalOfMaterialNotInExperiment_WritesChemicalWithoutAmount()
    {
        var unknownMaterial = new MaterialPortionReferenceJson { TrackingId = Guid.NewGuid() };
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Discharge,
            Parameters = { new DynamicMaterialReferenceParameterJson { InternalName = "Chemical", Material = unknownMaterial } },
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "DischargeOperation");
        Attribute(actualValues.Element("Chemical").ShouldNotBeNull(), "TrackingId").ShouldBe(unknownMaterial.TrackingId.ToString());
        actualValues.Element("Amount").ShouldBeNull();
    }

    [Theory]
    [InlineData(false, "true")]
    [InlineData(true, "false")]
    public async Task Convert_ManualOperationWithOrWithoutEquipment_WritesWhetherItRequiresUserInteraction(bool hasEquipment, string expected)
    {
        var operation = Ran(new DynamicOperationJson
        {
            OperationType = OperationTypeJson.Sieve,
            Equipment = hasEquipment ? Instrument : null,
        });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        ActualValues(xml, "SieveOperation").Element("RequiresUserInteraction").ShouldNotBeNull().Value.ShouldBe(expected);
    }

    [Fact]
    public async Task Convert_ManualWaitOperation_WritesManualCompletionWithMeasuredDuration()
    {
        var xml = await Convert(Ran(new DynamicOperationJson { OperationType = OperationTypeJson.Wait }));

        ShouldBeValid(xml);
        var manualCompletion = ActualValues(xml, "WaitOperation").Element("ManualCompletionParameterSet").ShouldNotBeNull();
        ShouldHaveValue(manualCompletion.Element("Duration"), "30", "min");
    }

    [Fact]
    public async Task Convert_ManualSettleOperation_WritesMeasuredDuration()
    {
        var xml = await Convert(Ran(new DynamicOperationJson { OperationType = OperationTypeJson.Settle }));

        ShouldBeValid(xml);
        ShouldHaveValue(ActualValues(xml, "SettleOperation").Element("Duration"), "30", "min");
    }

    [Theory]
    [InlineData(45, "45", "s")]
    [InlineData(1800, "30", "min")]
    [InlineData(5400, "1.5", "h")]
    public async Task Convert_OperationDuration_WritesMeasuredDuration(int seconds, string expectedValue, string expectedUnit)
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByDuration() });
        operation.CompletionTimeUtc = OperationStart.AddSeconds(seconds);

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var duration = ActualValues(xml, "WaitOperation").Descendants("Duration").ShouldHaveSingleItem();
        Attribute(duration, "Value").ShouldBe(expectedValue);
        Attribute(duration, "Unit").ShouldBe(expectedUnit);
    }

    [Fact]
    public async Task Convert_WaitByExpression_WritesEndConditionComparisons()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByExpressionJson { Expression = "Tr ≥ 50 | Tj < 10" } });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var endCondition = ActualValues(xml, "WaitOperation").Element("UntilConditionParameterSet").ShouldNotBeNull().Element("EndCondition").ShouldNotBeNull();
        Attribute(endCondition, "ConditionsBooleanOperator").ShouldBe("Or");
        var first = endCondition.Element("Condition1").ShouldNotBeNull();
        Attribute(first, "TrendExpression").ShouldBe("Tr");
        Attribute(first, "ComparisonOperator").ShouldBe(">=");
        Attribute(first, "ValueExpression").ShouldBe("50");
        var second = endCondition.Element("Condition2").ShouldNotBeNull();
        Attribute(second, "TrendExpression").ShouldBe("Tj");
        Attribute(second, "ComparisonOperator").ShouldBe("<");
        Attribute(second, "ValueExpression").ShouldBe("10");
    }

    [Theory]
    [InlineData("Tr = 50")]
    [InlineData("Tr > 50 & Tj < 10 & R > 100")]
    public async Task Convert_WaitByExpressionOtherThanComparisons_WritesManualCompletionWithExpression(string expression)
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByExpressionJson { Expression = expression } });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "WaitOperation");
        actualValues.Element("ManualCompletionParameterSet").ShouldNotBeNull();
        actualValues.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe(expression);
    }

    [Fact]
    public async Task Convert_WaitByEndCondition_WritesManualCompletionWithEndCondition()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByEndCondition { EndCondition = "Solid dissolved" } });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "WaitOperation");
        actualValues.Element("ManualCompletionParameterSet").ShouldNotBeNull();
        actualValues.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe("Solid dissolved");
    }

    [Fact]
    public async Task Convert_WaitByEndConditionLongerThanSchemaAllows_WritesShortenedEndCondition()
    {
        var operation = Ran(new WaitOperationJson { Parameters = new WaitParametersByEndCondition { EndCondition = new string('a', 151) } });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "WaitOperation");
        actualValues.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe(new string('a', 150));
    }

    [Fact]
    public async Task Convert_TimeMarker_WritesTimeMarkerName()
    {
        var operation = Ran(new TimeMarkerOperationJson { Name = "Seeding" });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "SetTimeMarkerOperation");
        Attribute(actualValues, "TimeMarkerName").ShouldBe("Seeding");
    }

    [Fact]
    public async Task Convert_RecordVirtualVolume_WritesObservedVolume()
    {
        var operation = Ran(new RecordVirtualVolumeOperationJson { ObservedVolume = new UnitValueJson { Value = 120.5, Unit = "mL" } });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var volume = ActualValues(xml, "RecordVirtualVolumeOperation").Element("ObservedVirtualVolume").ShouldNotBeNull();
        Attribute(volume, "Value").ShouldBe("120.5");
        Attribute(volume, "Unit").ShouldBe("mL");
    }

    [Fact]
    public async Task Convert_HfCalorimetryStandard_WritesPowerLevelDeterminationMethodAndDeltaTr()
    {
        var parameters = new HFCalorimetryDeterminationParametersStandardJson
        {
            PowerLevel = CalibrationPowerLevelJson.FiftyPercentPower,
            DeterminationSequence = CalorimetryDeterminationSequenceJson.UAndCpr,
        };
        parameters.WaitingTime.Actual = new UnitValueJson { Value = 5, Unit = "min" };
        parameters.DeltaTr.Actual = new UnitValueJson { Value = 2, Unit = "K" };

        var xml = await Convert(Ran(new HFCalorimetryDeterminationOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "HfCalDeterminationOperation");
        Attribute(actualValues, "CalibrationPowerLevel").ShouldBe("50%");
        Attribute(actualValues, "UAndCprDeterminationMethod").ShouldBe("U-cpr");
        Attribute(actualValues.Element("WaitingTime").ShouldNotBeNull(), "Value").ShouldBe("5");
        Attribute(actualValues.Element("DeltaTr").ShouldNotBeNull(), "Unit").ShouldBe("K");
    }

    [Fact]
    public async Task Convert_HfCalorimetryQuick_WritesQuickCalDetermination()
    {
        var parameters = new HFCalorimetryDeterminationParametersQuickJson { PowerLevel = CalibrationPowerLevelJson.RecommendedPower };

        var xml = await Convert(Ran(new HFCalorimetryDeterminationOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "QuickCalDeterminationOperation");
        Attribute(actualValues, "CalibrationPowerLevel").ShouldBe("100%");
    }

    [Theory]
    [InlineData("min⁻¹", "rpm")]
    [InlineData("s⁻¹", "Hz")]
    [InlineData("rps", "Hz")]
    public async Task Convert_Stirring_WritesStirWithSchemaSpeedUnit(string unit, string expectedUnit)
    {
        var parameters = new StirParametersJson();
        parameters.Speed.Actual = new UnitValueJson { Value = 300, Unit = unit };

        var xml = await Convert(Ran(new AgitateOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var endValue = ActualValues(xml, "StirOperation").Element("EndValue").ShouldNotBeNull();
        Attribute(endValue, "Value").ShouldBe("300");
        Attribute(endValue, "Unit").ShouldBe(expectedUnit);
    }

    [Fact]
    public async Task Convert_Shaking_WritesStirWithShakingSpeed()
    {
        var parameters = new ShakeParametersJson { Speed = new UnitValueParameterJson { Design = new UnitValueJson { Value = 500, Unit = "min⁻¹" } } };

        var xml = await Convert(Ran(new AgitateOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var endValue = ActualValues(xml, "StirOperation").Element("EndValue").ShouldNotBeNull();
        Attribute(endValue, "Value").ShouldBe("500");
    }

    [Fact]
    public async Task Convert_StirringAtLevel_WritesStirWithoutSpeed()
    {
        var parameters = new StirParametersJson();
        parameters.Speed.Actual = new UnitValueJson { Value = 5, Unit = "level" };

        var xml = await Convert(Ran(new AgitateOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var endValue = ActualValues(xml, "StirOperation").Element("EndValue").ShouldNotBeNull();
        endValue.HasAttributes.ShouldBeFalse();
    }

    [Fact]
    public async Task Convert_Swirling_WritesStirWithoutSpeed()
    {
        var operation = Ran(new AgitateOperationJson { Parameters = new SwirlParametersJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var endValue = ActualValues(xml, "StirOperation").Element("EndValue").ShouldNotBeNull();
        endValue.HasAttributes.ShouldBeFalse();
    }

    [Fact]
    public async Task Convert_TemperatureRampByRate_WritesActualValuesInSchemaUnits()
    {
        var parameters = new TemperatureControlParametersRampByRateJson { TemperatureControlMode = TemperatureControlModesJson.Reactor };
        parameters.Temperature.Design = new UnitValueJson { Value = 50, Unit = "°C" };
        parameters.Temperature.Actual = new UnitValueJson { Value = 49.5, Unit = "°C" };
        parameters.Rate.Design = new UnitValueJson { Value = 2, Unit = "°C/min" };
        parameters.EndValueMargin.Design = new UnitValueJson { Value = 1, Unit = "K" };

        var xml = await Convert(Ran(new TemperatureControlOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "HeatCoolOperation").Element("RampByRateParameterSet").ShouldNotBeNull();
        Attribute(parameterSet, "TemperatureControlMode").ShouldBe("Tr");
        Attribute(parameterSet.Element("EndValue").ShouldNotBeNull(), "Value").ShouldBe("49.5");
        Attribute(parameterSet.Element("EndValueStableBand").ShouldNotBeNull(), "Value").ShouldBe("1");
        Attribute(parameterSet.Element("Rate").ShouldNotBeNull(), "Unit").ShouldBe("K/min");
    }

    [Fact]
    public async Task Convert_TemperatureByExpression_WritesSetPointExpressionAndEndCondition()
    {
        var parameters = new TemperatureControlParametersByExpressionJson
        {
            TemperatureControlMode = TemperatureControlModesJson.Jacket,
            TemperatureExpression = "Tr + 5",
            EndConditionExpression = "Tr > 40",
        };

        var xml = await Convert(Ran(new TemperatureControlOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "HeatCoolOperation").Element("SetPointControlledByExpressionParameterSet").ShouldNotBeNull();
        Attribute(parameterSet, "TemperatureControlMode").ShouldBe("Tj");
        parameterSet.Element("SetPointExpression").ShouldNotBeNull().Value.ShouldBe("Tr + 5");
        Attribute(parameterSet.Element("EndCondition").ShouldNotBeNull().Element("Condition1").ShouldNotBeNull(), "ComparisonOperator").ShouldBe(">");
    }

    [Fact]
    public async Task Convert_TemperatureByExpressionWithAllowedRange_WritesAllowedTemperatures()
    {
        var parameters = new TemperatureControlParametersByExpressionJson { TemperatureExpression = "Tr + 5" };
        parameters.MinimumTemperature.Design = new UnitValueJson { Value = 10, Unit = "°C" };
        parameters.MaximumTemperature.Design = new UnitValueJson { Value = 90, Unit = "°C" };

        var xml = await Convert(Ran(new TemperatureControlOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "HeatCoolOperation").Element("SetPointControlledByExpressionParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("AllowedTemperatureMin").ShouldNotBeNull(), "Value").ShouldBe("10");
        Attribute(parameterSet.Element("AllowedTemperatureMax").ShouldNotBeNull(), "Value").ShouldBe("90");
    }

    [Fact]
    public async Task Convert_TemperatureByExpressionWithEndConditionOtherThanComparisons_WritesEndConditionDescription()
    {
        var parameters = new TemperatureControlParametersByExpressionJson { TemperatureExpression = "Tr + 5", EndConditionExpression = "Tr = 40" };

        var xml = await Convert(Ran(new TemperatureControlOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "HeatCoolOperation").Element("SetPointControlledByExpressionParameterSet").ShouldNotBeNull();
        parameterSet.Element("EndCondition").ShouldBeNull();
        parameterSet.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe("Tr = 40");
    }

    [Fact]
    public async Task Convert_TemperatureOff_WritesOffParameterSet()
    {
        var operation = Ran(new TemperatureControlOperationJson { Parameters = new TemperatureControlParametersOffJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "HeatCoolOperation");
        actualValues.Element("OffParameterSet").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_TemperatureDelta_WritesDistillWithJacketReactorDelta()
    {
        var parameters = new TemperatureControlParametersDeltaJson();
        parameters.EndJacketTemperature.Design = new UnitValueJson { Value = 80, Unit = "°C" };
        parameters.TjTrDelta.Design = new UnitValueJson { Value = 10, Unit = "K" };

        var xml = await Convert(Ran(new TemperatureControlOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "DistillOperation").Element("RampByDeltaTParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("EndValue").ShouldNotBeNull(), "Value").ShouldBe("80");
        Attribute(parameterSet.Element("Tj-Tr").ShouldNotBeNull(), "Value").ShouldBe("10");
    }

    [Fact]
    public async Task Convert_ReleaseWithDefinedValues_WritesUserDefinedSetPoints()
    {
        var parameters = new ReleaseParametersDefinedJson();
        parameters.Temperature.Design = new UnitValueJson { Value = 20, Unit = "°C" };
        parameters.StirringSpeed.Design = new UnitValueJson { Value = 100, Unit = "min⁻¹" };

        var xml = await Convert(Ran(new ReleaseOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var endConditions = ActualValues(xml, "EndExperimentOperation").Element("EndConditions").ShouldNotBeNull();
        Attribute(endConditions.Element("UserDefinedTjSet").ShouldNotBeNull(), "Value").ShouldBe("20");
        Attribute(endConditions.Element("UserDefinedRSet").ShouldNotBeNull(), "Unit").ShouldBe("rpm");
    }

    [Fact]
    public async Task Convert_ReleaseWithoutTemperatureAndSpeed_WritesThermostatAndStirrerOff()
    {
        var operation = Ran(new ReleaseOperationJson { Parameters = new ReleaseParametersDefinedJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var endConditions = ActualValues(xml, "EndExperimentOperation").Element("EndConditions").ShouldNotBeNull();
        endConditions.Element("EndExperimentThermostatState").ShouldNotBeNull().Value.ShouldBe("OffState");
        endConditions.Element("EndExperimentStirrerState").ShouldNotBeNull().Value.ShouldBe("OffState");
    }

    [Fact]
    public async Task Convert_ReleaseWithCurrentValues_WritesNoEndConditions()
    {
        var operation = Ran(new ReleaseOperationJson { Parameters = new ReleaseParametersCurrentJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "EndExperimentOperation");
        actualValues.HasElements.ShouldBeFalse();
    }

    [Fact]
    public async Task Convert_Observation_WritesNoteOfPhase()
    {
        var observation = Ran(new ObservationOperationJson { Notes = "Color changed", ObservationTime = OperationStart });

        var xml = await Convert(observation);

        ShouldBeValid(xml);
        var document = XDocument.Parse(xml);
        var note = document.Descendants("Phase").Single().Element("Notes").ShouldNotBeNull().Element("Note").ShouldNotBeNull();
        Attribute(note, "OccurrenceTimeUTC").ShouldBe("2026-11-24T10:10:00Z");
        Attribute(note, "Note").ShouldBe("Color changed");
        document.Descendants("OperationSequence").Single().HasElements.ShouldBeFalse();
    }

    [Fact]
    public async Task Convert_ObservationWithoutTime_WritesNoNote()
    {
        var xml = await Convert(new ObservationOperationJson { Notes = "Color changed" });

        ShouldBeValid(xml);
        XDocument.Parse(xml).Descendants("Notes").ShouldBeEmpty();
    }

    [Fact]
    public async Task Convert_ChargeByRate_WritesDoseAtRateWithChargedAmountAndRate()
    {
        var parameters = new ChargeByRateParametersJson();
        parameters.Rate.Design = new UnitValueJson { Value = 2, Unit = "mL/min" };
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = parameters, Equipment = Instrument, Peripherals = { Peripheral } });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "DoseAtRateOperation");
        actualValues.Element("RequiresUserInteraction").ShouldNotBeNull().Value.ShouldBe("false");
        Attribute(actualValues.Element("Chemical").ShouldNotBeNull(), "TrackingId").ShouldBe(MaterialTrackingId.ToString());
        var parameterSet = actualValues.Element("AutomaticParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("Amount").ShouldNotBeNull(), "Value").ShouldBe("48.5");
        Attribute(parameterSet.Element("Rate").ShouldNotBeNull(), "Unit").ShouldBe("mL/min");
        parameterSet.Element("Duration").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_ChargeWithoutPeripheral_WritesManualParameterSet()
    {
        var parameters = new ChargeByDurationParametersJson();
        parameters.Duration.Design = new UnitValueJson { Value = 30, Unit = "min" };

        var xml = await Convert(Ran(new ChargeOperationJson { Material = Material, Parameters = parameters }));

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "DoseAtRateOperation");
        actualValues.Element("ManualParameterSet").ShouldNotBeNull().Element("Rate").ShouldBeNull();
    }

    [Theory]
    [InlineData("mg/min", 500, "0.5", "g/min")]
    [InlineData("kg/min", 2, "2000", "g/min")]
    [InlineData("μL/min", 500, "0.5", "mL/min")]
    [InlineData("g/h", 120, "2", "g/min")]
    [InlineData("mL/s", 2, "2", "ml/s")]
    public async Task Convert_ChargeRateUnitNotInSchema_WritesRateConvertedToSchemaUnit(string unit, double value, string expectedValue, string expectedUnit)
    {
        var parameters = new ChargeByRateParametersJson();
        parameters.Rate.Actual = new UnitValueJson { Value = value, Unit = unit };
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = parameters, Peripherals = { Peripheral } });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var rate = ActualValues(xml, "DoseAtRateOperation").Descendants("Rate").ShouldHaveSingleItem();
        Attribute(rate, "Value").ShouldBe(expectedValue);
        Attribute(rate, "Unit").ShouldBe(expectedUnit);
    }

    [Fact]
    public async Task Convert_ChargeByDurationWithoutDuration_WritesAddAtOnceWithChargedAmount()
    {
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = new ChargeByDurationParametersJson() });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "AddAtOnceOperation");
        actualValues.Element("RequiresUserInteraction").ShouldNotBeNull().Value.ShouldBe("true");
        Attribute(actualValues.Element("Chemical").ShouldNotBeNull(), "TrackingId").ShouldBe(MaterialTrackingId.ToString());
        Attribute(actualValues.Element("Amount").ShouldNotBeNull(), "Value").ShouldBe("48.5");
    }

    [Fact]
    public async Task Convert_ChargeByAmountExpression_WritesSetpointControlledByExpression()
    {
        var parameters = new ChargeByAmountExpressionParametersJson
        {
            AmountExpression = "Vr * 2",
            EndConditionExpression = "Tr > 30",
            SuspendConditionExpression = "Tj ≥ 80",
            ChargeEndedByMaxAmountResponse = ChargeEndedByMaxAmountResponseJson.PauseProcedure,
        };
        parameters.MaximumAmount.Design = new UnitValueJson { Value = 100, Unit = "mL" };
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = parameters, Peripherals = { Peripheral } });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "DoseAtRateOperation").Element("AutomaticSetpointControlledByExpressionParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("EndCondition").ShouldNotBeNull().Element("Condition1").ShouldNotBeNull(), "TrendExpression").ShouldBe("Tr");
        Attribute(parameterSet.Element("HoldExpression").ShouldNotBeNull().Element("Condition1").ShouldNotBeNull(), "ComparisonOperator").ShouldBe(">=");
        Attribute(parameterSet.Element("MaximumDosedAmount").ShouldNotBeNull(), "Value").ShouldBe("100");
        parameterSet.Element("MaximumDosedAmountThenPauseProcedure").ShouldNotBeNull().Value.ShouldBe("true");
        parameterSet.Element("AmountExpression").ShouldNotBeNull().Value.ShouldBe("Vr * 2");
    }

    [Fact]
    public async Task Convert_ChargeByRateExpression_WritesRateControlledByExpressionWithMaximumDosingRate()
    {
        var parameters = new ChargeByRateExpressionParametersJson { RateExpression = "Tr / 10", EndConditionExpression = "Tr > 30" };
        parameters.MaximumRate.Design = new UnitValueJson { Value = 5, Unit = "mL/min" };
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = parameters, Peripherals = { Peripheral } });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "DoseAtRateOperation").Element("AutomaticRateControlledByExpressionParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("MaximumDosingRate").ShouldNotBeNull(), "Value").ShouldBe("5");
        Attribute(parameterSet.Element("Amount").ShouldNotBeNull(), "Value").ShouldBe("48.5");
        parameterSet.Element("RateExpression").ShouldNotBeNull().Value.ShouldBe("Tr / 10");
    }

    [Fact]
    public async Task Convert_ChargeByExpressionWithEndConditionOtherThanComparisons_WritesAutomaticWithEndConditionDescription()
    {
        var parameters = new ChargeByRateExpressionParametersJson { RateExpression = "2", EndConditionExpression = "Tr = 30" };
        var charge = Ran(new ChargeOperationJson { Material = Material, Parameters = parameters, Peripherals = { Peripheral } });

        var xml = await Convert(charge);

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "DoseAtRateOperation").Element("AutomaticParameterSet").ShouldNotBeNull();
        parameterSet.Element("EndConditionDescription").ShouldNotBeNull().Value.ShouldBe("Tr = 30");
    }

    [Fact]
    public async Task Convert_ControlPhRampByRate_WritesPhDosingWithEndValueAndRate()
    {
        var parameters = new ControlPhParametersRampByRateJson { DosingType = PhDosingTypeJson.Base, Material = Material };
        parameters.Ph.Design = new UnitValueJson { Value = 7.5, Unit = "pH" };
        parameters.Rate.Design = new UnitValueJson { Value = 0.1, Unit = "pH/min" };

        var xml = await Convert(Ran(new ControlPhOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlPHOperation").Element("RampByRateParameterSet").ShouldNotBeNull();
        Attribute(parameterSet, "PHDosingType").ShouldBe("Base");
        Attribute(parameterSet, "PHEndValue").ShouldBe("7.5");
        Attribute(parameterSet, "MinPHDeviation").ShouldBe("NaN");
        Attribute(parameterSet.Element("Chemical").ShouldNotBeNull(), "TrackingId").ShouldBe(MaterialTrackingId.ToString());
        Attribute(parameterSet.Element("Rate").ShouldNotBeNull(), "Value").ShouldBe("0.1");
    }

    [Theory]
    [InlineData("cm^3", 50, "50")]
    [InlineData("m^3", 0.001, "1000")]
    public async Task Convert_ControlPhMaxDosingAmountInCubicUnit_WritesMaxDosingAmountInMilliliters(string unit, double value, string expectedValue)
    {
        var parameters = new ControlPhParametersHoldActualJson { DosingType = PhDosingTypeJson.Acid, Material = Material };
        parameters.MaxChargedQuantity.Design = new UnitValueJson { Value = value, Unit = unit };

        var xml = await Convert(Ran(new ControlPhOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var maxDosingAmount = ActualValues(xml, "ControlPHOperation").Descendants("MaxPHDosingAmount").ShouldHaveSingleItem();
        Attribute(maxDosingAmount, "Value").ShouldBe(expectedValue);
        Attribute(maxDosingAmount, "Unit").ShouldBe("mL");
    }

    [Fact]
    public async Task Convert_ControlPhSwitchOff_WritesSwitchOffParameterSet()
    {
        var operation = Ran(new ControlPhOperationJson { Parameters = new ControlPhParametersSwitchOffJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "ControlPHOperation");
        actualValues.Element("SwitchOffParameterSet").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_ControlFinalControlElementOnForDuration_WritesEndValueWithItsUnit()
    {
        var parameters = new ControlFinalControlElementOnDurationParametersJson();
        parameters.Value.Design = new UnitValueJson { Value = 40, Unit = "%" };

        var xml = await Convert(Ran(new ControlFinalControlElementOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlFCEOperation").Element("SwitchOnDefinedTimeParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("EndValue").ShouldNotBeNull(), "Unit").ShouldBe("%");
        parameterSet.Element("Duration").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_ControlFinalControlElementOn_WritesEndValue()
    {
        var parameters = new ControlFinalControlElementOnParametersJson();
        parameters.Value.Design = new UnitValueJson { Value = 40, Unit = "%" };

        var xml = await Convert(Ran(new ControlFinalControlElementOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlFCEOperation").Element("SwitchOnUndefinedTimeParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("EndValue").ShouldNotBeNull(), "Value").ShouldBe("40");
    }

    [Fact]
    public async Task Convert_ControlFinalControlElementRampByDuration_WritesEndValueAndDuration()
    {
        var parameters = new ControlFinalControlElementRampByDurationParametersJson();
        parameters.EndValue.Design = new UnitValueJson { Value = 80, Unit = "%" };

        var xml = await Convert(Ran(new ControlFinalControlElementOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlFCEOperation").Element("RampByDurationParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("EndValue").ShouldNotBeNull(), "Value").ShouldBe("80");
        Attribute(parameterSet.Element("Duration").ShouldNotBeNull(), "Value").ShouldBe("30");
    }

    [Fact]
    public async Task Convert_ControlFinalControlElementOff_WritesSwitchOffParameterSet()
    {
        var operation = Ran(new ControlFinalControlElementOperationJson { Parameters = new ControlFinalControlElementOffParametersJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "ControlFCEOperation");
        actualValues.Element("SwitchOffParameterSet").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_ControlFinalControlElementByExpression_WritesSetPointExpressionAndEndCondition()
    {
        var parameters = new ControlFinalControlElementByExpressionParametersJson { ControlExpression = "Tr * 2", EndConditionExpression = "Tr < 20" };

        var xml = await Convert(Ran(new ControlFinalControlElementOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlFCEOperation").Element("ControlledByExpressionParameterSet").ShouldNotBeNull();
        parameterSet.Element("SetPointExpression").ShouldNotBeNull().Value.ShouldBe("Tr * 2");
        parameterSet.Element("EndCondition").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_ControlBalanceOn_WritesChemicalAndWaitForStable()
    {
        var parameters = new ControlBalanceOnParametersJson { Material = Material, WaitForStable = true };

        var xml = await Convert(Ran(new ControlBalanceOperationJson { Parameters = parameters }));

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "ControlBalanceOperation").Element("SwitchOnParameterSet").ShouldNotBeNull();
        Attribute(parameterSet.Element("Chemical").ShouldNotBeNull(), "TrackingId").ShouldBe(MaterialTrackingId.ToString());
        parameterSet.Element("TryToWaitForStableValue").ShouldNotBeNull().Value.ShouldBe("true");
    }

    [Fact]
    public async Task Convert_ControlBalanceOff_WritesSwitchOffParameterSet()
    {
        var operation = Ran(new ControlBalanceOperationJson { Parameters = new ControlBalanceOffParametersJson() });

        var xml = await Convert(operation);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "ControlBalanceOperation");
        actualValues.Element("SwitchOffParameterSet").ShouldNotBeNull();
    }

    [Fact]
    public async Task Convert_SingleSampleWithoutPeripheral_WritesManualSampleWithQuantity()
    {
        var parameters = new SingleSampleParametersJson { Preparation = "Filtered" };
        parameters.Quantity.Design = new UnitValueJson { Value = 2, Unit = "mL" };
        var sample = Ran(new SampleOperationJson { Parameters = parameters, CollectedSamples = { CollectedSample("S-1") } });

        var xml = await Convert(sample);

        ShouldBeValid(xml);
        var actualValues = ActualValues(xml, "TakeSampleOperation");
        var collectedSample = actualValues.Element("ManualParameterSet").ShouldNotBeNull().Element("Sample").ShouldNotBeNull();
        Attribute(collectedSample, "Id").ShouldBe("S-1");
        Attribute(collectedSample, "TimeUTC").ShouldBe("2026-11-24T10:20:00Z");
        Attribute(collectedSample.Element("Amount").ShouldNotBeNull(), "Value").ShouldBe("2");
        actualValues.Element("SamplePreparation").ShouldNotBeNull().Value.ShouldBe("Filtered");
    }

    [Fact]
    public async Task Convert_SingleSampleWithSampler_WritesAutomaticSampleWithDilutionFactor()
    {
        var parameters = new SingleSampleParametersJson();
        parameters.DilutionFactor.Design = new UnitValueJson { Value = 10, Unit = string.Empty };
        var sample = Ran(new SampleOperationJson { Parameters = parameters, Peripherals = { Peripheral }, CollectedSamples = { CollectedSample("S-1") } });

        var xml = await Convert(sample);

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "TakeSampleOperation").Element("AutomaticParameterSet").ShouldNotBeNull();
        parameterSet.Element("DilutionFactor").ShouldNotBeNull().Value.ShouldBe("10");
        Attribute(parameterSet.Element("Sample").ShouldNotBeNull(), "Id").ShouldBe("S-1");
    }

    [Fact]
    public async Task Convert_SampleSequence_WritesAllCollectedSamples()
    {
        var sample = Ran(new SampleOperationJson
        {
            Parameters = new SequenceSampleParametersJson { SequenceName = "Sequence" },
            Peripherals = { Peripheral },
            CollectedSamples = { CollectedSample("S-1"), CollectedSample("S-2") },
        });

        var xml = await Convert(sample);

        ShouldBeValid(xml);
        var parameterSet = ActualValues(xml, "TakeSampleOperation").Element("StartSequenceParameterSet").ShouldNotBeNull();
        parameterSet.Element("Samples").ShouldNotBeNull().Elements("Sample").Select(element => Attribute(element, "Id")).ShouldBe(new[] { "S-1", "S-2" });
    }

    private static SampleJson CollectedSample(string id) => new() { Id = id, TimeUtc = OperationStart.AddMinutes(10) };

    private async Task<string> Convert(params OperationJson[] operations)
    {
        var sequence = new OperationSequenceJson();
        foreach (var operation in operations)
        {
            sequence.Operations.Add(operation);
        }

        var stage = new StageJson { TrackingId = Guid.NewGuid(), StartTimeUtc = StageStart, CompletionTimeUtc = StageCompletion };
        stage.OperationGroups.Add(new OperationGroupJson { OperationSequences = { sequence } });

        var experiment = new ExperimentJson
        {
            TrackingId = Guid.NewGuid(),
            Name = "Operations",
            InProgressTime = ExperimentStart,
            ConcludedTime = ExperimentCompletion,
        };
        experiment.Process.Stages.Add(stage);
        experiment.Materials.Add(new MaterialPortionJson
        {
            TrackingId = MaterialTrackingId,
            Name = "Toluene",
            Quantity =
            {
                Design = new UnitValueJson { Value = 50, Unit = "mL" },
                Actual = new UnitValueJson { Value = 48.5, Unit = "mL" },
            },
        });

        using var output = new MemoryStream();
        await _converter.Convert(experiment, experimentJsonWithTrends: null, output, TestContext.Current.CancellationToken);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static T Ran<T>(T operation)
        where T : OperationJson
    {
        operation.TrackingId = Guid.NewGuid();
        operation.StartTimeUtc = OperationStart;
        operation.CompletionTimeUtc = OperationCompletion;
        operation.CompletionStatus = OperationJson.CompletionStatusEnum.Complete;
        return operation;
    }

    private static DynamicUnitValueParameterJson Parameter(string name, double value, string unit) =>
        new() { InternalName = name, Design = new UnitValueJson { Value = value, Unit = unit } };

    private static DynamicUnitValueParameterJson Minutes(string name, double design, double actual) =>
        new()
        {
            InternalName = name,
            Design = new UnitValueJson { Value = design, Unit = "min" },
            Actual = new UnitValueJson { Value = actual, Unit = "min" },
        };

    private static void ShouldHaveValue(XElement? element, string expectedValue, string expectedUnit)
    {
        Attribute(element.ShouldNotBeNull(), "Value").ShouldBe(expectedValue);
        Attribute(element.ShouldNotBeNull(), "Unit").ShouldBe(expectedUnit);
    }

    private static XElement ActualValues(string xml, string operationName) =>
        XDocument.Parse(xml).Descendants(operationName).ShouldHaveSingleItem().Element("ActualValues").ShouldNotBeNull();
}
