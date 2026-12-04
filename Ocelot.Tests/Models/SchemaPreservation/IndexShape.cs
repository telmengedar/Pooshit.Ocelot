using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a changed index type.</summary>
public class IndexShape {
    /// <summary>Mapped identifier.</summary>
    [Index("known", "hash")]
    public long Id { get; set; }

    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }
}
