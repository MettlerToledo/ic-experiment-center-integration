// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Equipments;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Operations;

namespace MettlerToledo.Labs.Experiments.Converters.Xml;

/// <summary>
/// Determines the experiment and phase times from the times recorded in the experiment.
/// </summary>
internal sealed class ExperimentTimes
{
    private ExperimentTimes(DateTime? start, DateTime? completion)
    {
        Start = start;
        Completion = completion;
    }

    /// <summary>
    /// The start time of the experiment.
    /// </summary>
    public DateTime? Start { get; }

    /// <summary>
    /// The completion time of the experiment, otherwise the latest time recorded in the experiment.
    /// </summary>
    public DateTime? Completion { get; }

    public static ExperimentTimes From(ExperimentJson experiment)
    {
        var stages = experiment.Process.Stages;
        var startTimes = stages
            .Select(stage => stage.StartTimeUtc)
            .Concat(stages.SelectMany(GetOperations).Select(operation => operation.StartTimeUtc))
            .Concat(stages.SelectMany(GetOccupations).Select(occupation => occupation.StartTimeUtc))
            .Concat(stages.SelectMany(GetOccupations).SelectMany(occupation => occupation.Trends).Select(trend => (DateTime?)trend.StartTimeUtc))
            .ToList();
        var completionTimes = stages
            .Select(stage => stage.CompletionTimeUtc)
            .Concat(stages.SelectMany(GetOperations).Select(operation => operation.CompletionTimeUtc))
            .Concat(stages.SelectMany(GetOccupations).Select(occupation => occupation.ReleaseTimeUtc))
            .ToList();

        var completion = ToUtc(experiment.CompletionTimeUtc) ?? Latest(completionTimes) ?? Latest(startTimes);
        var start = ToUtc(experiment.StartTimeUtc) ?? Earliest(startTimes) ?? Earliest(completionTimes) ?? completion;

        return new ExperimentTimes(start, completion);
    }

    /// <summary>
    /// Gets the start and completion time of a phase, the times of its operations, otherwise of its stage, otherwise of the experiment.
    /// </summary>
    public (DateTime Start, DateTime Completion) GetPhaseTimes(StageJson stage, OperationGroupJson group)
    {
        var operations = group.OperationSequences.SelectMany(sequence => sequence.Operations).ToList();

        var start = Earliest(operations.Select(operation => operation.StartTimeUtc)) ?? ToUtc(stage.StartTimeUtc) ?? Start;
        var completion = Latest(operations.Select(operation => operation.CompletionTimeUtc)) ?? ToUtc(stage.CompletionTimeUtc) ?? Completion;

        if (start is not { } phaseStart || completion is not { } phaseCompletion)
        {
            throw new InvalidOperationException("The experiment has no start or completion time.");
        }

        return (phaseStart, phaseCompletion < phaseStart ? phaseStart : phaseCompletion);
    }

    /// <summary>
    /// Gets the time relative to the experiment start, times before the start are written as zero.
    /// </summary>
    public TimeSpan RelativeTo(DateTime time) =>
        Start is { } start && time > start ? time - start : TimeSpan.Zero;

    private static IEnumerable<OperationJson> GetOperations(StageJson stage) =>
        stage.OperationGroups
            .SelectMany(group => group.OperationSequences)
            .SelectMany(sequence => sequence.Operations);

    private static IEnumerable<OccupationJson> GetOccupations(StageJson stage) =>
        stage.EquipmentCollection
            .OfType<InstrumentJson>()
            .SelectMany(instrument => instrument.Zones)
            .SelectMany(zone => zone.Occupations);

    private static DateTime? Earliest(IEnumerable<DateTime?> times) => Recorded(times).Min();

    private static DateTime? Latest(IEnumerable<DateTime?> times) => Recorded(times).Max();

    private static IEnumerable<DateTime?> Recorded(IEnumerable<DateTime?> times) =>
        times.Where(time => time is { } value && value != default).Select(ToUtc);

    private static DateTime? ToUtc(DateTime? time) =>
        time is { } value ? XmlValues.ToUtc(value) : null;
}
