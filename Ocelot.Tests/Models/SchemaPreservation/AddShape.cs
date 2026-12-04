using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model containing ordinary nullable and default-backed additions.</summary>
public class AddShape : OldShape {
    /// <summary>Nullable added value.</summary>
    public string Optional { get; set; }

    /// <summary>Required added value.</summary>
    [NotNull, DefaultValue("added-default")]
    public string Required { get; set; }
}
