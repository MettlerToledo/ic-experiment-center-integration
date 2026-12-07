// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Writes the S88 manual operations, which iC Experiment Center exports as <see cref="DynamicOperationJson"/>.
/// </summary>
internal static partial class OperationXmlWriter
{
    private const string DurationName = "Duration";

    private static readonly Dictionary<OperationTypeJson, ManualOperation> ManualOperations = new()
    {
        [OperationTypeJson.Centrifuge] = Interactive(
            "CentrifugeOperation",
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            UnitValue("CakeHeight", XmlValues.LengthUnits),
            Chemical("Solid"),
            Amount("SolidAmount", "Solid"),
            Chemical("Filtrate"),
            Amount("FiltrateAmount", "Filtrate"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Chromatography] = Interactive(
            "ChromatographyOperation",
            Text("ColumnSize"),
            Text("ColumnType"),
            Text("Detector_Wavelength"),
            Text("StationaryPhase"),
            UnitValue("StationaryPhaseAmount", XmlValues.AmountUnits),
            Text("MobilePhase"),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            Text("Gradient"),
            Text("ColumnLoading"),
            Text("RetentionFactor"),
            UnitValue("ColumnVolumes", XmlValues.VolumeUnits)),
        [OperationTypeJson.Concentrate] = Interactive(
            "ConcentrateOperation",
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            Boolean("WithVacuum"),
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("RotationSpeed", XmlValues.RotationSpeedUnits),
            Chemical("Chemical"),
            Text("Description"),
            Amount("Amount", "Chemical"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Discharge] = Interactive(
            "DischargeOperation",
            Chemical("Chemical"),
            Amount("Amount", "Chemical")),
        [OperationTypeJson.Dry] = Interactive(
            "DryOperation",
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            Boolean("WithVacuum"),
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            Text("CarrierGas"),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            Boolean("WithHumidification"),
            ManualEndConditionDescription,
            Chemical("WetContent"),
            Amount("WetAmount", "WetContent"),
            Chemical("DryContent"),
            Amount("DryAmount", "DryContent"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Filter] = Interactive(
            "FilterOperation",
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            Boolean("Recirculate"),
            Boolean("WithVacuum"),
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            UnitValue("CakeHeight", XmlValues.LengthUnits),
            Text("Solid"),
            Chemical("SolidContent"),
            Amount("SolidAmount", "SolidContent"),
            Text("Filtrate"),
            Chemical("FiltrateContent"),
            Amount("FiltrateAmount", "FiltrateContent"),
            UnitValue("Diameter", XmlValues.LengthUnits),
            Chemical("FilterAid"),
            ManualEndConditionDescription,
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Homogenize] = Interactive(
            "HomogenizeOperation",
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            UnitValue("GasFlowRateInjector", XmlValues.PressureUnits),
            UnitValue("GasFlowRateMill", XmlValues.PressureUnits),
            UnitValue("SolidFeedRate", XmlValues.MassRateUnits),
            UnitValue("InjectorPressure", XmlValues.PressureUnits),
            UnitValue("MillPressure", XmlValues.PressureUnits),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            ManualEndConditionDescription,
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Hydrocyclone] = Interactive(
            "HydrocycloneOperation",
            Text("CycloneSetup"),
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            UnitValue("FeedFlowRate", XmlValues.FlowRateUnits),
            UnitValue("DissolutionTemperature", XmlValues.TemperatureUnits),
            UnitValue("CoolingTemperature", XmlValues.TemperatureUnits),
            ManualEndConditionDescription,
            Number("TheoreticalTurnover"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Inert] = Interactive(
            "InertOperation",
            Text("InertGas"),
            Text("O2Target"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Mill] = Interactive(
            "MillOperation",
            Text("MillSetup"),
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            UnitValue("GasFlowRateInjector", XmlValues.PressureUnits),
            UnitValue("GasFlowRateMill", XmlValues.PressureUnits),
            UnitValue("SolidFeedRate", XmlValues.MassRateUnits),
            UnitValue("InjectorPressure", XmlValues.PressureUnits),
            UnitValue("MillPressure", XmlValues.PressureUnits),
            UnitValue("VibrationFrequency", XmlValues.FrequencyUnits),
            UnitValue("Torque", XmlValues.TorqueUnits),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            ManualEndConditionDescription,
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.PackAndLabel] = Interactive(
            "PackAndLabelOperation",
            Text("InertGas")),
        [OperationTypeJson.PressureAdjust] = Interactive(
            "PressureAdjustOperation",
            UnitValue("Pressure", XmlValues.PressureUnits)),
        [OperationTypeJson.Recirculate] = Interactive(
            "RecirculateOperation",
            UnitValue("Pressure", XmlValues.PressureUnits),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            ManualEndConditionDescription,
            Number("Cycles"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Rinse] = Interactive(
            "RinseOperation",
            Chemical("Chemical"),
            Amount("Amount", "Chemical"),
            Number("NumberOfRinses")),
        [OperationTypeJson.Separate] = Interactive(
            "SeparateOperation",
            Text("UpperLayer"),
            Chemical("UpperLayerContent"),
            Text("UpperLayerDescription"),
            Amount("UpperLayerAmount", "UpperLayerContent"),
            Text("IntermediateLayer"),
            Chemical("IntermediateLayerContent"),
            Text("IntermediateLayerDescription"),
            Amount("IntermediateLayerAmount", "IntermediateLayerContent"),
            Text("LowerLayer"),
            Chemical("LowerLayerContent"),
            Text("LowerLayerDescription"),
            Amount("LowerLayerAmount", "LowerLayerContent"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Sieve] = Interactive(
            "SieveOperation",
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Transfer] = Interactive(
            "TransferOperation",
            Text("TransferFrom"),
            Text("TransferTo"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Wash] = Interactive(
            "WashOperation",
            Text("WashDescription"),
            Text("WashType"),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            UnitValue("Pressure", XmlValues.PressureUnits),
            Boolean("WithVacuum"),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            Chemical("WashSolvent"),
            Amount("WashSolventAmount", "WashSolvent"),
            Chemical("Filtrate"),
            Amount("FiltrateAmount", "Filtrate"),
            ManualEndConditionDescription,
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.WetMill] = Interactive(
            "WetMillOperation",
            Text("MillSetup"),
            UnitValue("Speed", XmlValues.RotationSpeedUnits),
            UnitValue("FlowRate", XmlValues.FlowRateUnits),
            UnitValue("VibrationFrequency", XmlValues.FrequencyUnits),
            UnitValue("Torque", XmlValues.TorqueUnits),
            UnitValue("Temperature", XmlValues.TemperatureUnits),
            ManualEndConditionDescription,
            Number("TheoreticalTurnover"),
            UnitValue(DurationName, XmlValues.TimeUnits)),
        [OperationTypeJson.Settle] = new("SettleOperation", new ManualElementWriter[] { MeasuredDuration }),
        [OperationTypeJson.Wait] = new("WaitOperation", new ManualElementWriter[] { ManualCompletion }),
        [OperationTypeJson.ResetIntegralQrRtc] = new("ResetIntegralQrRtcOperation", Array.Empty<ManualElementWriter>()),
    };

    private delegate Task ManualElementWriter(XmlWriter writer, ManualOperationValues values);

    private static ManualOperation? FindManualOperation(DynamicOperationJson operation) =>
        operation.OperationType is { } operationType && ManualOperations.TryGetValue(operationType, out var manualOperation)
            ? manualOperation
            : null;

    private static async Task WriteManualOperation(
        XmlWriter writer,
        DynamicOperationJson operation,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials,
        TimeSpan duration)
    {
        if (FindManualOperation(operation) is not { } manualOperation)
        {
            return;
        }

        var values = new ManualOperationValues(operation, materials, duration);
        foreach (var element in manualOperation.Elements)
        {
            await element(writer, values);
        }
    }

    private static ManualOperation Interactive(string elementName, params ManualElementWriter[] elements) =>
        new(elementName, new ManualElementWriter[] { RequiresUserInteraction }.Concat(elements).ToArray());

    private static Task RequiresUserInteraction(XmlWriter writer, ManualOperationValues values) =>
        writer.WriteElementStringAsync("RequiresUserInteraction", XmlConvert.ToString(values.Operation.Equipment is null));

    private static Task MeasuredDuration(XmlWriter writer, ManualOperationValues values) =>
        WriteDuration(writer, values.Duration);

    private static Task ManualCompletion(XmlWriter writer, ManualOperationValues values) =>
        WriteWait(writer, new WaitParametersByEndCondition(), values.Duration);

    private static Task ManualEndConditionDescription(XmlWriter writer, ManualOperationValues values) =>
        WriteEndConditionDescription(writer, values.Parameter<DynamicStringParameterJson>("EndCondition")?.StringValue);

    private static ManualElementWriter UnitValue(string name, IReadOnlyDictionary<string, SchemaUnit> schemaUnits) =>
        (writer, values) => WriteOptionalParameter(writer, name, values.Parameter<DynamicUnitValueParameterJson>(name), schemaUnits);

    private static ManualElementWriter Number(string name) =>
        async (writer, values) =>
        {
            if (Value(values.Parameter<DynamicUnitValueParameterJson>(name)) is { } value)
            {
                await writer.WriteElementStringAsync(name, XmlValues.FormatDouble(value.Value));
            }
        };

    private static ManualElementWriter Text(string name) =>
        async (writer, values) =>
        {
            var text = values.Parameter<DynamicStringParameterJson>(name)?.StringValue;
            if (!string.IsNullOrWhiteSpace(text))
            {
                await writer.WriteElementStringAsync(name, text);
            }
        };

    private static ManualElementWriter Boolean(string name) =>
        async (writer, values) =>
        {
            if (values.Parameter<DynamicBooleanParameterJson>(name)?.Value is { } value)
            {
                await writer.WriteElementStringAsync(name, XmlConvert.ToString(value));
            }
        };

    private static ManualElementWriter Chemical(string name) =>
        async (writer, values) =>
        {
            if (values.Parameter<DynamicMaterialReferenceParameterJson>(name)?.Material is { } material)
            {
                await writer.WriteStartElementAsync(name);
                await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(material.TrackingId));
                await writer.WriteEndElementAsync();
            }
        };

    private static ManualElementWriter Amount(string name, string chemicalName) =>
        async (writer, values) =>
        {
            if (values.Parameter<DynamicMaterialReferenceParameterJson>(chemicalName)?.Material is { } material &&
                values.Materials.TryGetValue(material.TrackingId, out var materialPortion) &&
                (materialPortion.Quantity.Actual ?? materialPortion.Quantity.Design) is { } amount)
            {
                await WriteUnitValue(writer, name, amount, XmlValues.AmountUnits);
            }
        };

    private record struct ManualOperation(string ElementName, ManualElementWriter[] Elements);

    private record struct ManualOperationValues(
        DynamicOperationJson Operation,
        IReadOnlyDictionary<Guid, MaterialPortionJson> Materials,
        TimeSpan Duration)
    {
        public readonly T? Parameter<T>(string name)
            where T : DynamicParameterJson =>
            Operation.Parameters.OfType<T>().FirstOrDefault(parameter => parameter.InternalName == name);
    }
}
