using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table which tests let differ from the model in exactly one property
/// </summary>
public class SchemaSingleChangeEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// first index column
    /// </summary>
    [Index("pair")]
    public string First { get; set; }

    /// <summary>
    /// second index column
    /// </summary>
    [Index("pair")]
    public string Second { get; set; }

    /// <summary>
    /// column with a default
    /// </summary>
    [DefaultValue("x")]
    public string Label { get; set; }

    /// <summary>
    /// mandatory column
    /// </summary>
    [NotNull]
    public string Required { get; set; }
}
