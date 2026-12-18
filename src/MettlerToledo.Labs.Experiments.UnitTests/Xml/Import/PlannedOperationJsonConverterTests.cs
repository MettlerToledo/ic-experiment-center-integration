// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;
using MettlerToledo.Labs.Experiments.Converters.Xml.Import;
using Shouldly;
using Xunit;
using static MettlerToledo.Labs.Experiments.UnitTests.Xml.Import.PlannedExperimentXml;

namespace MettlerToledo.Labs.Experiments.UnitTests.Xml.Import;

public class PlannedOperationJsonConverterTests
{
    private const string OperationTrackingId = "0d4b7f1e-52b7-4b54-9d0e-7a1c6f3e2b11";
    private const string UnknownTrackingId = "5b0c8f4e-0a1d-4c8e-9f51-2d6a7b3c4e99";
    private const string ManualDesignValues = "<DesignValues><RequiresUserInteraction>false</RequiresUserInteraction></DesignValues>";

    private const string Stir = """<StirOperation><DesignValues><Duration Value="5" Unit="min" /><EndValue Value="300" Unit="rpm" /></DesignValues></StirOperation>""";

    private const string Wait = """<WaitOperation><DesignValues><DurationParameterSet><Duration Value="10" Unit="min" /></DurationParameterSet></DesignValues></WaitOperation>""";

    private const string Pause = "<PauseOperation><DesignValues /></PauseOperation>";

    private const string OperatorMessage = "<OperatorMessageOperation><DesignValues><Message>Check the reactor</Message><WaitForUserAcknowledgement>true</WaitForUserAcknowledgement></DesignValues></OperatorMessageOperation>";

    private static readonly Dictionary<string, string> EveryOperation = new()
    {
        ["CentrifugeOperation"] = $"<CentrifugeOperation>{ManualDesignValues}</CentrifugeOperation>",
        ["ChromatographyOperation"] = $"<ChromatographyOperation>{ManualDesignValues}</ChromatographyOperation>",
        ["ConcentrateOperation"] = $"<ConcentrateOperation>{ManualDesignValues}</ConcentrateOperation>",
        ["DischargeOperation"] = $"<DischargeOperation>{ManualDesignValues}</DischargeOperation>",
        ["DryOperation"] = $"<DryOperation>{ManualDesignValues}</DryOperation>",
        ["FilterOperation"] = $"<FilterOperation>{ManualDesignValues}</FilterOperation>",
        ["HomogenizeOperation"] = $"<HomogenizeOperation>{ManualDesignValues}</HomogenizeOperation>",
        ["HydrocycloneOperation"] = $"<HydrocycloneOperation>{ManualDesignValues}</HydrocycloneOperation>",
        ["InertOperation"] = $"<InertOperation>{ManualDesignValues}</InertOperation>",
        ["MillOperation"] = $"<MillOperation>{ManualDesignValues}</MillOperation>",
        ["PackAndLabelOperation"] = $"<PackAndLabelOperation>{ManualDesignValues}</PackAndLabelOperation>",
        ["PressureAdjustOperation"] = $"<PressureAdjustOperation>{ManualDesignValues}</PressureAdjustOperation>",
        ["RecirculateOperation"] = $"<RecirculateOperation>{ManualDesignValues}</RecirculateOperation>",
        ["RinseOperation"] = $"<RinseOperation>{ManualDesignValues}</RinseOperation>",
        ["SeparateOperation"] = $"<SeparateOperation>{ManualDesignValues}</SeparateOperation>",
        ["SieveOperation"] = $"<SieveOperation>{ManualDesignValues}</SieveOperation>",
        ["TransferOperation"] = $"<TransferOperation>{ManualDesignValues}</TransferOperation>",
        ["WashOperation"] = $"<WashOperation>{ManualDesignValues}</WashOperation>",
        ["WetMillOperation"] = $"<WetMillOperation>{ManualDesignValues}</WetMillOperation>",
        ["ControlPHOperation"] = "<ControlPHOperation><DesignValues><SwitchOffParameterSet /></DesignValues></ControlPHOperation>",
        ["DoseAtRateOperation"] = DoseAtRate("""<ManualParameterSet><Duration Value="10" Unit="min" /></ManualParameterSet>"""),
        ["DistillOperation"] = DistillOrReflux("DistillOperation", """<RampByDeltaTParameterSet><EndValue Value="120" Unit="°C" /><Tj-Tr Value="20" Unit="K" /></RampByDeltaTParameterSet>"""),
        ["EndExperimentOperation"] = "<EndExperimentOperation><DesignValues /></EndExperimentOperation>",
        ["HeatCoolOperation"] = HeatCool("""<RampByDurationParameterSet><EndValue Value="50" Unit="°C" /><Duration Value="30" Unit="min" /></RampByDurationParameterSet>"""),
        ["HfCalDeterminationOperation"] = HfCalorimetry("100%", "U-cpr-U"),
        ["AddAtOnceOperation"] = AddAtOnce(),
        ["OperatorMessageOperation"] = OperatorMessage,
        ["PauseOperation"] = Pause,
        ["QuickCalDeterminationOperation"] = QuickCalorimetry("100%"),
        ["RecordVirtualVolumeOperation"] = "<RecordVirtualVolumeOperation><DesignValues /></RecordVirtualVolumeOperation>",
        ["RefluxOperation"] = DistillOrReflux("RefluxOperation", """<RampByDeltaTParameterSet><EndValue Value="120" Unit="°C" /><Tj-Tr Value="20" Unit="K" /></RampByDeltaTParameterSet>"""),
        ["ResetIntegralQrRtcOperation"] = "<ResetIntegralQrRtcOperation><DesignValues /></ResetIntegralQrRtcOperation>",
        ["RTCalDeterminationOperation"] = RtCalorimetry("K"),
        ["SettleOperation"] = "<SettleOperation><DesignValues /></SettleOperation>",
        ["StirOperation"] = Stir,
        ["TakeSampleOperation"] = TakeSample("<ManualParameterSet />"),
        ["WaitOperation"] = Wait,
    };

    private readonly PlannedExperimentXmlValidator _validator = new();
    private readonly PlannedExperimentJsonConverter _converter = new();

