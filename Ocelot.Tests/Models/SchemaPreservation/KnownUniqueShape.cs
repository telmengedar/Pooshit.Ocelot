using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting uniqueness on a known column.</summary>
public class KnownUniqueShape {
    /// <summary>Mapped identifier.</summary>
    [Unique]
    public long Id { get; set; }

    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }
}
