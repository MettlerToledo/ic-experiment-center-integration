// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Converts the operations of an operation sequence to the operations of the experiment JSON.
/// </summary>
internal sealed partial class PlannedOperationJsonConverter
{
    private static readonly Dictionary<string, CalibrationPowerLevelJson> CalibrationPowerLevels = new(StringComparer.Ordinal)
    {
        ["100%"] = CalibrationPowerLevelJson.RecommendedPower,
        ["50%"] = CalibrationPowerLevelJson.FiftyPercentPower,
        ["25%"] = CalibrationPowerLevelJson.TwentyFivePercentPower,
    };

    private static readonly Dictionary<string, CalorimetryDeterminationSequenceJson> DeterminationSequences = new(StringComparer.Ordinal)
    {
        ["U"] = CalorimetryDeterminationSequenceJson.U,
        ["cpr"] = CalorimetryDeterminationSequenceJson.Cpr,
        ["U-cpr"] = CalorimetryDeterminationSequenceJson.UAndCpr,
        ["cpr-U"] = CalorimetryDeterminationSequenceJson.CprAndU,
        ["U-cpr-U"] = CalorimetryDeterminationSequenceJson.UAndCprAndU,
    };

    private readonly PlannedMaterials _materials;

    public PlannedOperationJsonConverter(PlannedMaterials materials)
    {
        _materials = materials;
    }

    /// <summary>
    /// Converts the operation.
    /// </summary>
    public OperationJson? Convert(XElement operation)
    {
        var designValues = operation.Element("DesignValues") ??
            throw new ArgumentException("The operation has no design values.", nameof(operation));

        OperationJson? operationJson = operation.Name.LocalName switch
        {
            "StirOperation" => ToAgitate(designValues),
            "HeatCoolOperation" => ToTemperatureControl(designValues),
            "DistillOperation" or "RefluxOperation" => ToDistillOrReflux(designValues),
            "AddAtOnceOperation" => ToAddAtOnce(designValues),
            "DoseAtRateOperation" => ToDoseAtRate(designValues),
            "TakeSampleOperation" => ToSample(designValues),
            "ControlPHOperation" => ToControlPh(designValues),
            "WaitOperation" => ToWait(designValues),
            "EndExperimentOperation" => ToRelease(designValues),
            "RecordVirtualVolumeOperation" => new RecordVirtualVolumeOperationJson(),
            "ResetIntegralQrRtcOperation" => new ResetQrtcIntegralOperationJson(),
            "QuickCalDeterminationOperation" => ToQuickCalorimetry(designValues),
            "HfCalDeterminationOperation" => ToHfCalorimetry(designValues),
            "RTCalDeterminationOperation" => ToRtCalorimetry(designValues),
            var elementName => ToManualOperation(elementName, designValues),
        };

        if (operationJson is not null)
        {
            operationJson.TrackingId = PlannedExperimentJsonConverter.GetTrackingId(operation);
        }

        return operationJson;
    }

    private static AgitateOperationJson ToAgitate(XElement designValues) => new()
    {
        Parameters = new StirParametersJson
        {
            Speed = { Design = JsonUnits.ToUnitValue(designValues.Element("EndValue"), JsonUnits.RotationSpeedUnits) },
            Duration = { Design = ToDuration(designValues) },
        },
    };

    /// <summary>
    /// Converts the heat or cool operation, a ramp by duration without duration is as fast as possible.
    /// </summary>
    private static TemperatureControlOperationJson ToTemperatureControl(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        TemperatureControlParametersJson? parameters = parameterSet.Name.LocalName switch
        {
            "RampByDurationParameterSet" => new TemperatureControlParametersRampByDurationJson
            {
                TemperatureControlMode = ToTemperatureControlMode(parameterSet),
                Temperature = { Design = ToTemperature(parameterSet, "EndValue") },
                Duration = { Design = ToDuration(parameterSet) },
            },
            "RampByRateParameterSet" => new TemperatureControlParametersRampByRateJson
            {
                TemperatureControlMode = ToTemperatureControlMode(parameterSet),
                Temperature = { Design = ToTemperature(parameterSet, "EndValue") },
                Rate = { Design = JsonUnits.ToUnitValue(parameterSet.Element("Rate"), JsonUnits.TemperatureRateUnits) },
            },
            "NonlinearTrRampParameterSet" => new TemperatureControlParametersNonLinearJson
            {
                TemperatureControlMode = ToTemperatureControlMode(parameterSet),
                Temperature = { Design = ToTemperature(parameterSet, "EndValue") },
                Duration = { Design = ToDuration(parameterSet) },
                Exponent = (double)GetElement(parameterSet, "Exponent"),
            },
            "SetPointControlledByExpressionParameterSet" => new TemperatureControlParametersByExpressionJson
            {
                TemperatureControlMode = ToTemperatureControlMode(parameterSet),
                TemperatureExpression = GetElement(parameterSet, "SetPointExpression").Value,
                MinimumTemperature = { Design = ToTemperature(parameterSet, "AllowedTemperatureMin") },
                MaximumTemperature = { Design = ToTemperature(parameterSet, "AllowedTemperatureMax") },
                EndConditionExpression = ToCondition(parameterSet.Element("EndCondition")),
            },
            _ => null,
        };

        return new TemperatureControlOperationJson { Parameters = parameters };
    }

