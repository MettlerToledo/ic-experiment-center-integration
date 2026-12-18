// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Parameters;
using static MettlerToledo.Labs.Experiments.Clients.Experiments.Materials.MaterialPortionUsageJson;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Converts the manual operations, whose design values are the parameters of a dynamic operation.
/// </summary>
internal sealed partial class PlannedOperationJsonConverter
{
    private static readonly Dictionary<string, ManualOperation> ManualOperations = new(StringComparer.Ordinal)
    {
        ["CentrifugeOperation"] = Manual(
            OperationTypeJson.Centrifuge,
            RotationSpeed("Speed"),
            UnitValue("FlowRate"),
            UnitValue("Pressure"),
            Temperature("Temperature"),
            UnitValue("CakeHeight"),
            Chemical("Solid", Output, "SolidAmount"),
            Chemical("Filtrate", Output, "FiltrateAmount"),
            Duration()),
        ["ChromatographyOperation"] = Manual(
            OperationTypeJson.Chromatography,
            Text("ColumnSize"),
            Text("ColumnType"),
            Text("Detector_Wavelength"),
            Text("StationaryPhase"),
            UnitValue("StationaryPhaseAmount", JsonUnits.ChemicalAmountUnits),
            Text("MobilePhase"),
            Temperature("Temperature"),
            UnitValue("Pressure"),
            UnitValue("FlowRate"),
            Text("Gradient"),
            Text("ColumnLoading"),
            Text("RetentionFactor"),
            UnitValue("ColumnVolumes", JsonUnits.ChemicalAmountUnits)),
        ["ConcentrateOperation"] = Manual(
            OperationTypeJson.Concentrate,
            Temperature("Temperature"),
            Boolean("WithVacuum"),
            UnitValue("Pressure"),
            RotationSpeed("RotationSpeed"),
            Chemical("Chemical", Output, "Amount"),
            Text("Description"),
            Duration()),
        ["DischargeOperation"] = Manual(
            OperationTypeJson.Discharge,
            Chemical("Chemical", Output, "Amount")),
        ["DryOperation"] = Manual(
            OperationTypeJson.Dry,
            Temperature("Temperature"),
            Boolean("WithVacuum"),
            UnitValue("Pressure"),
            RotationSpeed("Speed"),
            Text("CarrierGas"),
            UnitValue("FlowRate"),
            Boolean("WithHumidification"),
            EndCondition(),
            Chemical("WetContent", Input, "WetAmount"),
            Chemical("DryContent", Output, "DryAmount"),
            Duration()),
        ["FilterOperation"] = Manual(
            OperationTypeJson.Filter,
            Temperature("Temperature"),
            Boolean("Recirculate"),
            Boolean("WithVacuum"),
            UnitValue("Pressure"),
            UnitValue("FlowRate"),
            UnitValue("CakeHeight"),
            Text("Solid"),
            Chemical("SolidContent", Output, "SolidAmount"),
            Text("Filtrate"),
            Chemical("FiltrateContent", Output, "FiltrateAmount"),
            UnitValue("Diameter"),
            Chemical("FilterAid", Input),
            EndCondition(),
            Duration()),
        ["HomogenizeOperation"] = Manual(
            OperationTypeJson.Homogenize,
            RotationSpeed("Speed"),
            UnitValue("GasFlowRateInjector"),
            UnitValue("GasFlowRateMill"),
            UnitValue("SolidFeedRate"),
            UnitValue("InjectorPressure"),
            UnitValue("MillPressure"),
            Temperature("Temperature"),
            EndCondition(),
            Duration()),
        ["HydrocycloneOperation"] = Manual(
            OperationTypeJson.Hydrocyclone,
            Text("CycloneSetup"),
            RotationSpeed("Speed"),
            UnitValue("FeedFlowRate"),
            Temperature("DissolutionTemperature"),
            Temperature("CoolingTemperature"),
            EndCondition(),
            Number("TheoreticalTurnover"),
            Duration()),
        ["InertOperation"] = Manual(
            OperationTypeJson.Inert,
            Text("InertGas"),
            Text("O2Target"),
            Duration()),
        ["MillOperation"] = Manual(
            OperationTypeJson.Mill,
            Text("MillSetup"),
            RotationSpeed("Speed"),
            UnitValue("GasFlowRateInjector"),
            UnitValue("GasFlowRateMill"),
            UnitValue("SolidFeedRate"),
            UnitValue("InjectorPressure"),
            UnitValue("MillPressure"),
            UnitValue("VibrationFrequency"),
            UnitValue("Torque", JsonUnits.TorqueUnits),
            Temperature("Temperature"),
            EndCondition(),
            Duration()),
        ["PackAndLabelOperation"] = Manual(
            OperationTypeJson.PackAndLabel,
            Text("InertGas")),
        ["PressureAdjustOperation"] = Manual(
            OperationTypeJson.PressureAdjust,
            UnitValue("Pressure")),
        ["RecirculateOperation"] = Manual(
            OperationTypeJson.Recirculate,
            UnitValue("Pressure"),
            UnitValue("FlowRate"),
            EndCondition(),
            Number("Cycles"),
            Duration()),
        ["RinseOperation"] = Manual(
            OperationTypeJson.Rinse,
            Chemical("Chemical", Input, "Amount"),
            Number("NumberOfRinses")),
        ["SeparateOperation"] = Manual(
            OperationTypeJson.Separate,
            Text("UpperLayer"),
            Chemical("UpperLayerContent", Output, "UpperLayerAmount"),
            Text("UpperLayerDescription"),
            Text("IntermediateLayer"),
            Chemical("IntermediateLayerContent", Output, "IntermediateLayerAmount"),
            Text("IntermediateLayerDescription"),
            Text("LowerLayer"),
            Chemical("LowerLayerContent", Output, "LowerLayerAmount"),
            Text("LowerLayerDescription"),
            Duration()),
        ["SieveOperation"] = Manual(
            OperationTypeJson.Sieve,
            Duration()),
        ["TransferOperation"] = Manual(
            OperationTypeJson.Transfer,
            Text("TransferFrom"),
            Text("TransferTo"),
            Duration()),
        ["WashOperation"] = Manual(
            OperationTypeJson.Wash,
            Text("WashDescription"),
            Text("WashType"),
            Temperature("Temperature"),
            UnitValue("Pressure"),
            Boolean("WithVacuum"),
            UnitValue("FlowRate"),
            Chemical("WashSolvent", Input, "WashSolventAmount"),
            Chemical("Filtrate", Output, "FiltrateAmount"),
            EndCondition(),
            Duration()),
        ["WetMillOperation"] = Manual(
            OperationTypeJson.WetMill,
            Text("MillSetup"),
            RotationSpeed("Speed"),
            UnitValue("FlowRate"),
            UnitValue("VibrationFrequency"),
            UnitValue("Torque", JsonUnits.TorqueUnits),
            Temperature("Temperature"),
            EndCondition(),
            Number("TheoreticalTurnover"),
            Duration()),
        ["SettleOperation"] = Manual(
            OperationTypeJson.Settle,
            Boolean("ManualCompletion"),
            Duration(),
            EndCondition()),
    };