    [Fact]
    public async Task Convert_StirOperation_AgitateOperationWithSpeedAndDuration()
    {
        var experiment = Convert($"""<StirOperation TrackingId="{OperationTrackingId}" Comment="Mix"><DesignValues><Duration Value="5" Unit="min" /><EndValue Value="300" Unit="rpm" /></DesignValues></StirOperation>""");

        var operation = Operation<AgitateOperationJson>(experiment);
        operation.TrackingId.ShouldBe(Guid.Parse(OperationTrackingId));
        operation.StartTimeUtc.ShouldBeNull();
        operation.Equipment.ShouldBeNull();
        var parameters = operation.Parameters.ShouldBeOfType<StirParametersJson>();
        ShouldBe(parameters.Speed.Design, 300, "min⁻¹");
        ShouldBe(parameters.Duration.Design, 5, "min");
        parameters.StirrerType.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_OperationWithoutTrackingId_NewTrackingId()
    {
        var experiment = Convert(Stir);

        Operation<AgitateOperationJson>(experiment).TrackingId.ShouldNotBe(Guid.Empty);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_SeveralOperations_OperationsInTheOrderOfTheFile()
    {
        var experiment = Convert(Wait + Stir + Wait);

        Operations(experiment).Select(operation => operation.GetType())
            .ShouldBe([typeof(WaitOperationJson), typeof(AgitateOperationJson), typeof(WaitOperationJson)]);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_SeveralOperationSequences_OperationsInTheirOperationSequence()
    {
        var stage = $"""
            <Stage StageType="Reaction">
              <Phases>
                <Phase>
                  <OperationSequences>
                    <OperationSequence>{Stir}</OperationSequence>
                    <OperationSequence>{Wait}</OperationSequence>
                  </OperationSequences>
                </Phase>
                <Phase>
                  <OperationSequences>
                    <OperationSequence />
                  </OperationSequences>
                </Phase>
              </Phases>
            </Stage>
            """;

        var experiment = ConvertStages(stage);

        var operationGroups = experiment.Process.Stages.ShouldHaveSingleItem().OperationGroups;
        operationGroups.Count.ShouldBe(2);
        operationGroups[0].OperationSequences[0].Operations.ShouldHaveSingleItem().ShouldBeOfType<AgitateOperationJson>();
        operationGroups[0].OperationSequences[1].Operations.ShouldHaveSingleItem().ShouldBeOfType<WaitOperationJson>();
        operationGroups[1].OperationSequences.ShouldHaveSingleItem().Operations.ShouldBeEmpty();
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData(Pause)]
    [InlineData(OperatorMessage)]
    public async Task Convert_OperationWithoutOperationInTheExperimentJson_LeftOut(string operation)
    {
        var experiment = Convert(Stir + operation + Wait);

        Operations(experiment).Select(operationJson => operationJson.GetType())
            .ShouldBe([typeof(AgitateOperationJson), typeof(WaitOperationJson)]);
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("""TemperatureControlMode="Tr" """, TemperatureControlModesJson.Reactor)]
    [InlineData("""TemperatureControlMode="Tj" """, TemperatureControlModesJson.Jacket)]
    [InlineData("", TemperatureControlModesJson.Reactor)]
    public async Task Convert_HeatCoolRampByDuration_TemperatureControlRampByDuration(string mode, TemperatureControlModesJson expectedMode)
    {
        var experiment = Convert(HeatCool($"""
            <RampByDurationParameterSet {mode}>
              <EndValue Value="50" Unit="°C" />
              <EndConditionDescription>Until dissolved</EndConditionDescription>
              <Duration Value="30" Unit="min" />
            </RampByDurationParameterSet>
            """));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersRampByDurationJson>();
        parameters.TemperatureControlMode.ShouldBe(expectedMode);
        ShouldBe(parameters.Temperature.Design, 50, "°C");
        ShouldBe(parameters.Duration.Design, 30, "min");
        parameters.EndValueMargin.Design.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_HeatCoolAsFastAsPossible_TemperatureControlRampByDurationWithoutDuration()
    {
        var experiment = Convert(HeatCool("""<RampByDurationParameterSet><EndValue Value="50" Unit="°C" /><AsFastAsPossible>true</AsFastAsPossible></RampByDurationParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersRampByDurationJson>();
        ShouldBe(parameters.Temperature.Design, 50, "°C");
        parameters.Duration.Design.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_HeatCoolRampByRate_TemperatureControlRampByRate()
    {
        var experiment = Convert(HeatCool("""<RampByRateParameterSet TemperatureControlMode="Tj"><EndValue Value="-10" Unit="°C" /><Rate Value="2" Unit="K/min" /></RampByRateParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersRampByRateJson>();
        parameters.TemperatureControlMode.ShouldBe(TemperatureControlModesJson.Jacket);
        ShouldBe(parameters.Temperature.Design, -10, "°C");
        ShouldBe(parameters.Rate.Design, 2, "K/min");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_HeatCoolNonlinearRamp_TemperatureControlNonLinearOfTheReactor()
    {
        var experiment = Convert(HeatCool("""<NonlinearTrRampParameterSet><EndValue Value="20" Unit="°C" /><Duration Value="2" Unit="h" /><Exponent>2.5</Exponent></NonlinearTrRampParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersNonLinearJson>();
        parameters.TemperatureControlMode.ShouldBe(TemperatureControlModesJson.Reactor);
        ShouldBe(parameters.Temperature.Design, 20, "°C");
        ShouldBe(parameters.Duration.Design, 2, "h");
        parameters.Exponent.ShouldBe(2.5);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_HeatCoolSetPointByExpression_TemperatureControlByExpression()
    {
        var experiment = Convert(HeatCool("""
            <SetPointControlledByExpressionParameterSet TemperatureControlMode="Tr">
              <SetPointExpression>Tr + 5</SetPointExpression>
              <AllowedTemperatureMin Value="10" Unit="°C" />
              <AllowedTemperatureMax Value="80" Unit="°C" />
              <EndCondition>
                <Condition1 TrendExpression="Tr" ComparisonOperator="&gt;=" ValueExpression="75" />
              </EndCondition>
            </SetPointControlledByExpressionParameterSet>
            """));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersByExpressionJson>();
        parameters.TemperatureControlMode.ShouldBe(TemperatureControlModesJson.Reactor);
        parameters.TemperatureExpression.ShouldBe("Tr + 5");
        ShouldBe(parameters.MinimumTemperature.Design, 10, "°C");
        ShouldBe(parameters.MaximumTemperature.Design, 80, "°C");
        parameters.EndConditionExpression.ShouldBe("Tr >= 75");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_HeatCoolSetPointByExpressionWithoutModeLimitsAndEndCondition_TemperatureControlByExpressionOfTheReactorWithoutThem()
    {
        var experiment = Convert(HeatCool("<SetPointControlledByExpressionParameterSet><SetPointExpression>Tr + 5</SetPointExpression></SetPointControlledByExpressionParameterSet>"));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersByExpressionJson>();
        parameters.TemperatureControlMode.ShouldBe(TemperatureControlModesJson.Reactor);
        parameters.MinimumTemperature.Design.ShouldBeNull();
        parameters.MaximumTemperature.Design.ShouldBeNull();
        parameters.EndConditionExpression.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("DistillOperation")]
    [InlineData("RefluxOperation")]
    public async Task Convert_DistillOrRefluxRampByDeltaT_TemperatureControlDelta(string elementName)
    {
        var experiment = Convert(DistillOrReflux(elementName, """<RampByDeltaTParameterSet><EndValue Value="120" Unit="°C" /><Tj-Tr Value="20" Unit="K" /></RampByDeltaTParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersDeltaJson>();
        ShouldBe(parameters.EndJacketTemperature.Design, 120, "°C");
        ShouldBe(parameters.TjTrDelta.Design, 20, "K");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("DistillOperation", """<RampByDurationParameterSet><EndValue Value="120" Unit="°C" /><EndValueStableBand Value="1" Unit="K" /><Duration Value="30" Unit="min" /></RampByDurationParameterSet>""")]
    [InlineData("DistillOperation", """<RampByDurationParameterSet><EndValue Value="120" Unit="°C" /><AsFastAsPossible>true</AsFastAsPossible></RampByDurationParameterSet>""")]
    [InlineData("RefluxOperation", """<RampByRateParameterSet><EndValue Value="120" Unit="°C" /><Rate Value="2" Unit="K/min" /></RampByRateParameterSet>""")]
    public async Task Convert_DistillOrRefluxRampByDurationOrRate_TemperatureControlDeltaWithoutDelta(string elementName, string parameterSet)
    {
        var experiment = Convert(DistillOrReflux(elementName, parameterSet));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersDeltaJson>();
        ShouldBe(parameters.EndJacketTemperature.Design, 120, "°C");
        parameters.TjTrDelta.Design.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_AddAtOnceWithAmount_ChargeWithoutDurationOfTheChemicalWithTheAmount()
    {
        var experiment = Convert(AddAtOnce("""<Amount Value="1.5" Unit="ml" />"""));

        var operation = Operation<ChargeOperationJson>(experiment);
        operation.Parameters.ShouldBeOfType<ChargeByDurationParametersJson>().Duration.Design.ShouldBeNull();
        operation.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        var material = experiment.Materials.Single(material => material.TrackingId == Guid.Parse(ChemicalTrackingId));
        ShouldBe(material.Quantity.Design, 1.5, "mL");
        experiment.Materials.Count.ShouldBe(2);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_AddAtOnceWithoutAmount_ChargeOfTheChemicalWithTheAmountOfTheChemical()
    {
        var experiment = Convert(AddAtOnce());

        var operation = Operation<ChargeOperationJson>(experiment);
        operation.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(experiment.Materials[0].Quantity.Design, 2, "mL");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_DoseAtRateManualWithRate_ChargeByRateOfTheChemicalWithTheAmount()
    {
        var experiment = Convert(DoseAtRate("""
            <ManualParameterSet>
              <Amount Value="25" Unit="g" />
              <Rate Value="5" Unit="g/min" />
              <EndConditionDescription>Until all is added</EndConditionDescription>
            </ManualParameterSet>
            """));

        var operation = Operation<ChargeOperationJson>(experiment);
        ShouldBe(operation.Parameters.ShouldBeOfType<ChargeByRateParametersJson>().Rate.Design, 5, "g/min");
        operation.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(experiment.Materials[0].Quantity.Design, 25, "g");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_DoseAtRateAutomaticWithDuration_ChargeByDurationOfTheChemical()
    {
        var experiment = Convert(DoseAtRate("""
            <AutomaticParameterSet>
              <Duration Value="30" Unit="min" />
              <HoldIfTrGreaterThan Value="60" Unit="°C" />
            </AutomaticParameterSet>
            """));

        var operation = Operation<ChargeOperationJson>(experiment);
        ShouldBe(operation.Parameters.ShouldBeOfType<ChargeByDurationParametersJson>().Duration.Design, 30, "min");
        operation.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(experiment.Materials[0].Quantity.Design, 2, "mL");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChemicalUsedByTwoOperations_SecondOperationUsesCopyOfTheMaterialWithItsAmount()
    {
        var experiment = Convert(AddAtOnce("""<Amount Value="0.5" Unit="ml" />""") + AddAtOnce("""<Amount Value="1.5" Unit="ml" />"""));

        var operations = Operations(experiment);
        var first = operations[0].ShouldBeOfType<ChargeOperationJson>().Material.ShouldNotBeNull();
        var second = operations[1].ShouldBeOfType<ChargeOperationJson>().Material.ShouldNotBeNull();
        first.TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        second.TrackingId.ShouldNotBe(first.TrackingId);
        experiment.Materials.Count.ShouldBe(3);
        ShouldBe(experiment.Materials[0].Quantity.Design, 0.5, "mL");
        var copy = experiment.Materials[2];
        copy.TrackingId.ShouldBe(second.TrackingId);
        copy.Name.ShouldBe("Chemical 1");
        copy.Role.ShouldBe(MaterialPortionRoleJson.Solvent);
        copy.LotNumber.ShouldBe("Lot123");
        ShouldBe(copy.Density, 0.5, "g/mL");
        ShouldBe(copy.Quantity.Design, 1.5, "mL");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChemicalUsedAgainWithoutAmount_CopyOfTheMaterialWithTheAmountOfTheChemical()
    {
        var experiment = Convert(AddAtOnce("""<Amount Value="0.5" Unit="ml" />""") + AddAtOnce());

        ShouldBe(experiment.Materials[0].Quantity.Design, 0.5, "mL");
        ShouldBe(experiment.Materials[2].Quantity.Design, 2, "mL");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChargeOfSubstance_ChargeOfTheMaterialOfTheSubstance()
    {
        var experiment = Convert(AddAtOnce("""<Amount Value="3" Unit="mg" />""", SubstanceTrackingId));

        Operation<ChargeOperationJson>(experiment).Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(SubstanceTrackingId));
        ShouldBe(experiment.Materials[1].Quantity.Design, 3, "mg");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChargeOfChemicalThatIsNotInTheFile_ChargeWithoutMaterial()
    {
        var experiment = Convert(AddAtOnce("""<Amount Value="3" Unit="mg" />""", UnknownTrackingId));

        Operation<ChargeOperationJson>(experiment).Material.ShouldBeNull();
        experiment.Materials.Count.ShouldBe(2);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_TakeSampleManual_SingleSample()
    {
        var experiment = Convert(TakeSample("<ManualParameterSet />"));

        var parameters = Operation<SampleOperationJson>(experiment).Parameters.ShouldBeOfType<SingleSampleParametersJson>();
        parameters.DilutionFactor.Design.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_TakeSampleAutomatic_SingleSampleWithDilutionFactor()
    {
        var experiment = Convert(TakeSample("<AutomaticParameterSet><DilutionFactor>10</DilutionFactor></AutomaticParameterSet>"));

        var parameters = Operation<SampleOperationJson>(experiment).Parameters.ShouldBeOfType<SingleSampleParametersJson>();
        ShouldBe(parameters.DilutionFactor.Design, 10, string.Empty);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_TakeSampleStartSequence_SequenceSample()
    {
        var experiment = Convert(TakeSample("<StartSequenceParameterSet />"));

        Operation<SampleOperationJson>(experiment).Parameters.ShouldBeOfType<SequenceSampleParametersJson>();
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("Acid", PhDosingTypeJson.Acid)]
    [InlineData("Base", PhDosingTypeJson.Base)]
    public async Task Convert_ControlPhRampByRate_ControlPhRampByRateWithDosingOfTheChemical(string dosingType, PhDosingTypeJson expectedDosingType)
    {
        var experiment = Convert($"""
            <ControlPHOperation>
              <DesignValues>
                <RampByRateParameterSet PHDosingType="{dosingType}" MinPHDeviation="0.1" MinActivation="2" PHEndValue="7.5">
                  <Chemical TrackingId="{ChemicalTrackingId}" />
                  <MixingTime Value="30" Unit="sec" />
                  <MaxPHDosingAmount Value="50" Unit="ml" />
                  <PHStabilityCriterium Value="0.05" Unit="pH/min" />
                  <Rate Value="0.5" Unit="pH/min" />
                </RampByRateParameterSet>
              </DesignValues>
            </ControlPHOperation>
            """);

        var parameters = Operation<ControlPhOperationJson>(experiment).Parameters.ShouldBeOfType<ControlPhParametersRampByRateJson>();
        parameters.DosingType.ShouldBe(expectedDosingType);
        parameters.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(parameters.Ph.Design, 7.5, "pH");
        ShouldBe(parameters.Rate.Design, 0.5, "pH/min");
        ShouldBe(parameters.MixingTime.Design, 30, "s");
        ShouldBe(parameters.MinPhDeviation.Design, 0.1, "pH");
        ShouldBe(parameters.PhStabilityRate.Design, 0.05, "pH/min");
        ShouldBe(parameters.MaxChargedQuantity.Design, 50, "mL");
        ShouldBe(experiment.Materials[0].Quantity.Design, 2, "mL");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ControlPhRampByRateWithoutOptionalValues_ControlPhRampByRateWithoutThem()
    {
        var experiment = Convert("""<ControlPHOperation><DesignValues><RampByRateParameterSet PHEndValue="7.5" /></DesignValues></ControlPHOperation>""");

        var parameters = Operation<ControlPhOperationJson>(experiment).Parameters.ShouldBeOfType<ControlPhParametersRampByRateJson>();
        ShouldBe(parameters.Ph.Design, 7.5, "pH");
        parameters.Material.ShouldBeNull();
        parameters.Rate.Design.ShouldBeNull();
        parameters.MixingTime.Design.ShouldBeNull();
        parameters.MinPhDeviation.Design.ShouldBeNull();
        parameters.PhStabilityRate.Design.ShouldBeNull();
        parameters.MaxChargedQuantity.Design.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ControlPhHoldActualValue_ControlPhHoldActualWithDosingOfTheChemical()
    {
        var experiment = Convert($"""
            <ControlPHOperation>
              <DesignValues>
                <HoldActualValueParameterSet PHDosingType="Base" MinPHDeviation="0.2">
                  <Chemical TrackingId="{ChemicalTrackingId}" />
                  <MixingTime Value="1" Unit="min" />
                </HoldActualValueParameterSet>
              </DesignValues>
            </ControlPHOperation>
            """);

        var parameters = Operation<ControlPhOperationJson>(experiment).Parameters.ShouldBeOfType<ControlPhParametersHoldActualJson>();
        parameters.DosingType.ShouldBe(PhDosingTypeJson.Base);
        parameters.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(parameters.MixingTime.Design, 1, "min");
        ShouldBe(parameters.MinPhDeviation.Design, 0.2, "pH");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ControlPhSwitchOff_ControlPhSwitchOff()
    {
        var experiment = Convert("<ControlPHOperation><DesignValues><SwitchOffParameterSet /></DesignValues></ControlPHOperation>");

        Operation<ControlPhOperationJson>(experiment).Parameters.ShouldBeOfType<ControlPhParametersSwitchOffJson>();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_WaitDuration_WaitByDuration()
    {
        var experiment = Convert(Wait);

        ShouldBe(Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByDuration>().Duration.Design, 10, "min");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [MemberData(nameof(ComparisonOperators))]
    public async Task Convert_WaitUntilCondition_WaitByExpressionOfTheCondition(string comparisonOperator)
    {
        var experiment = Convert(WaitUntil($"""<EndCondition><Condition1 TrendExpression="Tr" ComparisonOperator="{System.Security.SecurityElement.Escape(comparisonOperator)}" ValueExpression="50" /></EndCondition>"""));

        Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByExpressionJson>().Expression.ShouldBe($"Tr {comparisonOperator} 50");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("""ConditionsBooleanOperator="And" """, "(Tr > 50) & (Tj < 60)")]
    [InlineData("""ConditionsBooleanOperator="Or" """, "(Tr > 50) | (Tj < 60)")]
    [InlineData("", "(Tr > 50) & (Tj < 60)")]
    public async Task Convert_WaitUntilTwoConditions_WaitByExpressionOfBothConditions(string booleanOperator, string expectedExpression)
    {
        var experiment = Convert(WaitUntil($"""
            <EndCondition {booleanOperator}>
              <Condition1 TrendExpression="Tr" ComparisonOperator="&gt;" ValueExpression="50" />
              <Condition2 TrendExpression="Tj" ComparisonOperator="&lt;" ValueExpression="60" />
            </EndCondition>
            """));

        Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByExpressionJson>().Expression.ShouldBe(expectedExpression);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_WaitManualCompletion_WaitByEndConditionWithTheDescription()
    {
        var experiment = Convert("<WaitOperation><DesignValues><ManualCompletionParameterSet /><EndConditionDescription>Until clear</EndConditionDescription></DesignValues></WaitOperation>");

        Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByEndCondition>().EndCondition.ShouldBe("Until clear");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_WaitManualCompletionWithoutDescription_WaitByEndConditionWithoutEndCondition()
    {
        var experiment = Convert("<WaitOperation><DesignValues><ManualCompletionParameterSet /></DesignValues></WaitOperation>");

        Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByEndCondition>().EndCondition.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_EndExperimentWithoutEndConditions_ReleaseWithCurrentParameters()
    {
        var experiment = Convert("<EndExperimentOperation><DesignValues /></EndExperimentOperation>");

        Operation<ReleaseOperationJson>(experiment).Parameters.ShouldBeOfType<ReleaseParametersCurrentJson>();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_EndExperimentWithUserDefinedValues_ReleaseWithTemperatureAndStirringSpeed()
    {
        var experiment = Convert(EndExperiment("""<UserDefinedTjSet Value="25" Unit="°C" /><UserDefinedRSet Value="100" Unit="rpm" />"""));

        var parameters = Operation<ReleaseOperationJson>(experiment).Parameters.ShouldBeOfType<ReleaseParametersDefinedJson>();
        ShouldBe(parameters.Temperature.Design, 25, "°C");
        ShouldBe(parameters.StirringSpeed.Design, 100, "min⁻¹");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [MemberData(nameof(ThermostatStates))]
    public async Task Convert_EndExperimentWithThermostatAndStirrerState_ReleaseWithoutTemperatureAndWithStirringSpeedZero(string thermostatState)
    {
        var experiment = Convert(EndExperiment($"<EndExperimentThermostatState>{thermostatState}</EndExperimentThermostatState><EndExperimentStirrerState>OffState</EndExperimentStirrerState>"));

        var parameters = Operation<ReleaseOperationJson>(experiment).Parameters.ShouldBeOfType<ReleaseParametersDefinedJson>();
        parameters.Temperature.Design.ShouldBeNull();
        ShouldBe(parameters.StirringSpeed.Design, 0, "min⁻¹");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_RecordVirtualVolume_RecordVirtualVolumeOperation()
    {
        var experiment = Convert("<RecordVirtualVolumeOperation><DesignValues /></RecordVirtualVolumeOperation>");

        Operation<RecordVirtualVolumeOperationJson>(experiment).ObservedVolume.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ResetIntegralQrRtc_ResetQrtcIntegralOperation()
    {
        var experiment = Convert($"""<ResetIntegralQrRtcOperation TrackingId="{OperationTrackingId}"><DesignValues /></ResetIntegralQrRtcOperation>""");

        Operation<ResetQrtcIntegralOperationJson>(experiment).TrackingId.ShouldBe(Guid.Parse(OperationTrackingId));
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("100%", CalibrationPowerLevelJson.RecommendedPower)]
    [InlineData("50%", CalibrationPowerLevelJson.FiftyPercentPower)]
    [InlineData("25%", CalibrationPowerLevelJson.TwentyFivePercentPower)]
    public async Task Convert_QuickCalDetermination_HfCalorimetryQuickWithPowerLevelAndWaitingTime(string powerLevel, CalibrationPowerLevelJson expectedPowerLevel)
    {
        var experiment = Convert(QuickCalorimetry(powerLevel));

        var parameters = Operation<HFCalorimetryDeterminationOperationJson>(experiment).Parameters.ShouldBeOfType<HFCalorimetryDeterminationParametersQuickJson>();
        parameters.PowerLevel.ShouldBe(expectedPowerLevel);
        ShouldBe(parameters.WaitingTime.Design, 15, "min");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("U", CalorimetryDeterminationSequenceJson.U)]
    [InlineData("cpr", CalorimetryDeterminationSequenceJson.Cpr)]
    [InlineData("U-cpr", CalorimetryDeterminationSequenceJson.UAndCpr)]
    [InlineData("cpr-U", CalorimetryDeterminationSequenceJson.CprAndU)]
    [InlineData("U-cpr-U", CalorimetryDeterminationSequenceJson.UAndCprAndU)]
    public async Task Convert_HfCalDetermination_HfCalorimetryStandardWithSequence(string method, CalorimetryDeterminationSequenceJson expectedSequence)
    {
        var experiment = Convert(HfCalorimetry("50%", method));

        var parameters = Operation<HFCalorimetryDeterminationOperationJson>(experiment).Parameters.ShouldBeOfType<HFCalorimetryDeterminationParametersStandardJson>();
        parameters.DeterminationSequence.ShouldBe(expectedSequence);
        parameters.PowerLevel.ShouldBe(CalibrationPowerLevelJson.FiftyPercentPower);
        ShouldBe(parameters.WaitingTime.Design, 15, "min");
        ShouldBe(parameters.DeltaTr.Design, 3, "K");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_CalorimetryPowerLevelsAndMethodsOfTheXmlSchema_ValidExperimentJson()
    {
        var operations = string.Concat(ImportSchemaEnumeration("CalibrationPowerLevelTypeEnumeration").SelectMany(powerLevel =>
            ImportSchemaEnumeration("UAndCprDeterminationMethodEnumeration").Select(method => HfCalorimetry(powerLevel, method))
                .Append(QuickCalorimetry(powerLevel))));

        var experiment = Convert(operations);

        Operations(experiment).Count.ShouldBe(18);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_RtCalDetermination_RtCalorimetryWithWaitingTimeAndDeltaTr()
    {
        var experiment = Convert(RtCalorimetry("K"));

        var parameters = Operation<RTCalorimetryDeterminationOperationJson>(experiment).Parameters.ShouldNotBeNull();
        ShouldBe(parameters.WaitingTime.Design, 15, "min");
        ShouldBe(parameters.DeltaTr.Design, 3, "K");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [MemberData(nameof(ManualOperations))]
    public async Task Convert_ManualOperationWithoutParameters_DynamicOperationOfTheTypeWithoutParameters(string elementName)
    {
        var experiment = Convert($"""<{elementName} TrackingId="{OperationTrackingId}">{ManualDesignValues}</{elementName}>""");

        var operation = Operation<DynamicOperationJson>(experiment);
        operation.TrackingId.ShouldBe(Guid.Parse(OperationTrackingId));
        operation.OperationType.ShouldNotBeNull().ToString().ShouldBe(elementName[..^"Operation".Length]);
        operation.Parameters.ShouldBeEmpty();
        operation.Equipment.ShouldBeNull();
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_FilterOperation_DynamicOperationWithTheParametersOfTheFile()
    {
        var experiment = Convert($"""
            <FilterOperation>
              <DesignValues>
                <RequiresUserInteraction>true</RequiresUserInteraction>
                <Temperature Value="68" Unit="°F" />
                <Recirculate>true</Recirculate>
                <WithVacuum>false</WithVacuum>
                <Pressure Value="200" Unit="mbar" />
                <FlowRate Value="3" Unit="L/h" />
                <CakeHeight Value="2" Unit="cm" />
                <Solid>Solid</Solid>
                <SolidContent TrackingId="{ChemicalTrackingId}" />
                <SolidAmount Value="12" Unit="g" />
                <Filtrate>Waste</Filtrate>
                <FiltrateContent TrackingId="{SubstanceTrackingId}" />
                <FiltrateAmount Value="80" Unit="ml" />
                <Diameter Value="10" Unit="cm" />
                <FilterAid TrackingId="{ChemicalTrackingId}" />
                <EndConditionDescription>Until dry</EndConditionDescription>
                <Duration Value="90" Unit="mins" />
              </DesignValues>
            </FilterOperation>
            """);

        var operation = Operation<DynamicOperationJson>(experiment);
        operation.OperationType.ShouldBe(OperationTypeJson.Filter);
        operation.Parameters.Select(parameter => parameter.InternalName).ShouldBe(
        [
            "Temperature", "Recirculate", "WithVacuum", "Pressure", "FlowRate", "CakeHeight", "Solid", "SolidContent",
            "Filtrate", "FiltrateContent", "Diameter", "FilterAid", "EndCondition", "Duration",
        ]);
        ShouldBe(UnitValue(operation, "Temperature"), 20, "°C");
        Parameter<DynamicBooleanParameterJson>(operation, "Recirculate").Value.ShouldBe(true);
        Parameter<DynamicBooleanParameterJson>(operation, "WithVacuum").Value.ShouldBe(false);
        ShouldBe(UnitValue(operation, "Pressure"), 200, "mbar");
        ShouldBe(UnitValue(operation, "FlowRate"), 3, "L/h");
        ShouldBe(UnitValue(operation, "CakeHeight"), 2, "cm");
        Parameter<DynamicStringParameterJson>(operation, "Solid").StringValue.ShouldBe("Solid");
        Parameter<DynamicStringParameterJson>(operation, "Filtrate").StringValue.ShouldBe("Waste");
        ShouldBe(UnitValue(operation, "Diameter"), 10, "cm");
        Parameter<DynamicStringParameterJson>(operation, "EndCondition").StringValue.ShouldBe("Until dry");
        ShouldBe(UnitValue(operation, "Duration"), 90, "min");

        var solid = Parameter<DynamicMaterialReferenceParameterJson>(operation, "SolidContent");
        solid.MaterialPortionUsage.ShouldBe(MaterialPortionUsageJson.Output);
        solid.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(experiment.Materials[0].Quantity.Design, 12, "g");
        var filtrate = Parameter<DynamicMaterialReferenceParameterJson>(operation, "FiltrateContent");
        filtrate.MaterialPortionUsage.ShouldBe(MaterialPortionUsageJson.Output);
        filtrate.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(SubstanceTrackingId));
        ShouldBe(experiment.Materials[1].Quantity.Design, 80, "mL");
        var filterAid = Parameter<DynamicMaterialReferenceParameterJson>(operation, "FilterAid");
        filterAid.MaterialPortionUsage.ShouldBe(MaterialPortionUsageJson.Input);
        filterAid.Material.ShouldNotBeNull().TrackingId.ShouldBe(experiment.Materials[2].TrackingId);
        ShouldBe(experiment.Materials[2].Quantity.Design, 2, "mL");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("CentrifugeOperation", "Solid", "SolidAmount", MaterialPortionUsageJson.Output)]
    [InlineData("CentrifugeOperation", "Filtrate", "FiltrateAmount", MaterialPortionUsageJson.Output)]
    [InlineData("ConcentrateOperation", "Chemical", "Amount", MaterialPortionUsageJson.Output)]
    [InlineData("DischargeOperation", "Chemical", "Amount", MaterialPortionUsageJson.Output)]
    [InlineData("DryOperation", "WetContent", "WetAmount", MaterialPortionUsageJson.Input)]
    [InlineData("DryOperation", "DryContent", "DryAmount", MaterialPortionUsageJson.Output)]
    [InlineData("FilterOperation", "SolidContent", "SolidAmount", MaterialPortionUsageJson.Output)]
    [InlineData("FilterOperation", "FiltrateContent", "FiltrateAmount", MaterialPortionUsageJson.Output)]
    [InlineData("RinseOperation", "Chemical", "Amount", MaterialPortionUsageJson.Input)]
    [InlineData("SeparateOperation", "UpperLayerContent", "UpperLayerAmount", MaterialPortionUsageJson.Output)]
    [InlineData("SeparateOperation", "IntermediateLayerContent", "IntermediateLayerAmount", MaterialPortionUsageJson.Output)]
    [InlineData("SeparateOperation", "LowerLayerContent", "LowerLayerAmount", MaterialPortionUsageJson.Output)]
    [InlineData("WashOperation", "WashSolvent", "WashSolventAmount", MaterialPortionUsageJson.Input)]
    [InlineData("WashOperation", "Filtrate", "FiltrateAmount", MaterialPortionUsageJson.Output)]
    public async Task Convert_ManualOperationWithChemicalAndAmount_MaterialReferenceWithUsageAndQuantityOfTheMaterial(
        string elementName, string chemicalName, string amountName, MaterialPortionUsageJson expectedUsage)
    {
        var experiment = Convert($"""
            <{elementName}>
              <DesignValues>
                <RequiresUserInteraction>false</RequiresUserInteraction>
                <{chemicalName} TrackingId="{ChemicalTrackingId}" />
                <{amountName} Value="7" Unit="g" />
              </DesignValues>
            </{elementName}>
            """);

        var parameter = Operation<DynamicOperationJson>(experiment).Parameters.ShouldHaveSingleItem().ShouldBeOfType<DynamicMaterialReferenceParameterJson>();
        parameter.InternalName.ShouldBe(chemicalName);
        parameter.MaterialPortionUsage.ShouldBe(expectedUsage);
        parameter.Material.ShouldNotBeNull().TrackingId.ShouldBe(Guid.Parse(ChemicalTrackingId));
        ShouldBe(experiment.Materials[0].Quantity.Design, 7, "g");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ManualOperationWithChemicalThatIsNotInTheFile_NoMaterialReference()
    {
        var experiment = Convert($"""<DischargeOperation><DesignValues><RequiresUserInteraction>false</RequiresUserInteraction><Chemical TrackingId="{UnknownTrackingId}" /></DesignValues></DischargeOperation>""");

        Operation<DynamicOperationJson>(experiment).Parameters.ShouldBeEmpty();
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("RecirculateOperation", "Cycles", 4)]
    [InlineData("RinseOperation", "NumberOfRinses", 3)]
    [InlineData("HydrocycloneOperation", "TheoreticalTurnover", 12.5)]
    [InlineData("WetMillOperation", "TheoreticalTurnover", 12.5)]
    public async Task Convert_ManualOperationWithNumber_UnitValueParameterWithoutUnit(string elementName, string parameterName, double value)
    {
        var experiment = Convert($"<{elementName}><DesignValues><RequiresUserInteraction>false</RequiresUserInteraction><{parameterName}>{value.ToString(System.Globalization.CultureInfo.InvariantCulture)}</{parameterName}></DesignValues></{elementName}>");

        var operation = Operation<DynamicOperationJson>(experiment);
        ShouldBe(UnitValue(operation, parameterName), value, string.Empty);
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_MillOperation_DynamicOperationWithUnitsOfTheExperimentJsonOrTheFile()
    {
        var experiment = Convert("""
            <MillOperation>
              <DesignValues>
                <RequiresUserInteraction>false</RequiresUserInteraction>
                <MillSetup>Pin mill</MillSetup>
                <Speed Value="50" Unit="Hz" />
                <GasFlowRateInjector Value="2" Unit="bar" />
                <SolidFeedRate Value="4" Unit="kg/h" />
                <VibrationFrequency Value="2" Unit="kHz" />
                <Torque Value="5" Unit="Nm" />
                <Temperature Value="293.15" Unit="K" />
                <Duration Value="2" Unit="hours" />
              </DesignValues>
            </MillOperation>
            """);

        var operation = Operation<DynamicOperationJson>(experiment);
        Parameter<DynamicStringParameterJson>(operation, "MillSetup").StringValue.ShouldBe("Pin mill");
        ShouldBe(UnitValue(operation, "Speed"), 3000, "min⁻¹");
        ShouldBe(UnitValue(operation, "GasFlowRateInjector"), 2, "bar");
        ShouldBe(UnitValue(operation, "SolidFeedRate"), 4, "kg/h");
        ShouldBe(UnitValue(operation, "VibrationFrequency"), 2, "kHz");
        ShouldBe(UnitValue(operation, "Torque"), 5, "N*m");
        ShouldBe(UnitValue(operation, "Temperature"), 20, "°C");
        ShouldBe(UnitValue(operation, "Duration"), 2, "h");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_ChromatographyOperation_DynamicOperationWithAmountAndVolumeInUnitsOfTheExperimentJson()
    {
        var experiment = Convert("""
            <ChromatographyOperation>
              <DesignValues>
                <RequiresUserInteraction>false</RequiresUserInteraction>
                <ColumnSize>4.6 x 150 mm</ColumnSize>
                <ColumnType>Prepacked</ColumnType>
                <StationaryPhaseAmount Value="2" Unit="ug" />
                <ColumnVolumes Value="3" Unit="cm3" />
              </DesignValues>
            </ChromatographyOperation>
            """);

        var operation = Operation<DynamicOperationJson>(experiment);
        Parameter<DynamicStringParameterJson>(operation, "ColumnSize").StringValue.ShouldBe("4.6 x 150 mm");
        Parameter<DynamicStringParameterJson>(operation, "ColumnType").StringValue.ShouldBe("Prepacked");
        ShouldBe(UnitValue(operation, "StationaryPhaseAmount"), 2, "μg");
        ShouldBe(UnitValue(operation, "ColumnVolumes"), 3, "mL");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("<ManualCompletion>true</ManualCompletion>")]
    [InlineData("""<Duration Value="20" Unit="min" />""")]
    public async Task Convert_SettleOperation_DynamicSettleOperationWithTheParametersOfTheFile(string completion)
    {
        var experiment = Convert($"<SettleOperation><DesignValues>{completion}<EndConditionDescription>Until two layers</EndConditionDescription></DesignValues></SettleOperation>");

        var operation = Operation<DynamicOperationJson>(experiment);
        operation.OperationType.ShouldBe(OperationTypeJson.Settle);
        operation.Parameters.Count.ShouldBe(2);
        Parameter<DynamicStringParameterJson>(operation, "EndCondition").StringValue.ShouldBe("Until two layers");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("ms", 2000, "s", 2)]
    [InlineData("sec", 2, "s", 2)]
    [InlineData("secs", 2, "s", 2)]
    [InlineData("mins", 2, "min", 2)]
    [InlineData("hour", 2, "h", 2)]
    [InlineData("hours", 2, "h", 2)]
    [InlineData("day", 2, "h", 48)]
    [InlineData("days", 2, "h", 48)]
    [InlineData("d", 2, "h", 48)]
    [InlineData("week", 2, "h", 336)]
    [InlineData("weeks", 2, "h", 336)]
    [InlineData("wk", 2, "h", 336)]
    public async Task Convert_TimeUnit_EquivalentJsonUnit(string unit, double value, string expectedUnit, double expectedValue)
    {
        var experiment = Convert($"""<WaitOperation><DesignValues><DurationParameterSet><Duration Value="{Format(value)}" Unit="{unit}" /></DurationParameterSet></DesignValues></WaitOperation>""");

        ShouldBe(Operation<WaitOperationJson>(experiment).Parameters.ShouldBeOfType<WaitParametersByDuration>().Duration.Design, expectedValue, expectedUnit);
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("rpm", 120, 120)]
    [InlineData("Hz", 2, 120)]
    [InlineData("1/h", 7200, 120)]
    [InlineData("rad/s", 4 * Math.PI, 120)]
    public async Task Convert_RotationSpeedUnit_RevolutionsPerMinute(string unit, double value, double expectedValue)
    {
        var experiment = Convert($"""<StirOperation><DesignValues><Duration Value="5" Unit="min" /><EndValue Value="{Format(value)}" Unit="{unit}" /></DesignValues></StirOperation>""");

        ShouldBe(Operation<AgitateOperationJson>(experiment).Parameters.ShouldBeOfType<StirParametersJson>().Speed.Design, expectedValue, "min⁻¹");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("C", 100, 100)]
    [InlineData("°C", -40, -40)]
    [InlineData("F", 212, 100)]
    [InlineData("°F", -40, -40)]
    [InlineData("K", 373.15, 100)]
    public async Task Convert_TemperatureUnit_DegreesCelsius(string unit, double value, double expectedValue)
    {
        var experiment = Convert(HeatCool($"""<RampByDurationParameterSet><EndValue Value="{Format(value)}" Unit="{unit}" /><AsFastAsPossible>true</AsFastAsPossible></RampByDurationParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersRampByDurationJson>();
        ShouldBe(parameters.Temperature.Design, expectedValue, "°C");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("K/s", 2, "K/s", 2)]
    [InlineData("K/sec", 2, "K/s", 2)]
    [InlineData("K/min", 2, "K/min", 2)]
    [InlineData("K/h", 120, "K/min", 2)]
    [InlineData("K/hour", 120, "K/min", 2)]
    public async Task Convert_TemperatureRateUnit_EquivalentJsonUnit(string unit, double value, string expectedUnit, double expectedValue)
    {
        var experiment = Convert(HeatCool($"""<RampByRateParameterSet><EndValue Value="50" Unit="°C" /><Rate Value="{Format(value)}" Unit="{unit}" /></RampByRateParameterSet>"""));

        var parameters = Operation<TemperatureControlOperationJson>(experiment).Parameters.ShouldBeOfType<TemperatureControlParametersRampByRateJson>();
        ShouldBe(parameters.Rate.Design, expectedValue, expectedUnit);
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("K", 5, 5)]
    [InlineData("°C", 5, 5)]
    [InlineData("°F", 9, 5)]
    public async Task Convert_TemperatureDifferenceUnit_Kelvin(string unit, double value, double expectedValue)
    {
        var experiment = Convert($"""<RTCalDeterminationOperation><DesignValues><Duration Value="15" Unit="min" /><DeltaTr Value="{Format(value)}" Unit="{unit}" /></DesignValues></RTCalDeterminationOperation>""");

        ShouldBe(Operation<RTCalorimetryDeterminationOperationJson>(experiment).Parameters.ShouldNotBeNull().DeltaTr.Design, expectedValue, "K");
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("cm3/s", 2, "mL/min", 120)]
    [InlineData("m3/s", 2, "L/min", 120000)]
    [InlineData("ml/s", 2, "mL/min", 120)]
    [InlineData("ml/sec", 2, "mL/min", 120)]
    [InlineData("ml/min", 2, "mL/min", 2)]
    [InlineData("mL/min", 2, "mL/min", 2)]
    [InlineData("ml/hour", 120, "mL/min", 2)]
    [InlineData("ml/h", 120, "mL/min", 2)]
    [InlineData("L/s", 2, "L/min", 120)]
    [InlineData("l/s", 2, "L/min", 120)]
    [InlineData("L/min", 2, "L/min", 2)]
    [InlineData("l/min", 2, "L/min", 2)]
    [InlineData("L/h", 120, "L/min", 2)]
    [InlineData("l/h", 120, "L/min", 2)]
    [InlineData("L/d", 2880, "L/min", 2)]
    [InlineData("l/d", 2880, "L/min", 2)]
    [InlineData("m3/h", 6, "L/min", 100)]
    [InlineData("g/s", 2, "g/min", 120)]
    [InlineData("g/sec", 2, "g/min", 120)]
    [InlineData("g/min", 2, "g/min", 2)]
    [InlineData("g/d", 2880, "g/min", 2)]
    [InlineData("kg/s", 2, "kg/min", 120)]
    [InlineData("kg/h", 120, "kg/min", 2)]
    [InlineData("kg/d", 2880, "kg/min", 2)]
    public async Task Convert_AmountRateUnit_EquivalentJsonUnit(string unit, double value, string expectedUnit, double expectedValue)
    {
        var experiment = Convert(DoseAtRate($"""<ManualParameterSet><Rate Value="{Format(value)}" Unit="{unit}" /></ManualParameterSet>"""));

        ShouldBe(Operation<ChargeOperationJson>(experiment).Parameters.ShouldBeOfType<ChargeByRateParametersJson>().Rate.Design, expectedValue, expectedUnit);
        await ShouldBeValid(experiment);
    }

    [Theory]
    [InlineData("pH/s", 2, 120)]
    [InlineData("pH/sec", 2, 120)]
    [InlineData("pH/min", 2, 2)]
    [InlineData("pH/hour", 120, 2)]
    [InlineData("pH/h", 120, 2)]
    public async Task Convert_PhRateUnit_PhPerMinute(string unit, double value, double expectedValue)
    {
        var experiment = Convert($"""<ControlPHOperation><DesignValues><RampByRateParameterSet PHEndValue="7"><Rate Value="{Format(value)}" Unit="{unit}" /></RampByRateParameterSet></DesignValues></ControlPHOperation>""");

        ShouldBe(Operation<ControlPhOperationJson>(experiment).Parameters.ShouldBeOfType<ControlPhParametersRampByRateJson>().Rate.Design, expectedValue, "pH/min");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_OperationsWithEveryUnitOfTheXmlSchema_ValidExperimentJson()
    {
        var operations = string.Concat(
            ImportSchemaEnumeration("TimeUnitEnumeration").Select(unit =>
                $"""<WaitOperation><DesignValues><DurationParameterSet><Duration Value="1" Unit="{unit}" /></DurationParameterSet></DesignValues></WaitOperation>""")
            .Concat(ImportSchemaEnumeration("RotationSpeedUnitEnumeration").Select(unit =>
                $"""<StirOperation><DesignValues><Duration Value="1" Unit="min" /><EndValue Value="1" Unit="{unit}" /></DesignValues></StirOperation>"""))
            .Concat(ImportSchemaEnumeration("TemperatureUnitEnumeration").Select(unit =>
                HeatCool($"""<RampByDurationParameterSet><EndValue Value="1" Unit="{unit}" /><AsFastAsPossible>true</AsFastAsPossible></RampByDurationParameterSet>""")))
            .Concat(ImportSchemaEnumeration("TemperatureRateUnitEnumeration").Select(unit =>
                HeatCool($"""<RampByRateParameterSet><EndValue Value="1" Unit="°C" /><Rate Value="1" Unit="{unit}" /></RampByRateParameterSet>""")))
            .Concat(ImportSchemaEnumeration("TemperatureDifferenceUnitEnumeration").Select(RtCalorimetry))
            .Concat(ImportSchemaEnumeration("AmountRateUnitEnumeration").Select(unit =>
                DoseAtRate($"""<ManualParameterSet><Rate Value="1" Unit="{unit}" /></ManualParameterSet>""")))
            .Concat(ImportSchemaEnumeration("AmountUnitEnumeration").Select(unit =>
                AddAtOnce($"""<Amount Value="1" Unit="{unit}" />""")))
            .Concat(ImportSchemaEnumeration("PHRateUnitEnumeration").Select(unit =>
                $"""<ControlPHOperation><DesignValues><RampByRateParameterSet PHEndValue="7"><MaxPHDosingAmount Value="1" Unit="ml" /><Rate Value="1" Unit="{unit}" /></RampByRateParameterSet></DesignValues></ControlPHOperation>""")));

        var experiment = Convert(operations);

        experiment.Materials.ShouldAllBe(material => material.Quantity.Design != null || material.Name == "ID 001");
        await ShouldBeValid(experiment);
    }

    [Fact]
    public async Task Convert_EveryOperationOfTheXmlSchema_ValidExperimentJsonWithoutPauseAndOperatorMessage()
    {
        EveryOperation.Keys.ShouldBe(ImportSchemaOperations(), ignoreOrder: true);

        var experiment = Convert(string.Concat(EveryOperation.Values));

        Operations(experiment).Count.ShouldBe(EveryOperation.Count - 2);
        await ShouldBeValid(experiment);
    }

    public static TheoryData<string> ManualOperations() =>
        [.. EveryOperation.Where(operation => operation.Value.Contains(ManualDesignValues)).Select(operation => operation.Key)];

    public static TheoryData<string> ComparisonOperators() => [.. ImportSchemaEnumeration("ComparisonOperatorEnumeration")];

    public static TheoryData<string> ThermostatStates() => [.. ImportSchemaEnumeration("EndExperimentThermostatStateEnumeration")];

    private static string HeatCool(string parameterSet) =>
        $"<HeatCoolOperation><DesignValues>{parameterSet}</DesignValues></HeatCoolOperation>";

    private static string DistillOrReflux(string elementName, string parameterSet) =>
        $"<{elementName}><DesignValues>{parameterSet}</DesignValues></{elementName}>";

    private static string AddAtOnce(string amount = "", string chemicalTrackingId = ChemicalTrackingId) =>
        $"""<AddAtOnceOperation><DesignValues><RequiresUserInteraction>true</RequiresUserInteraction><Chemical TrackingId="{chemicalTrackingId}" />{amount}</DesignValues></AddAtOnceOperation>""";

    private static string DoseAtRate(string parameterSet) =>
        $"""<DoseAtRateOperation><DesignValues><RequiresUserInteraction>false</RequiresUserInteraction><Chemical TrackingId="{ChemicalTrackingId}" />{parameterSet}</DesignValues></DoseAtRateOperation>""";

    private static string TakeSample(string parameterSet) =>
        $"<TakeSampleOperation><DesignValues>{parameterSet}</DesignValues></TakeSampleOperation>";

    private static string WaitUntil(string endCondition) =>
        $"<WaitOperation><DesignValues><UntilConditionParameterSet>{endCondition}</UntilConditionParameterSet></DesignValues></WaitOperation>";

    private static string EndExperiment(string endConditions) =>
        $"<EndExperimentOperation><DesignValues><EndConditions>{endConditions}</EndConditions></DesignValues></EndExperimentOperation>";

    private static string QuickCalorimetry(string powerLevel) =>
        $"""<QuickCalDeterminationOperation><DesignValues CalibrationPowerLevel="{powerLevel}"><Duration Value="15" Unit="min" /></DesignValues></QuickCalDeterminationOperation>""";

    private static string HfCalorimetry(string powerLevel, string method) =>
        $"""<HfCalDeterminationOperation><DesignValues CalibrationPowerLevel="{powerLevel}" UAndCprDeterminationMethod="{method}"><Duration Value="15" Unit="min" /><DeltaTr Value="3" Unit="K" /></DesignValues></HfCalDeterminationOperation>""";

    private static string RtCalorimetry(string deltaTrUnit) =>
        $"""<RTCalDeterminationOperation><DesignValues><Duration Value="15" Unit="min" /><DeltaTr Value="3" Unit="{deltaTrUnit}" /></DesignValues></RTCalDeterminationOperation>""";

    private static string Format(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    private ExperimentJson Convert(string operations) => ConvertStages(StageWithOperations(operations));

    private ExperimentJson ConvertStages(string stages)
    {
        using var stream = ToStream(Create(stages: stages));
        _validator.Validate(stream, out var document).ShouldBeEmpty();
        return _converter.Convert(document.ShouldNotBeNull());
    }

    private static IList<OperationJson> Operations(ExperimentJson experiment) =>
        experiment.Process.Stages.ShouldHaveSingleItem().OperationGroups.ShouldHaveSingleItem().OperationSequences.ShouldHaveSingleItem().Operations;

    private static T Operation<T>(ExperimentJson experiment)
        where T : OperationJson =>
        Operations(experiment).ShouldHaveSingleItem().ShouldBeOfType<T>();

    private static T Parameter<T>(DynamicOperationJson operation, string name)
        where T : DynamicParameterJson =>
        operation.Parameters.Single(parameter => parameter.InternalName == name).ShouldBeOfType<T>();

    private static UnitValueJson? UnitValue(DynamicOperationJson operation, string name) =>
        Parameter<DynamicUnitValueParameterJson>(operation, name).Design;

    private static void ShouldBe(UnitValueJson? unitValue, double value, string unit)
    {
        var actual = unitValue.ShouldNotBeNull();
        actual.Value.ShouldBe(value, 1e-9);
        actual.Unit.ShouldBe(unit);
    }
}
