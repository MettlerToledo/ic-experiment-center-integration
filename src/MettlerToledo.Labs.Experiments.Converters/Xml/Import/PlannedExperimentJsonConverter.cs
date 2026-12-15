// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// Converts planned experiment files of the XML import format to the experiment JSON.
/// </summary>
public sealed class PlannedExperimentJsonConverter : IPlannedExperimentJsonConverter
{
    private const string SchemaVersion = "1.0";
    private const string StageTypeSuffix = "Stage";

    private static readonly Dictionary<string, MaterialPortionRoleJson> ChemicalRoles = new(StringComparer.Ordinal)
    {
        ["LimitingReagent"] = MaterialPortionRoleJson.LimitingReactant,
        ["Reagent"] = MaterialPortionRoleJson.Reactant,
        ["Catalyst"] = MaterialPortionRoleJson.Catalyst,
        ["Solvent"] = MaterialPortionRoleJson.Solvent,
        ["QuenchMaterial"] = MaterialPortionRoleJson.QuenchMaterial,
        ["Intermediate"] = MaterialPortionRoleJson.Intermediate,
        ["ByProduct"] = MaterialPortionRoleJson.ByProduct,
        ["Product"] = MaterialPortionRoleJson.Product,
        ["Other"] = MaterialPortionRoleJson.Other,
    };

    /// <inheritdoc />
    public ExperimentJson Convert(XDocument document)
    {
        var root = document.Root ?? throw new ArgumentException("The document has no root element.", nameof(document));

        var experiment = new ExperimentJson
        {
            TrackingId = GetTrackingId(root),
            SchemaVersion = SchemaVersion,
            UniqueElnId = GetAttribute(root, "UniqueElnId"),
            Name = GetAttribute(root, "Name"),
            User = GetAttribute(root, "User"),
            Project = GetAttribute(root, "Project"),
        };

        if (root.Element("Process") is { } process)
        {
            AddProcess(process, experiment.Process);
        }

        foreach (var chemical in Children(root, "Chemicals", "Chemical"))
        {
            experiment.Materials.Add(ToMaterial(chemical));
        }

        foreach (var substance in Children(root, "Substances", "Substance"))
        {
            experiment.Materials.Add(new MaterialPortionJson
            {
                TrackingId = GetTrackingId(substance),
                Name = GetAttribute(substance, "Name"),
                Role = MaterialPortionRoleJson.Other,
            });
        }

        return experiment;
    }

    private static void AddProcess(XElement process, ProcessJson processJson)
    {
        processJson.TrackingId = GetTrackingId(process);
        processJson.ProcessType = Enum.Parse<ProcessTypeJson>(GetAttribute(process, "ProcessType"));

        foreach (var stage in Children(process, "Stages", "Stage"))
        {
            processJson.Stages.Add(ToStage(stage));
        }
    }

    private static StageJson ToStage(XElement stage)
    {
        var stageJson = new StageJson
        {
            TrackingId = GetTrackingId(stage),
            StageType = Enum.Parse<StageTypeJson>(GetAttribute(stage, "StageType") + StageTypeSuffix),
        };

        foreach (var phase in Children(stage, "Phases", "Phase"))
        {
            var operationGroup = new OperationGroupJson();
            foreach (var operationSequence in Children(phase, "OperationSequences", "OperationSequence"))
            {
                operationGroup.OperationSequences.Add(ToOperationSequence(operationSequence));
            }

            stageJson.OperationGroups.Add(operationGroup);
        }

        return stageJson;
    }

    // TODO in next pr
    private static OperationSequenceJson ToOperationSequence(XElement operationSequence) => new();

    private static MaterialPortionJson ToMaterial(XElement chemical)
    {
        var amount = chemical.Element("MassAmount") ?? chemical.Element("VolumeAmount");
        var massAmount = chemical.Element("MassAmount") ?? amount?.Element("MassAmount");
        var volumeAmount = chemical.Element("VolumeAmount") ?? amount?.Element("VolumeAmount");

        return new MaterialPortionJson
        {
            TrackingId = GetTrackingId(chemical),
            Name = GetAttribute(chemical, "Name"),
            Role = ChemicalRoles.TryGetValue(GetAttribute(chemical, "Role"), out var role) ? role : MaterialPortionRoleJson.Other,
            LotNumber = GetAttribute(chemical, "LotNumber"),
            Density = ToUnitValue(amount?.Element("Density"), JsonUnits.DensityUnits) ?? ToDensity(massAmount, volumeAmount),
            Quantity = { Design = ToUnitValue(amount, JsonUnits.ChemicalAmountUnits) },
        };
    }

    private static UnitValueJson? ToDensity(XElement? massAmount, XElement? volumeAmount)
    {
        var mass = ToUnitValue(massAmount, JsonUnits.ChemicalAmountUnits);
        var volume = ToUnitValue(volumeAmount, JsonUnits.ChemicalAmountUnits);
        if (mass is null || volume is null || mass.Value <= 0 || volume.Value <= 0)
        {
            return null;
        }

        return new UnitValueJson
        {
            Value = mass.Value * JsonUnits.MassInGrams[mass.Unit] / (volume.Value * JsonUnits.VolumeInMilliliters[volume.Unit]),
            Unit = JsonUnits.CalculatedDensityUnit,
        };
    }

    private static UnitValueJson? ToUnitValue(XElement? parameter, IReadOnlyDictionary<string, SchemaUnit> units)
    {
        var value = parameter?.Attribute("Value")?.Value;
        var unit = parameter?.Attribute("Unit")?.Value;
        if (value is null || unit is null)
        {
            return null;
        }

        var jsonUnit = units[unit];
        return new UnitValueJson
        {
            Value = XmlConvert.ToDouble(value) * jsonUnit.Factor,
            Unit = jsonUnit.Unit,
        };
    }

    private static IEnumerable<XElement> Children(XElement parent, string collectionName, string itemName) =>
        parent.Element(collectionName)?.Elements(itemName) ?? Array.Empty<XElement>();

    private static Guid GetTrackingId(XElement element) =>
        Guid.TryParse(element.Attribute("TrackingId")?.Value, out var trackingId) ? trackingId : Guid.NewGuid();

    private static string GetAttribute(XElement element, string name) =>
        element.Attribute(name)?.Value ?? string.Empty;
}
