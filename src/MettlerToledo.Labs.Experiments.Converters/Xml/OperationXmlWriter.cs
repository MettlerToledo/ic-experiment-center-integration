// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Xml;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Samples;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Writes the operations of an operation sequence
/// with the actual values of the operation and the duration as observed by the system.
/// </summary>
internal static partial class OperationXmlWriter
{
    private const string OffState = "OffState";

    private static readonly Dictionary<CalibrationPowerLevelJson, string> CalibrationPowerLevels = new()
    {
        [CalibrationPowerLevelJson.RecommendedPower] = "100%",
        [CalibrationPowerLevelJson.FiftyPercentPower] = "50%",
        [CalibrationPowerLevelJson.TwentyFivePercentPower] = "25%",
    };

    private static readonly Dictionary<CalorimetryDeterminationSequenceJson, string> DeterminationMethods = new()
    {
        [CalorimetryDeterminationSequenceJson.U] = "U",
        [CalorimetryDeterminationSequenceJson.Cpr] = "cpr",
        [CalorimetryDeterminationSequenceJson.UAndCpr] = "U-cpr",
        [CalorimetryDeterminationSequenceJson.CprAndU] = "cpr-U",
        [CalorimetryDeterminationSequenceJson.UAndCprAndU] = "U-cpr-U",
    };

    /// <summary>
    /// Writes the operation, an operation that did not run is skipped.
    /// </summary>
    public static async Task Write(
        XmlWriter writer,
        OperationJson operation,
        ExperimentTimes times,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials)
    {
        if (operation.StartTimeUtc is not { } start ||
            operation.CompletionTimeUtc is not { } completion ||
            GetElementName(operation) is not { } elementName)
        {
            return;
        }

        var duration = completion > start ? completion - start : TimeSpan.Zero;

        await writer.WriteStartElementAsync(elementName);
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(operation.TrackingId));
        await writer.WriteAttribute("StartTimeUTC", XmlValues.FormatDateTime(start));
        await writer.WriteAttribute("StartTimeRelative", XmlValues.FormatDuration(times.RelativeTo(start)));
        await writer.WriteAttribute("CompletionTimeUTC", XmlValues.FormatDateTime(completion));
        await writer.WriteAttribute("CompletionTimeRelative", XmlValues.FormatDuration(times.RelativeTo(completion)));
        await writer.WriteAttribute(
            "CompletionStatus",
            operation.CompletionStatus == OperationJson.CompletionStatusEnum.Aborted ? "Aborted" : "Succeeded");

        await writer.WriteEmptyElement("TrendValues");

        await writer.WriteStartElementAsync("ActualValues");
        await WriteActualValues(writer, operation, materials, duration);
        await writer.WriteEndElementAsync();

