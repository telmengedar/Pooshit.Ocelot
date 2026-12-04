using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a new composite unique constraint.</summary>
public class CompositeUniqueShape {
    /// <summary>Mapped identifier.</summary>
    [Unique("requested")]
    public long Id { get; set; }

    /// <summary>Otherwise safe nullable addition.</summary>
    [Unique("requested")]
    public string Partial { get; set; }
}
