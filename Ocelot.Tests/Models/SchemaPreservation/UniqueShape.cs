using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a new unique column.</summary>
public class UniqueShape : OldShape {
    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }

    /// <summary>Constrained added value.</summary>
    [Unique]
    public string Added { get; set; }
}