        await writer.WriteEndElementAsync();
    }

    private static string? GetElementName(OperationJson operation) => operation switch
    {
        WaitOperationJson => "WaitOperation",
        TimeMarkerOperationJson => "SetTimeMarkerOperation",
        ResetQrtcIntegralOperationJson => "ResetIntegralQrRtcOperation",
        RecordVirtualVolumeOperationJson => "RecordVirtualVolumeOperation",
        HFCalorimetryDeterminationOperationJson { Parameters: HFCalorimetryDeterminationParametersStandardJson } => "HfCalDeterminationOperation",
        HFCalorimetryDeterminationOperationJson { Parameters: HFCalorimetryDeterminationParametersQuickJson } => "QuickCalDeterminationOperation",
        RTCalorimetryDeterminationOperationJson => "RTCalDeterminationOperation",
        AgitateOperationJson => "StirOperation",
        TemperatureControlOperationJson { Parameters: TemperatureControlParametersDeltaJson } => "DistillOperation",
        TemperatureControlOperationJson
        {
            Parameters: TemperatureControlParametersRampByDurationJson or TemperatureControlParametersRampByRateJson or
            TemperatureControlParametersNonLinearJson or TemperatureControlParametersByExpressionJson or TemperatureControlParametersOffJson,
        } => "HeatCoolOperation",
        ReleaseOperationJson => "EndExperimentOperation",
        ChargeOperationJson charge when IsAddAtOnce(charge) => "AddAtOnceOperation",
        ChargeOperationJson { Parameters: not null } => "DoseAtRateOperation",
        ControlPhOperationJson
        {
            Parameters: ControlPhParametersRampByRateJson or ControlPhParametersHoldActualJson or ControlPhParametersSwitchOffJson,
        } => "ControlPHOperation",
        ControlFinalControlElementOperationJson
        {
            Parameters: ControlFinalControlElementOnParametersJson or ControlFinalControlElementOnDurationParametersJson or
            ControlFinalControlElementRampByDurationParametersJson or ControlFinalControlElementByExpressionParametersJson or
            ControlFinalControlElementOffParametersJson,
        } => "ControlFCEOperation",
        ControlBalanceOperationJson { Parameters: ControlBalanceOnParametersJson or ControlBalanceOffParametersJson } => "ControlBalanceOperation",
        SampleOperationJson { Parameters: SingleSampleParametersJson or SequenceSampleParametersJson } => "TakeSampleOperation",
        DynamicOperationJson dynamicOperation => FindManualOperation(dynamicOperation)?.ElementName,
        _ => null,
    };

    private static Task WriteActualValues(
        XmlWriter writer,
        OperationJson operation,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials,
        TimeSpan duration)
    {
        return operation switch
        {
            WaitOperationJson wait => WriteWait(writer, wait.Parameters, duration),
            TimeMarkerOperationJson timeMarker => writer.WriteAttribute("TimeMarkerName", timeMarker.Name ?? string.Empty),
            RecordVirtualVolumeOperationJson recordVirtualVolume =>
                WriteUnitValue(writer, "ObservedVirtualVolume", recordVirtualVolume.ObservedVolume, XmlValues.VolumeUnits),
            HFCalorimetryDeterminationOperationJson hfCalorimetry => WriteHfCalorimetry(writer, hfCalorimetry.Parameters, duration),
            RTCalorimetryDeterminationOperationJson rtCalorimetry => WriteRtCalorimetry(writer, rtCalorimetry.Parameters, duration),
            AgitateOperationJson agitate => WriteStir(writer, agitate.Parameters, duration),
            TemperatureControlOperationJson temperatureControl => WriteTemperatureControl(writer, temperatureControl.Parameters, duration),
            ReleaseOperationJson release => WriteRelease(writer, release.Parameters),
            ChargeOperationJson charge => WriteCharge(writer, charge, materials, duration),
            ControlPhOperationJson controlPh => WriteControlPh(writer, controlPh.Parameters),
            ControlFinalControlElementOperationJson controlFinalControlElement =>
                WriteControlFinalControlElement(writer, controlFinalControlElement.Parameters, duration),
            ControlBalanceOperationJson controlBalance => WriteControlBalance(writer, controlBalance.Parameters),
            SampleOperationJson sample => WriteSample(writer, sample, duration),
            DynamicOperationJson dynamicOperation => WriteManualOperation(writer, dynamicOperation, materials, duration),
            _ => Task.CompletedTask,
        };
    }

    private static async Task WriteWait(XmlWriter writer, WaitParametersJson? parameters, TimeSpan duration)
    {
        if (parameters is WaitParametersByDuration)
        {
            await writer.WriteStartElementAsync("DurationParameterSet");
            await WriteDuration(writer, duration);
            await writer.WriteEndElementAsync();
            return;
        }

        var expression = (parameters as WaitParametersByExpressionJson)?.Expression;
        if (EndCondition.Parse(expression) is { } endCondition)
        {
            await writer.WriteStartElementAsync("UntilConditionParameterSet");
            await endCondition.Write(writer, "EndCondition");
            await WriteDuration(writer, duration);
            await writer.WriteEndElementAsync();
            return;
        }

        await writer.WriteStartElementAsync("ManualCompletionParameterSet");
        await WriteDuration(writer, duration);
        await writer.WriteEndElementAsync();
        await WriteEndConditionDescription(writer, expression ?? (parameters as WaitParametersByEndCondition)?.EndCondition);
    }

    private static async Task WriteHfCalorimetry(XmlWriter writer, HFCalorimetryDeterminationParametersJson? parameters, TimeSpan duration)
    {
        if (parameters is null)
        {
            return;
        }

        var standard = parameters as HFCalorimetryDeterminationParametersStandardJson;

        await writer.WriteAttribute("CalibrationPowerLevel", CalibrationPowerLevels[parameters.PowerLevel]);
        if (standard is not null)
        {
            await writer.WriteAttribute("UAndCprDeterminationMethod", DeterminationMethods[standard.DeterminationSequence]);
        }

        await WriteParameter(writer, "WaitingTime", parameters.WaitingTime, XmlValues.TimeUnits);
        await WriteDuration(writer, duration);
        if (standard is not null)
        {
            await WriteParameter(writer, "DeltaTr", standard.DeltaTr, XmlValues.TemperatureDifferenceUnits);
        }
    }

    private static async Task WriteRtCalorimetry(XmlWriter writer, RTCalorimetryDeterminationParametersJson? parameters, TimeSpan duration)
    {
        await WriteParameter(writer, "WaitingTime", parameters?.WaitingTime, XmlValues.TimeUnits);
        await WriteParameter(writer, "DeltaTr", parameters?.DeltaTr, XmlValues.TemperatureDifferenceUnits);
        await WriteDuration(writer, duration);
    }

    private static async Task WriteStir(XmlWriter writer, AgitateParametersJson? parameters, TimeSpan duration)
    {
        var speed = parameters switch
        {
            StirParametersJson stir => stir.Speed,
            ShakeParametersJson shake => shake.Speed,
            VortexParametersJson vortex => vortex.Speed,
            _ => null,
        };

        await WriteDuration(writer, duration);
        await WriteParameter(writer, "EndValue", speed, XmlValues.RotationSpeedUnits);
    }

    private static async Task WriteTemperatureControl(XmlWriter writer, TemperatureControlParametersJson? parameters, TimeSpan duration)
    {
        switch (parameters)
        {
            case TemperatureControlParametersRampByDurationJson rampByDuration:
                await writer.WriteStartElementAsync("RampByDurationParameterSet");
                await WriteTemperatureControlMode(writer, rampByDuration.TemperatureControlMode);
                await WriteEndValue(writer, rampByDuration.Temperature, rampByDuration.EndValueMargin);
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case TemperatureControlParametersRampByRateJson rampByRate:
                await writer.WriteStartElementAsync("RampByRateParameterSet");
                await WriteTemperatureControlMode(writer, rampByRate.TemperatureControlMode);
                await WriteEndValue(writer, rampByRate.Temperature, rampByRate.EndValueMargin);
                await WriteParameter(writer, "Rate", rampByRate.Rate, XmlValues.TemperatureRateUnits);
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case TemperatureControlParametersNonLinearJson nonLinear:
                await writer.WriteStartElementAsync("NonlinearTrRampParameterSet");
                await writer.WriteAttribute("TemperatureControlMode", "Tr");
                await WriteEndValue(writer, nonLinear.Temperature, nonLinear.EndValueMargin);
                await WriteDuration(writer, duration);
                await writer.WriteElementStringAsync("Exponent", XmlValues.FormatDouble(nonLinear.Exponent));
                await writer.WriteEndElementAsync();
                break;
            case TemperatureControlParametersByExpressionJson byExpression:
                await writer.WriteStartElementAsync("SetPointControlledByExpressionParameterSet");
                await WriteTemperatureControlMode(writer, byExpression.TemperatureControlMode);
                await writer.WriteElementStringAsync("SetPointExpression", byExpression.TemperatureExpression);
                await WriteOptionalParameter(writer, "AllowedTemperatureMin", byExpression.MinimumTemperature, XmlValues.TemperatureUnits);
                await WriteOptionalParameter(writer, "AllowedTemperatureMax", byExpression.MaximumTemperature, XmlValues.TemperatureUnits);
                await WriteEndCondition(writer, byExpression.EndConditionExpression);
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case TemperatureControlParametersDeltaJson delta:
                await writer.WriteStartElementAsync("RampByDeltaTParameterSet");
                await WriteParameter(writer, "EndValue", delta.EndJacketTemperature, XmlValues.TemperatureUnits);
                await WriteParameter(writer, "Tj-Tr", delta.TjTrDelta, XmlValues.TemperatureDifferenceUnits);
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case TemperatureControlParametersOffJson:
                await writer.WriteEmptyElement("OffParameterSet");
                break;
        }
    }

    private static async Task WriteEndValue(XmlWriter writer, UnitValueParameterJson temperature, UnitValueParameterJson endValueMargin)
    {
        await WriteParameter(writer, "EndValue", temperature, XmlValues.TemperatureUnits);
        await WriteOptionalParameter(writer, "EndValueStableBand", endValueMargin, XmlValues.TemperatureDifferenceUnits);
    }

    private static async Task WriteTemperatureControlMode(XmlWriter writer, TemperatureControlModesJson? mode)
    {
        if (mode is { } temperatureControlMode)
        {
            await writer.WriteAttribute("TemperatureControlMode", temperatureControlMode == TemperatureControlModesJson.Reactor ? "Tr" : "Tj");
        }
    }

    /// <summary>
    /// Writes the release of the equipment at the end of the experiment,
    /// a temperature or stirring speed that is not set means it was switched off.
    /// </summary>
    private static async Task WriteRelease(XmlWriter writer, ReleaseParametersJson? parameters)
    {
        if (parameters is not ReleaseParametersDefinedJson defined)
        {
            return;
        }

        await writer.WriteStartElementAsync("EndConditions");
        if (Value(defined.Temperature) is { } temperature)
        {
            await WriteUnitValue(writer, "UserDefinedTjSet", temperature, XmlValues.TemperatureUnits);
        }
        else
        {
            await writer.WriteElementStringAsync("EndExperimentThermostatState", OffState);
        }

        if (Value(defined.StirringSpeed) is { } stirringSpeed)
        {
            await WriteUnitValue(writer, "UserDefinedRSet", stirringSpeed, XmlValues.RotationSpeedUnits);
        }
        else
        {
            await writer.WriteElementStringAsync("EndExperimentStirrerState", OffState);
        }

        await writer.WriteEndElementAsync();
    }

    private static bool IsAddAtOnce(ChargeOperationJson charge) =>
        charge.Parameters is ChargeByDurationParametersJson byDuration && Value(byDuration.Duration) is null;

    private static async Task WriteCharge(
        XmlWriter writer,
        ChargeOperationJson charge,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials,
        TimeSpan duration)
    {
        var amount = charge.Material is { } material && materials.TryGetValue(material.TrackingId, out var materialPortion)
            ? materialPortion.Quantity.Actual ?? materialPortion.Quantity.Design
            : null;

        await writer.WriteElementStringAsync("RequiresUserInteraction", XmlConvert.ToString(charge.Equipment is null));
        await WriteChemical(writer, charge.Material);

        if (IsAddAtOnce(charge))
        {
            await WriteUnitValue(writer, "Amount", amount, XmlValues.AmountUnits);
            return;
        }

        if (charge.Parameters is ChargeByExpressionParametersJson byExpression &&
            EndCondition.Parse(byExpression.EndConditionExpression) is { } endCondition)
        {
            await WriteChargeByExpression(writer, byExpression, endCondition, amount, duration);
            return;
        }

        await writer.WriteStartElementAsync(charge.Peripherals.Count == 0 ? "ManualParameterSet" : "AutomaticParameterSet");
        await WriteUnitValue(writer, "Amount", amount, XmlValues.AmountUnits);
        if (charge.Parameters is ChargeByRateParametersJson byRate)
        {
            await WriteAmountRate(writer, "Rate", byRate.Rate);
        }

        await WriteDuration(writer, duration);
        await WriteEndConditionDescription(writer, (charge.Parameters as ChargeByExpressionParametersJson)?.EndConditionExpression);
        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChargeByExpression(
        XmlWriter writer,
        ChargeByExpressionParametersJson parameters,
        EndCondition endCondition,
        UnitValueJson? amount,
        TimeSpan duration)
    {
        var byRateExpression = parameters as ChargeByRateExpressionParametersJson;

        await writer.WriteStartElementAsync(byRateExpression is null
            ? "AutomaticSetpointControlledByExpressionParameterSet"
            : "AutomaticRateControlledByExpressionParameterSet");
        await endCondition.Write(writer, "EndCondition");
        if (EndCondition.Parse(parameters.SuspendConditionExpression) is { } holdCondition)
        {
            await holdCondition.Write(writer, "HoldExpression");
        }

        await WriteOptionalParameter(writer, "MaximumDosedAmount", parameters.MaximumAmount, XmlValues.AmountUnits);
        if (parameters.ChargeEndedByMaxAmountResponse is { } response)
        {
            await writer.WriteElementStringAsync(
                "MaximumDosedAmountThenPauseProcedure",
                XmlConvert.ToString(response == ChargeEndedByMaxAmountResponseJson.PauseProcedure));
        }

        if (byRateExpression is not null && Value(byRateExpression.MaximumRate) is not null)
        {
            await WriteAmountRate(writer, "MaximumDosingRate", byRateExpression.MaximumRate);
        }

        await WriteDuration(writer, duration);
        await WriteUnitValue(writer, "Amount", amount, XmlValues.AmountUnits);
        if (byRateExpression is null)
        {
            await writer.WriteElementStringAsync("AmountExpression", (parameters as ChargeByAmountExpressionParametersJson)?.AmountExpression ?? string.Empty);
        }
        else
        {
            await writer.WriteElementStringAsync("RateExpression", byRateExpression.RateExpression ?? string.Empty);
        }

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteControlPh(XmlWriter writer, ControlPhParametersJson? parameters)
    {
        switch (parameters)
        {
            case ControlPhParametersRampByRateJson rampByRate:
                await writer.WriteStartElementAsync("RampByRateParameterSet");
                await WritePhDosing(writer, rampByRate, Value(rampByRate.Ph));
                await WriteParameter(writer, "Rate", rampByRate.Rate, XmlValues.PhRateUnits);
                await writer.WriteEndElementAsync();
                break;
            case ControlPhParametersHoldActualJson holdActual:
                await writer.WriteStartElementAsync("HoldActualValueParameterSet");
                await WritePhDosing(writer, holdActual, endValue: null);
                await writer.WriteEndElementAsync();
                break;
            case ControlPhParametersSwitchOffJson:
                await writer.WriteEmptyElement("SwitchOffParameterSet");
                break;
        }
    }

    private static async Task WritePhDosing(XmlWriter writer, ControlPhParametersActiveJson parameters, UnitValueJson? endValue)
    {
        await writer.WriteAttribute("PHDosingType", parameters.DosingType == PhDosingTypeJson.Base ? "Base" : "Acid");
        await writer.WriteAttribute("MinPHDeviation", XmlValues.FormatDouble(Value(parameters.MinPhDeviation)?.Value ?? double.NaN));
        if (parameters is ControlPhParametersRampByRateJson)
        {
            await writer.WriteAttribute("PHEndValue", XmlValues.FormatDouble(endValue?.Value ?? double.NaN));
        }

        await WriteChemical(writer, parameters.Material);
        await WriteParameter(writer, "MixingTime", parameters.MixingTime, XmlValues.TimeUnits);
        await WriteOptionalParameter(writer, "MaxPHDosingAmount", parameters.MaxChargedQuantity, XmlValues.AmountUnits);
        await WriteParameter(writer, "PHStabilityCriterium", parameters.PhStabilityRate, XmlValues.PhRateUnits);
    }

    private static async Task WriteControlFinalControlElement(
        XmlWriter writer,
        ControlFinalControlElementParametersJson? parameters,
        TimeSpan duration)
    {
        switch (parameters)
        {
            case ControlFinalControlElementOnParametersJson on:
                await writer.WriteStartElementAsync("SwitchOnUndefinedTimeParameterSet");
                await WriteAnyUnitValue(writer, "EndValue", Value(on.Value));
                await writer.WriteEndElementAsync();
                break;
            case ControlFinalControlElementOnDurationParametersJson onDuration:
                await writer.WriteStartElementAsync("SwitchOnDefinedTimeParameterSet");
                await WriteAnyUnitValue(writer, "EndValue", Value(onDuration.Value));
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case ControlFinalControlElementRampByDurationParametersJson rampByDuration:
                await writer.WriteStartElementAsync("RampByDurationParameterSet");
                await WriteAnyUnitValue(writer, "EndValue", Value(rampByDuration.EndValue));
                await WriteDuration(writer, duration);
                await writer.WriteEndElementAsync();
                break;
            case ControlFinalControlElementByExpressionParametersJson byExpression:
                await writer.WriteStartElementAsync("ControlledByExpressionParameterSet");
                await writer.WriteElementStringAsync("SetPointExpression", byExpression.ControlExpression ?? string.Empty);
                await writer.WriteEmptyElement("AllowedRangeMin");
                await writer.WriteEmptyElement("AllowedRangeMax");
                if (EndCondition.Parse(byExpression.EndConditionExpression) is { } endCondition)
                {
                    await endCondition.Write(writer, "EndCondition");
                }

                await writer.WriteEndElementAsync();
                break;
            case ControlFinalControlElementOffParametersJson:
                await writer.WriteEmptyElement("SwitchOffParameterSet");
                break;
        }
    }

    private static async Task WriteControlBalance(XmlWriter writer, ControlBalanceParametersJson? parameters)
    {
        if (parameters is ControlBalanceOnParametersJson on)
        {
            await writer.WriteStartElementAsync("SwitchOnParameterSet");
            await WriteChemical(writer, on.Material);
            await writer.WriteElementStringAsync("TryToWaitForStableValue", XmlConvert.ToString(on.WaitForStable));
            await writer.WriteEndElementAsync();
        }
        else
        {
            await writer.WriteEmptyElement("SwitchOffParameterSet");
        }
    }

    /// <summary>
    /// Writes the sample operation with its collected samples, a single sample without peripheral was taken manually.
    /// </summary>
    private static async Task WriteSample(XmlWriter writer, SampleOperationJson sample, TimeSpan duration)
    {
        switch (sample.Parameters)
        {
            case SequenceSampleParametersJson:
                await writer.WriteStartElementAsync("StartSequenceParameterSet");
                await WriteDuration(writer, duration);
                await writer.WriteStartElementAsync("Samples");
                foreach (var collectedSample in sample.CollectedSamples)
                {
                    await WriteCollectedSample(writer, collectedSample, amount: null);
                }

                await writer.WriteEndElementAsync();
                await writer.WriteEndElementAsync();
                break;
            case SingleSampleParametersJson single when sample.Peripherals.Count == 0:
                await writer.WriteStartElementAsync("ManualParameterSet");
                if (sample.CollectedSamples.Count > 0)
                {
                    await WriteCollectedSample(writer, sample.CollectedSamples[0], Value(single.Quantity));
                }

                await writer.WriteEndElementAsync();
                break;
            case SingleSampleParametersJson single:
                await writer.WriteStartElementAsync("AutomaticParameterSet");
                await writer.WriteElementStringAsync("DilutionFactor", DilutionFactor(single.DilutionFactor));
                await WriteDuration(writer, duration);
                if (sample.CollectedSamples.Count > 0)
                {
                    await WriteCollectedSample(writer, sample.CollectedSamples[0], amount: null);
                }

                await writer.WriteEndElementAsync();
                break;
        }

        if (!string.IsNullOrWhiteSpace(sample.Parameters?.Preparation))
        {
            await writer.WriteElementStringAsync("SamplePreparation", sample.Parameters.Preparation);
        }
    }

    private static async Task WriteCollectedSample(XmlWriter writer, SampleJson sample, UnitValueJson? amount)
    {
        await writer.WriteStartElementAsync("Sample");
        await writer.WriteAttribute("Id", sample.Id);
        await writer.WriteAttribute("TimeUTC", XmlValues.FormatDateTime(sample.TimeUtc));
        if (amount is not null)
        {
            await WriteUnitValue(writer, "Amount", amount, XmlValues.AmountUnits);
        }

        await writer.WriteEndElementAsync();
    }

    /// <summary>
    /// Formats the dilution factor as the integer of the schema, a dilution factor that is not set means not diluted.
    /// </summary>
    private static string DilutionFactor(UnitValueParameterJson dilutionFactor) =>
        ((long)Math.Round(Value(dilutionFactor)?.Value ?? 1, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

    private static async Task WriteChemical(XmlWriter writer, MaterialPortionReferenceJson? material)
    {
        await writer.WriteStartElementAsync("Chemical");
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(material?.TrackingId ?? Guid.Empty));
        await writer.WriteEndElementAsync();
    }

    private static Task WriteAmountRate(XmlWriter writer, string name, UnitValueParameterJson parameter) =>
        WriteParameter(writer, name, parameter, XmlValues.AmountRateUnits);

    private static async Task WriteAnyUnitValue(XmlWriter writer, string name, UnitValueJson? value)
    {
        await writer.WriteStartElementAsync(name);
        if (value is not null)
        {
            await writer.WriteAttribute("Value", XmlValues.FormatDouble(value.Value));
            await writer.WriteAttribute("Unit", value.Unit);
        }

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteEndCondition(XmlWriter writer, string? expression)
    {
        if (EndCondition.Parse(expression) is { } endCondition)
        {
            await endCondition.Write(writer, "EndCondition");
        }
        else
        {
            await WriteEndConditionDescription(writer, expression);
        }
    }

    private static async Task WriteEndConditionDescription(XmlWriter writer, string? description)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            await writer.WriteElementStringAsync("EndConditionDescription", XmlValues.EndConditionDescription(description));
        }
    }

    private static async Task WriteDuration(XmlWriter writer, TimeSpan duration)
    {
        var (value, unit) = XmlValues.MeasuredDuration(duration);
        await writer.WriteStartElementAsync("Duration");
        await writer.WriteAttribute("Value", XmlValues.FormatDouble(value));
        await writer.WriteAttribute("Unit", unit);
        await writer.WriteEndElementAsync();
    }

    private static Task WriteParameter(
        XmlWriter writer,
        string name,
        UnitValueParameterJson? parameter,
        IReadOnlyDictionary<string, SchemaUnit> schemaUnits) =>
        WriteUnitValue(writer, name, Value(parameter), schemaUnits);

    private static async Task WriteOptionalParameter(
        XmlWriter writer,
        string name,
        IUnitValueParameterJson? parameter,
        IReadOnlyDictionary<string, SchemaUnit> schemaUnits)
    {
        if (Value(parameter) is { } value)
        {
            await WriteUnitValue(writer, name, value, schemaUnits);
        }
    }

    /// <summary>
    /// Writes the value in the unit of the schema, the value is left out when the schema has no equivalent unit.
    /// </summary>
    private static async Task WriteUnitValue(
        XmlWriter writer,
        string name,
        UnitValueJson? value,
        IReadOnlyDictionary<string, SchemaUnit> schemaUnits)
    {
        await writer.WriteStartElementAsync(name);
        if (value is not null && schemaUnits.TryGetValue(value.Unit, out var schemaUnit))
        {
            await writer.WriteAttribute("Value", XmlValues.FormatDouble(value.Value * schemaUnit.Factor));
            await writer.WriteAttribute("Unit", schemaUnit.Unit);
        }

        await writer.WriteEndElementAsync();
    }

    private static UnitValueJson? Value(IUnitValueParameterJson? parameter) => parameter?.Actual ?? parameter?.Design;
}
