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

        var settings = new XmlWriterSettings
        {
            Async = true,
            Indent = true,
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            CloseOutput = false,
        };

        using var writer = XmlWriter.Create(output, settings);
        await writer.WriteStartDocumentAsync();
        await writer.WriteStartElementAsync(null, "Experiment", null);
        await WriteExperimentAttributes(writer, experiment, times);

        await WriteProcess(writer, experiment.Process, startedStages, times, cancellationToken);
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
        await WriteAttribute(writer, "SchemaVersion", SchemaVersion);
        await WriteAttribute(writer, "UniqueElnId", experiment.UniqueElnId);
        await WriteOptionalAttribute(writer, "Name", experiment.Name);
        await WriteOptionalAttribute(writer, "Suffix", experiment.Suffix);
        await WriteOptionalAttribute(writer, "User", experiment.User);
        await WriteOptionalAttribute(writer, "Project", experiment.Project);
        await WriteAttribute(writer, "TrackingId", XmlValues.TrackingId(experiment.TrackingId));
        await WriteOptionalAttribute(writer, "StartTimeUTC", times.Start);
        await WriteOptionalAttribute(writer, "CompletionTimeUTC", times.Completion);
        await WriteOptionalAttribute(writer, "TimeZone", experiment.TimeZone);
        await WriteAttribute(writer, "Application", Application);
        await WriteAttribute(writer, "ExperimentStatus", ExperimentStatus);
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
        CancellationToken cancellationToken)
    {
        await writer.WriteStartElementAsync(null, "Process", null);
        await WriteAttribute(writer, "ProcessType", process.ProcessType.ToString());
        await WriteAttribute(writer, "TrackingId", XmlValues.TrackingId(process.TrackingId));

        await writer.WriteStartElementAsync(null, "Stages", null);
        foreach (var (stage, phases) in startedStages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteStage(writer, stage, phases, times);
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    private static async Task WriteStage(XmlWriter writer, StageJson stage, List<StartedPhase> phases, ExperimentTimes times)
    {
        await writer.WriteStartElementAsync(null, "Stage", null);
        await WriteAttribute(writer, "StageType", GetStageTypeName(stage.StageType));
        await WriteAttribute(writer, "TrackingId", XmlValues.TrackingId(stage.TrackingId));

        await writer.WriteStartElementAsync(null, "Phases", null);
        for (var index = 0; index < phases.Count; index++)
        {
            await WritePhase(writer, phases[index], index + 1, times);
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    private static async Task WritePhase(XmlWriter writer, StartedPhase phase, int phaseNumber, ExperimentTimes times)
    {
        var (group, start, completion) = phase;

        await writer.WriteStartElementAsync(null, "Phase", null);
        await WriteAttribute(writer, "Name", $"Phase {phaseNumber}");
        await WriteAttribute(writer, "StartTimeUTC", XmlValues.FormatDateTime(start));
        await WriteAttribute(writer, "StartTimeRelative", XmlValues.FormatDuration(times.RelativeTo(start)));
        await WriteAttribute(writer, "CompletionTimeUTC", XmlValues.FormatDateTime(completion));
        await WriteAttribute(writer, "CompletionTimeRelative", XmlValues.FormatDuration(times.RelativeTo(completion)));
        await WriteAttribute(writer, "CompletionStatus", CompletionStatusSucceeded);
        await WriteAttribute(writer, "TrackingId", Guid.NewGuid().ToString());

        await writer.WriteStartElementAsync(null, "TrendValues", null);
        await writer.WriteEndElementAsync();

        await writer.WriteStartElementAsync(null, "OperationSequences", null);
        foreach (var _ in group.OperationSequences)
        {
            await writer.WriteStartElementAsync(null, "OperationSequence", null);
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChemicals(XmlWriter writer, IList<MaterialPortionJson> materials)
    {
        if (materials.Count == 0)
        {
            return;
        }

        await writer.WriteStartElementAsync(null, "Chemicals", null);
        foreach (var material in materials)
        {
            await WriteChemical(writer, material);
        }

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChemical(XmlWriter writer, MaterialPortionJson material)
    {
        await writer.WriteStartElementAsync(null, "Chemical", null);
        await WriteAttribute(writer, "Name", material.Name);
        if (ChemicalRoles.TryGetValue(material.Role, out var role))
        {
            await WriteAttribute(writer, "Role", role);
        }

        await WriteOptionalAttribute(writer, "LotNumber", material.LotNumber);
        await WriteAttribute(writer, "TrackingId", XmlValues.TrackingId(material.TrackingId));

        await WriteChemicalAmount(writer, material.Quantity.Actual ?? material.Quantity.Design, material.Density);

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteChemicalAmount(XmlWriter writer, UnitValueJson? amount, UnitValueJson? density)
    {
        var isVolume = amount is not null && XmlValues.IsVolumeUnit(amount.Unit);

        await writer.WriteStartElementAsync(null, isVolume ? "VolumeAmount" : "MassAmount", null);
        if (amount is not null && (isVolume || XmlValues.IsMassUnit(amount.Unit)))
        {
            await WriteAttribute(writer, "Value", XmlValues.FormatDouble(amount.Value));
            await WriteAttribute(writer, "Unit", amount.Unit);

            if (density is not null && XmlValues.DensityUnit(density.Unit) is { } densityUnit)
            {
                await writer.WriteStartElementAsync(null, "Density", null);
                await WriteAttribute(writer, "Value", XmlValues.FormatDouble(density.Value));
                await WriteAttribute(writer, "Unit", densityUnit);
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

        await writer.WriteStartElementAsync(null, "EquipmentCollection", null);
        foreach (var item in equipment)
        {
            await writer.WriteStartElementAsync(null, "Equipment", null);
            await WriteAttribute(writer, "Name", string.IsNullOrWhiteSpace(item.Model) ? item.Category.ToString() : item.Model);
            await WriteOptionalAttribute(writer, "SerialNumber", item.SerialNumber);
            await WriteOptionalAttribute(writer, "Description", (item as EquipmentInstanceJson)?.Description);
            await WriteAttribute(writer, "TrackingId", XmlValues.TrackingId(item.TrackingId));
            await writer.WriteEndElementAsync();
        }

        await writer.WriteEndElementAsync();
    }

    /// <summary>
    /// Gets the equipment of all stages, equipment used in several stages is listed once.
    /// </summary>
    private static List<EquipmentJson> GetDistinctEquipment(IEnumerable<StageJson> stages)
    {
        var trackingIds = new HashSet<Guid>();
        var equipment = new List<EquipmentJson>();
        foreach (var item in stages.SelectMany(stage => stage.EquipmentCollection))
        {
            if (item.TrackingId == Guid.Empty || trackingIds.Add(item.TrackingId))
            {
                equipment.Add(item);
            }
        }

        return equipment;
    }

    private static async Task WriteTrends(XmlWriter writer, Stream experimentJsonWithTrends, CancellationToken cancellationToken)
    {
        await writer.WriteStartElementAsync(null, "Trends", null);
        await ExperimentJsonSerializer.ReadTrends(experimentJsonWithTrends, async (_, trend) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WriteTrend(writer, trend);
        });

        await writer.WriteEndElementAsync();
    }

    private static async Task WriteTrend(XmlWriter writer, TrendJson trend)
    {
        await writer.WriteStartElementAsync(null, "Trend", null);
        await WriteOptionalAttribute(writer, "Name", trend.Name);
        await WriteOptionalAttribute(writer, "Unit", trend.Unit);
        await WriteAttribute(writer, "StartTimeUTC", XmlValues.FormatDateTime(trend.StartTimeUtc));

        foreach (var value in trend.Values)
        {
            await writer.WriteStartElementAsync(null, "V", null);
            await WriteAttribute(writer, "T", XmlValues.FormatTrendTime(value.RelativeTime));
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

    private static Task WriteAttribute(XmlWriter writer, string name, string value) =>
        writer.WriteAttributeStringAsync(null, name, null, value);

    private static async Task WriteOptionalAttribute(XmlWriter writer, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            await WriteAttribute(writer, name, value);
        }
    }

    private static async Task WriteOptionalAttribute(XmlWriter writer, string name, DateTime? value)
    {
        if (value is { } time)
        {
            await WriteAttribute(writer, name, XmlValues.FormatDateTime(time));
        }
    }
}