    /// <summary>
    /// Converts the distill or reflux operation.
    /// </summary>
    private static TemperatureControlOperationJson ToDistillOrReflux(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        return new TemperatureControlOperationJson
        {
            Parameters = new TemperatureControlParametersDeltaJson
            {
                EndJacketTemperature = { Design = ToTemperature(parameterSet, "EndValue") },
                TjTrDelta = { Design = JsonUnits.ToUnitValue(parameterSet.Element("Tj-Tr"), JsonUnits.TemperatureDifferenceUnits) },
            },
        };
    }

    /// <summary>
    /// Reads the temperature control mode.
    /// </summary>
    private static TemperatureControlModesJson ToTemperatureControlMode(XElement parameterSet) =>
        parameterSet.Attribute("TemperatureControlMode")?.Value == "Tj"
            ? TemperatureControlModesJson.Jacket
            : TemperatureControlModesJson.Reactor;

    /// <summary>
    /// Converts the add at once operation to a charge without duration.
    /// </summary>
    private ChargeOperationJson ToAddAtOnce(XElement designValues) => new()
    {
        Parameters = new ChargeByDurationParametersJson(),
        Material = _materials.Use(designValues.Element("Chemical"), ToAmount(designValues, "Amount")),
    };

    private ChargeOperationJson ToDoseAtRate(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        ChargeParametersJson parameters = parameterSet.Element("Rate") is { } rate
            ? new ChargeByRateParametersJson { Rate = { Design = JsonUnits.ToUnitValue(rate, JsonUnits.AmountRateUnits) } }
            : new ChargeByDurationParametersJson { Duration = { Design = ToDuration(parameterSet) } };

        return new ChargeOperationJson
        {
            Parameters = parameters,
            Material = _materials.Use(designValues.Element("Chemical"), ToAmount(parameterSet, "Amount")),
        };
    }

    private static SampleOperationJson ToSample(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        SampleParametersJson? parameters = parameterSet.Name.LocalName switch
        {
            "ManualParameterSet" => new SingleSampleParametersJson(),
            "AutomaticParameterSet" => new SingleSampleParametersJson
            {
                DilutionFactor = { Design = ToNumber(parameterSet.Element("DilutionFactor")) },
            },
            "StartSequenceParameterSet" => new SequenceSampleParametersJson(),
            _ => null,
        };

        return new SampleOperationJson { Parameters = parameters };
    }

    private ControlPhOperationJson ToControlPh(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        ControlPhParametersJson? parameters = parameterSet.Name.LocalName switch
        {
            "RampByRateParameterSet" => AddPhDosing(
                new ControlPhParametersRampByRateJson
                {
                    Ph = { Design = ToPh(parameterSet.Attribute("PHEndValue")) },
                    Rate = { Design = JsonUnits.ToUnitValue(parameterSet.Element("Rate"), JsonUnits.PhRateUnits) },
                },
                parameterSet),
            "HoldActualValueParameterSet" => AddPhDosing(new ControlPhParametersHoldActualJson(), parameterSet),
            "SwitchOffParameterSet" => new ControlPhParametersSwitchOffJson(),
            _ => null,
        };

        return new ControlPhOperationJson { Parameters = parameters };
    }

    private ControlPhParametersActiveJson AddPhDosing(ControlPhParametersActiveJson parameters, XElement parameterSet)
    {
        parameters.DosingType = parameterSet.Attribute("PHDosingType")?.Value == "Base" ? PhDosingTypeJson.Base : PhDosingTypeJson.Acid;
        parameters.Material = _materials.Use(parameterSet.Element("Chemical"));
        parameters.MixingTime.Design = JsonUnits.ToUnitValue(parameterSet.Element("MixingTime"), JsonUnits.TimeUnits);
        parameters.MinPhDeviation.Design = ToPh(parameterSet.Attribute("MinPHDeviation"));
        parameters.PhStabilityRate.Design = JsonUnits.ToUnitValue(parameterSet.Element("PHStabilityCriterium"), JsonUnits.PhRateUnits);
        parameters.MaxChargedQuantity.Design = ToAmount(parameterSet, "MaxPHDosingAmount");
        return parameters;
    }

    private static WaitOperationJson ToWait(XElement designValues)
    {
        var parameterSet = GetParameterSet(designValues);
        WaitParametersJson? parameters = parameterSet.Name.LocalName switch
        {
            "DurationParameterSet" => new WaitParametersByDuration { Duration = { Design = ToDuration(parameterSet) } },
            "UntilConditionParameterSet" => new WaitParametersByExpressionJson { Expression = ToCondition(parameterSet.Element("EndCondition")) },
            "ManualCompletionParameterSet" => new WaitParametersByEndCondition { EndCondition = designValues.Element("EndConditionDescription")?.Value },
            _ => null,
        };

        return new WaitOperationJson { Parameters = parameters };
    }

