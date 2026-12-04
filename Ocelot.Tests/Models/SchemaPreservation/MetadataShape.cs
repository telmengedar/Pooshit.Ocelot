using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model requesting existing ordered index and unique metadata.</summary>
public class MetadataShape {
    /// <summary>Mapped identifier.</summary>
    [Index("ordered"), Unique("pair")]
    public long Id { get; set; }

    /// <summary>Newer stored value.</summary>
    [Index("ordered"), Unique("pair")]
    public string Future { get; set; }
}
