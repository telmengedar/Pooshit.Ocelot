using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting a required column without a default.</summary>
public class RequiredShape : OldShape {
    /// <summary>Otherwise safe nullable addition.</summary>
    public string Partial { get; set; }

    /// <summary>Required added value.</summary>
    [NotNull]
    public string Required { get; set; }
}
