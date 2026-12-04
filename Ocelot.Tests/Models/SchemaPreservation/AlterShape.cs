namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a known-column type change.</summary>
public class AlterShape {
    /// <summary>Mapped identifier.</summary>
    public string Id { get; set; }

    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }
}
