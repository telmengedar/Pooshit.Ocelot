using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a new primary-key column.</summary>
public class PrimaryShape : OldShape {
    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }

    /// <summary>Constrained added value.</summary>
    [PrimaryKey]
    public long Added { get; set; }
}
