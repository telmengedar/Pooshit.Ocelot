namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a known-column nullability change.</summary>
public class NullabilityShape {
    /// <summary>Mapped identifier.</summary>
    public long? Id { get; set; }

    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }
}