    private delegate DynamicParameterJson? ManualParameterReader(XElement designValues, PlannedMaterials materials);

    private DynamicOperationJson? ToManualOperation(string elementName, XElement designValues)
    {
        if (!ManualOperations.TryGetValue(elementName, out var manualOperation))
        {
            return null;
        }

        var operation = new DynamicOperationJson { OperationType = manualOperation.OperationType };
        foreach (var readParameter in manualOperation.Parameters)
        {
            if (readParameter(designValues, _materials) is { } parameter)
            {
                operation.Parameters.Add(parameter);
            }
        }

        return operation;
    }

    private static ManualOperation Manual(OperationTypeJson operationType, params ManualParameterReader[] parameters) =>
        new(operationType, parameters);

    private static ManualParameterReader UnitValue(string name, IReadOnlyDictionary<string, SchemaUnit>? units = null) =>
        (designValues, _) => JsonUnits.ToUnitValue(designValues.Element(name), units) is { } value
            ? new DynamicUnitValueParameterJson { InternalName = name, Design = value }
            : null;

    private static ManualParameterReader Duration() => UnitValue("Duration", JsonUnits.TimeUnits);

    private static ManualParameterReader Temperature(string name) => UnitValue(name, JsonUnits.TemperatureUnits);

    private static ManualParameterReader RotationSpeed(string name) => UnitValue(name, JsonUnits.RotationSpeedUnits);

    private static ManualParameterReader Number(string name) =>
        (designValues, _) => ToNumber(designValues.Element(name)) is { } value
            ? new DynamicUnitValueParameterJson { InternalName = name, Design = value }
            : null;

    private static ManualParameterReader Text(string name, string? internalName = null) =>
        (designValues, _) => designValues.Element(name) is { } text
            ? new DynamicStringParameterJson { InternalName = internalName ?? name, StringValue = text.Value }
            : null;

    /// <summary>
    /// The description of the end condition is the end condition parameter of the manual operations.
    /// </summary>
    private static ManualParameterReader EndCondition() => Text("EndConditionDescription", "EndCondition");

    private static ManualParameterReader Boolean(string name) =>
        (designValues, _) => (bool?)designValues.Element(name) is { } value
            ? new DynamicBooleanParameterJson { InternalName = name, Value = value }
            : null;

    /// <summary>
    /// Reads the reference to a chemical, the amount of the chemical is the quantity of the referenced material.
    /// </summary>
    private static ManualParameterReader Chemical(string name, MaterialPortionUsageJson usage, string? amountName = null) =>
        (designValues, materials) =>
        {
            var amount = amountName is null ? null : ToAmount(designValues, amountName);
            return materials.Use(designValues.Element(name), amount) is { } material
                ? new DynamicMaterialReferenceParameterJson { InternalName = name, Material = material, MaterialPortionUsage = usage }
                : null;
        };

    private record struct ManualOperation(OperationTypeJson OperationType, ManualParameterReader[] Parameters);
}