    /// <summary>
    /// Converts the release operation. As iControl does, a stirrer that is switched off gets the speed 0.
    /// A thermostat is switched off or set to the safe state.
    /// </summary>
    private static ReleaseOperationJson ToRelease(XElement designValues)
    {
        if (designValues.Element("EndConditions") is not { } endConditions)
        {
            return new ReleaseOperationJson { Parameters = new ReleaseParametersCurrentJson() };
        }

        return new ReleaseOperationJson
        {
            Parameters = new ReleaseParametersDefinedJson
            {
                Temperature = { Design = ToTemperature(endConditions, "UserDefinedTjSet") },
                StirringSpeed =
                {
                    Design = JsonUnits.ToUnitValue(endConditions.Element("UserDefinedRSet"), JsonUnits.RotationSpeedUnits) ??
                        new UnitValueJson { Value = 0, Unit = JsonUnits.RotationSpeedUnit },
                },
            },
        };
    }

    private static HFCalorimetryDeterminationOperationJson ToQuickCalorimetry(XElement designValues) => new()
    {
        Parameters = new HFCalorimetryDeterminationParametersQuickJson
        {
            PowerLevel = ToCalibrationPowerLevel(designValues),
            WaitingTime = { Design = ToDuration(designValues) },
        },
    };

    private static HFCalorimetryDeterminationOperationJson ToHfCalorimetry(XElement designValues) => new()
    {
        Parameters = new HFCalorimetryDeterminationParametersStandardJson
        {
            DeterminationSequence = DeterminationSequences[GetAttribute(designValues, "UAndCprDeterminationMethod")],
            PowerLevel = ToCalibrationPowerLevel(designValues),
            WaitingTime = { Design = ToDuration(designValues) },
            DeltaTr = { Design = ToDeltaTr(designValues) },
        },
    };

    private static RTCalorimetryDeterminationOperationJson ToRtCalorimetry(XElement designValues) => new()
    {
        Parameters = new RTCalorimetryDeterminationParametersJson
        {
            WaitingTime = { Design = ToDuration(designValues) },
            DeltaTr = { Design = ToDeltaTr(designValues) },
        },
    };

    private static CalibrationPowerLevelJson ToCalibrationPowerLevel(XElement designValues) =>
        CalibrationPowerLevels[GetAttribute(designValues, "CalibrationPowerLevel")];

    private static string? ToCondition(XElement? endCondition)
    {
        if (endCondition?.Element("Condition1") is not { } condition1)
        {
            return null;
        }

        if (endCondition.Element("Condition2") is not { } condition2)
        {
            return ToComparison(condition1);
        }

        var booleanOperator = endCondition.Attribute("ConditionsBooleanOperator")?.Value == "Or" ? "|" : "&";
        return $"({ToComparison(condition1)}) {booleanOperator} ({ToComparison(condition2)})";
    }

    private static string ToComparison(XElement condition) =>
        $"{GetAttribute(condition, "TrendExpression")} {GetAttribute(condition, "ComparisonOperator")} {GetAttribute(condition, "ValueExpression")}";

    private static XElement GetParameterSet(XElement designValues) =>
        designValues.Elements().First(element => element.Name.LocalName.EndsWith("ParameterSet", StringComparison.Ordinal));

    private static XElement GetElement(XElement parent, string name) =>
        parent.Element(name) ?? throw new ArgumentException($"The element {parent.Name.LocalName} has no {name}.", nameof(parent));

    private static string GetAttribute(XElement element, string name) =>
        element.Attribute(name)?.Value ?? string.Empty;

    private static UnitValueJson? ToDuration(XElement parent) =>
        JsonUnits.ToUnitValue(parent.Element("Duration"), JsonUnits.TimeUnits);

    private static UnitValueJson? ToTemperature(XElement parent, string name) =>
        JsonUnits.ToUnitValue(parent.Element(name), JsonUnits.TemperatureUnits);

    private static UnitValueJson? ToDeltaTr(XElement parent) =>
        JsonUnits.ToUnitValue(parent.Element("DeltaTr"), JsonUnits.TemperatureDifferenceUnits);

    private static UnitValueJson? ToAmount(XElement parent, string name) =>
        JsonUnits.ToUnitValue(parent.Element(name), JsonUnits.ChemicalAmountUnits);

    private static UnitValueJson? ToPh(XAttribute? value) =>
        (double?)value is { } ph ? new UnitValueJson { Value = ph, Unit = JsonUnits.PhUnit } : null;

    private static UnitValueJson? ToNumber(XElement? value) =>
        (double?)value is { } number ? new UnitValueJson { Value = number, Unit = string.Empty } : null;
}
