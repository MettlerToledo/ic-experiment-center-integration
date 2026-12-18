// Copyright © 2025-2026 METTLER TOLEDO. All rights reserved.

using System;
using System.Collections.Generic;
using System.Xml.Linq;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Materials;
using MettlerToledo.Labs.Experiments.Clients.Experiments.Units;

namespace MettlerToledo.Labs.Experiments.Converters.Xml.Import;

/// <summary>
/// The materials of a planned experiment and the material portions its operations use.
/// </summary>
internal sealed class PlannedMaterials
{
    private readonly IList<MaterialPortionJson> _materials;
    private readonly Dictionary<Guid, Chemical> _chemicals = new();

    public PlannedMaterials(IList<MaterialPortionJson> materials)
    {
        _materials = materials;
    }

    /// <summary>
    /// Adds the material of a chemical or substance.
    /// </summary>
    public void Add(MaterialPortionJson material)
    {
        _materials.Add(material);
        _chemicals[material.TrackingId] = new Chemical(material, material.Quantity.Design);
    }

    /// <summary>
    /// Returns the material portion an operation uses of the referenced chemical, null when the chemical is not in the file.
    /// </summary>
    public MaterialPortionReferenceJson? Use(XElement? chemicalReference, UnitValueJson? amount = null)
    {
        if (!Guid.TryParse(chemicalReference?.Attribute("TrackingId")?.Value, out var trackingId) ||
            !_chemicals.TryGetValue(trackingId, out var chemical))
        {
            return null;
        }

        var portion = chemical.Material;
        if (chemical.IsUsed)
        {
            portion = new MaterialPortionJson
            {
                TrackingId = Guid.NewGuid(),
                Name = chemical.Material.Name,
                Role = chemical.Material.Role,
                LotNumber = chemical.Material.LotNumber,
                Density = chemical.Material.Density,
                Quantity = { Design = chemical.Amount },
            };
            _materials.Add(portion);
        }

        chemical.IsUsed = true;
        if (amount is not null)
        {
            portion.Quantity.Design = amount;
        }

        return new MaterialPortionReferenceJson { TrackingId = portion.TrackingId };
    }

    private sealed class Chemical
    {
        public Chemical(MaterialPortionJson material, UnitValueJson? amount)
        {
            Material = material;
            Amount = amount;
        }

        public MaterialPortionJson Material { get; }

        public UnitValueJson? Amount { get; }

        public bool IsUsed { get; set; }
    }
}
