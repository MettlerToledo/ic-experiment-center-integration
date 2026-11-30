// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;

namespace MettlerToledo.Labs.Experiments.Clients.Experiments.PublicApi;

/// <summary>
/// Describes an analytical data file (SPC / CSV) stored for an instrument run of an experiment stage.
/// </summary>
public class AnalyticalDataFileJson
{
    /// <summary>
    /// The id of the instrument run that produced the file.
    /// </summary>
    public Guid InstrumentRunId { get; set; }

    /// <summary>
    /// The id of the stage the file belongs to.
    /// </summary>
    public Guid StageId { get; set; }

    /// <summary>
    /// The instrument.
    /// </summary>
    public string Instrument { get; set; } = string.Empty;

    /// <summary>
    /// The data name.
    /// </summary>
    public string DataName { get; set; } = string.Empty;

    /// <summary>
    /// The media type of the file.
    /// </summary>
    public string ContentType { get; set; } = string.Empty;
}
