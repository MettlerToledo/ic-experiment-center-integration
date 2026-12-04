// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Equipments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Trends;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Converts experiments to the XML format
/// the experiment, its process with the stages, the materials as chemicals, the equipment and the trends.
/// </summary>
public sealed class ExperimentXmlConverter : IExperimentXmlConverter
{
    private const string SchemaVersion = "3.0";
    private const string Application = "iControl";
    private const string ExperimentStatus = "Analyze";
    private const string CompletionStatusSucceeded = "Succeeded";
    private const string StageTypeSuffix = "Stage";
    private const string UnknownTypeName = "None";

    private static readonly Dictionary<MaterialPortionRoleJson, string> ChemicalRoles = new()
    {
        [MaterialPortionRoleJson.LimitingReactant] = "LimitingReagent",
        [MaterialPortionRoleJson.Reactant] = "Reagent",
        [MaterialPortionRoleJson.Catalyst] = "Catalyst",
        [MaterialPortionRoleJson.Solvent] = "Solvent",
        [MaterialPortionRoleJson.QuenchMaterial] = "QuenchMaterial",
        [MaterialPortionRoleJson.Intermediate] = "Intermediate",
        [MaterialPortionRoleJson.ByProduct] = "ByProduct",
        [MaterialPortionRoleJson.Product] = "Product",
        [MaterialPortionRoleJson.Other] = "Other",
    };

    private record struct StartedPhase(OperationGroupJson Group, DateTime Start, DateTime Completion);

    /// <inheritdoc />
    public async Task Convert(
        ExperimentJson experiment,
        Stream? experimentJsonWithTrends,
        Stream output,
        CancellationToken cancellationToken = default)
    {
        var times = ExperimentTimes.From(experiment);
        var startedStages = GetStartedStages(experiment.Process.Stages);
        var materials = GetMaterials(experiment.Materials);

        var settings = new XmlWriterSettings
        {
            Async = true,
            Indent = true,
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            CloseOutput = false,
        };

        using var writer = XmlWriter.Create(output, settings);
        await writer.WriteStartDocumentAsync();
        await writer.WriteStartElementAsync("Experiment");
        await WriteExperimentAttributes(writer, experiment, times);

        await WriteProcess(writer, experiment.Process, startedStages, times, materials, cancellationToken);
        await WriteChemicals(writer, experiment.Materials);
        await WriteEquipment(writer, startedStages.Select(started => started.Stage));

        if (experimentJsonWithTrends is not null)
        {
            await WriteTrends(writer, experimentJsonWithTrends, cancellationToken);
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndDocumentAsync();
        await writer.FlushAsync();
    }

    private static async Task WriteExperimentAttributes(XmlWriter writer, ExperimentJson experiment, ExperimentTimes times)
    {
        await writer.WriteAttribute("SchemaVersion", SchemaVersion);
        await writer.WriteAttribute("UniqueElnId", experiment.UniqueElnId);
        await writer.WriteOptionalAttribute("Name", experiment.Name);
        await writer.WriteOptionalAttribute("Suffix", experiment.Suffix);
        await writer.WriteOptionalAttribute("User", experiment.User);
        await writer.WriteOptionalAttribute("Project", experiment.Project);
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(experiment.TrackingId));
        await writer.WriteOptionalAttribute("StartTimeUTC", times.Start);
        await writer.WriteOptionalAttribute("CompletionTimeUTC", times.Completion);
        await writer.WriteOptionalAttribute("TimeZone", experiment.TimeZone);
        await writer.WriteAttribute("Application", Application);
        await writer.WriteAttribute("ExperimentStatus", ExperimentStatus);
    }

    /// <summary>
    /// Gets the stages and phases that started, stages and phases that never started are not exported.
    /// </summary>
    private static List<(StageJson Stage, List<StartedPhase> Phases)> GetStartedStages(IEnumerable<StageJson> stages)
    {
        var startedStages = new List<(StageJson Stage, List<StartedPhase> Phases)>();
        foreach (var stage in stages)
        {
            var groups = stage.OperationGroups.Count > 0 ? stage.OperationGroups : new[] { new OperationGroupJson() };

            var phases = new List<StartedPhase>();
            foreach (var group in groups)
            {
                if (ExperimentTimes.GetPhaseTimes(stage, group) is { } phaseTimes)
                {
                    phases.Add(new StartedPhase(group, phaseTimes.Start, phaseTimes.Completion));
                }
            }

            if (phases.Count > 0)
            {
                startedStages.Add((stage, phases));
            }
        }

        return startedStages;
    }

    private static async Task WriteProcess(
        XmlWriter writer,
        ProcessJson process,
        List<(StageJson Stage, List<StartedPhase> Phases)> startedStages,
        ExperimentTimes times,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials,
        CancellationToken cancellationToken)
    {
        await writer.WriteStartElementAsync("Process");
        await writer.WriteAttribute("ProcessType", process.ProcessType.ToString());
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(process.TrackingId));

        await writer.WriteStartElementAsync("Stages");
        foreach (var (stage, phases) in startedStages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteStage(writer, stage, phases, times, materials);
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    private static async Task WriteStage(
        XmlWriter writer,
        StageJson stage,
        List<StartedPhase> phases,
        ExperimentTimes times,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials)
    {
        await writer.WriteStartElementAsync("Stage");
        await writer.WriteAttribute("StageType", GetStageTypeName(stage.StageType));
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(stage.TrackingId));

        await writer.WriteStartElementAsync("Phases");
        for (var index = 0; index < phases.Count; index++)
        {
            await WritePhase(writer, phases[index], index + 1, times, materials);
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    private static async Task WritePhase(
        XmlWriter writer,
        StartedPhase phase,
        int phaseNumber,
        ExperimentTimes times,
        IReadOnlyDictionary<Guid, MaterialPortionJson> materials)
    {
        var (group, start, completion) = phase;

        await writer.WriteStartElementAsync("Phase");
        await writer.WriteAttribute("Name", $"Phase {phaseNumber}");
        await writer.WriteAttribute("StartTimeUTC", XmlValues.FormatDateTime(start));
        await writer.WriteAttribute("StartTimeRelative", XmlValues.FormatDuration(times.RelativeTo(start)));
        await writer.WriteAttribute("CompletionTimeUTC", XmlValues.FormatDateTime(completion));
        await writer.WriteAttribute("CompletionTimeRelative", XmlValues.FormatDuration(times.RelativeTo(completion)));
        await writer.WriteAttribute("CompletionStatus", CompletionStatusSucceeded);
        await writer.WriteAttribute("TrackingId", Guid.NewGuid().ToString());

        var operations = group.OperationSequences.SelectMany(sequence => sequence.Operations);
        await WriteNotes(writer, operations.OfType<ObservationOperationJson>());

        await writer.WriteEmptyElement("TrendValues");

        await writer.WriteStartElementAsync("OperationSequences");
        foreach (var sequence in group.OperationSequences)
        {
            await writer.WriteStartElementAsync("OperationSequence");
            foreach (var operation in sequence.Operations)
            {
                await OperationXmlWriter.Write(writer, operation, times, materials);
            }

            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    /// <summary>
    /// Writes the observations as notes of the phase.
    /// </summary>
    private static async Task WriteNotes(XmlWriter writer, IEnumerable<ObservationOperationJson> observations)
    {
        var notes = new List<(DateTime Time, string Text)>();
        foreach (var observation in observations)
        {
            if ((observation.ObservationTime ?? observation.StartTimeUtc) is { } time)
            {
                notes.Add((time, observation.Notes));
            }
        }

        if (notes.Count == 0)
        {
            return;
        }

        await writer.WriteStartElementAsync("Notes");
        foreach (var (time, text) in notes)
        {
            await writer.WriteStartElementAsync("Note");
            await writer.WriteAttribute("OccurrenceTimeUTC", XmlValues.FormatDateTime(time));
            await writer.WriteAttribute("Note", text);
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
    }

    /// <summary>
    /// Gets the materials by their tracking id, the operations reference the materials they use by it.
    /// </summary>
    private static Dictionary<Guid, MaterialPortionJson> GetMaterials(IEnumerable<MaterialPortionJson> materials)
    {
        var materialsByTrackingId = new Dictionary<Guid, MaterialPortionJson>();
        foreach (var material in materials)
        {
            if (material.TrackingId != Guid.Empty && !materialsByTrackingId.ContainsKey(material.TrackingId))
            {
                materialsByTrackingId.Add(material.TrackingId, material);
            }
        }

        return materialsByTrackingId;
    }

    private static async Task WriteChemicals(XmlWriter writer, IList<MaterialPortionJson> materials)
    {
        if (materials.Count == 0)
        {
            return;
        }

        await writer.WriteStartElementAsync("Chemicals");
        foreach (var material in materials)
        {
            await WriteChemical(writer, material);
        }

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChemical(XmlWriter writer, MaterialPortionJson material)
    {
        await writer.WriteStartElementAsync("Chemical");
        await writer.WriteAttribute("Name", material.Name);
        if (ChemicalRoles.TryGetValue(material.Role, out var role))
        {
            await writer.WriteAttribute("Role", role);
        }

        await writer.WriteOptionalAttribute("LotNumber", material.LotNumber);
        await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(material.TrackingId));

        await WriteChemicalAmount(writer, material.Quantity.Actual ?? material.Quantity.Design, material.Density);

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChemicalAmount(XmlWriter writer, UnitValueJson? amount, UnitValueJson? density)
    {
        var isVolume = amount is not null && XmlValues.IsVolumeUnit(amount.Unit);

        await writer.WriteStartElementAsync(isVolume ? "VolumeAmount" : "MassAmount");
        if (amount is not null && (isVolume || XmlValues.IsMassUnit(amount.Unit)))
        {
            await writer.WriteAttribute("Value", XmlValues.FormatDouble(amount.Value));
            await writer.WriteAttribute("Unit", amount.Unit);

            if (density is not null && XmlValues.DensityUnit(density.Unit) is { } densityUnit)
            {
                await writer.WriteStartElementAsync("Density");
                await writer.WriteAttribute("Value", XmlValues.FormatDouble(density.Value));
                await writer.WriteAttribute("Unit", densityUnit);
                await writer.WriteEndElementAsync();
            }
        }

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteEquipment(XmlWriter writer, IEnumerable<StageJson> stages)
    {
        var equipment = GetDistinctEquipment(stages);
        if (equipment.Count == 0)
        {
            return;
        }

        await writer.WriteStartElementAsync("EquipmentCollection");
        foreach (var item in equipment)
        {
            await writer.WriteStartElementAsync("Equipment");
            await writer.WriteAttribute("Name", string.IsNullOrWhiteSpace(item.Model) ? item.Category.ToString() : item.Model);
            await writer.WriteOptionalAttribute("SerialNumber", item.SerialNumber);
            await writer.WriteOptionalAttribute("Description", (item as EquipmentInstanceJson)?.Description);
            await writer.WriteAttribute("TrackingId", XmlValues.TrackingId(item.TrackingId));
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
    }

    /// <summary>
    /// Gets the equipment of all stages, equipment used in several stages is listed once.
    /// Every stage can have its own entry for the same instrument, the serial number tells that it is the same one.
    /// </summary>
    private static List<EquipmentJson> GetDistinctEquipment(IEnumerable<StageJson> stages)
    {
        var trackingIds = new HashSet<Guid>();
        var instruments = new HashSet<(string Model, string SerialNumber)>();
        var equipment = new List<EquipmentJson>();
        foreach (var item in stages.SelectMany(stage => stage.EquipmentCollection))
        {
            var isListed = (item.TrackingId != Guid.Empty && trackingIds.Contains(item.TrackingId)) ||
                (!string.IsNullOrWhiteSpace(item.SerialNumber) && instruments.Contains((item.Model, item.SerialNumber)));
            if (!isListed)
            {
                equipment.Add(item);
            }

            trackingIds.Add(item.TrackingId);
            instruments.Add((item.Model, item.SerialNumber));
        }

        return equipment;
    }

    private static async Task WriteTrends(XmlWriter writer, Stream experimentJsonWithTrends, CancellationToken cancellationToken)
    {
        await writer.WriteStartElementAsync("Trends");
        await ExperimentJsonSerializer.ReadTrends(experimentJsonWithTrends, async (_, trend) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteTrend(writer, trend);
        });

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteTrend(XmlWriter writer, TrendJson trend)
    {
        await writer.WriteStartElementAsync("Trend");
        await writer.WriteOptionalAttribute("Name", trend.Name);
        await writer.WriteOptionalAttribute("Unit", trend.Unit);
        await writer.WriteAttribute("StartTimeUTC", XmlValues.FormatDateTime(trend.StartTimeUtc));

        foreach (var value in trend.Values)
        {
            await writer.WriteStartElementAsync("V");
            await writer.WriteAttribute("T", XmlValues.FormatTrendTime(value.RelativeTime));
            await writer.WriteStringAsync(XmlValues.FormatDouble(value.Value));
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
    }

    private static string GetStageTypeName(StageTypeJson stageType)
    {
        if (stageType == StageTypeJson.Unknown)
        {
            return UnknownTypeName;
        }

        var name = stageType.ToString();
        return name.EndsWith(StageTypeSuffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - StageTypeSuffix.Length)
            : name;
    }
}
