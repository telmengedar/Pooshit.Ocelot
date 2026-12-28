using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table before the model changes
/// </summary>
[Table("schemachange")]
public class SchemaChangeBaseEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// kept column
    /// </summary>
    public string Kept { get; set; }

    /// <summary>
    /// widened column
    /// </summary>
    public int Widened { get; set; }

    /// <summary>
    /// first column
    /// </summary>
    [Index("reindexed")]
    public string First { get; set; }

    /// <summary>
    /// second column
    /// </summary>
    public string Second { get; set; }

    /// <summary>
    /// third column
    /// </summary>
    [Index("dropped")]
    public string Third { get; set; }

    /// <summary>
    /// typed column
    /// </summary>
    [Index("Typed")]
    public string Typed { get; set; }

    /// <summary>
    /// droppedunique column
    /// </summary>
    [Column("DroppedUnique")]
    [Unique]
    public string DroppedUnique { get; set; }

    /// <summary>
    /// newunique column
    /// </summary>
    public string NewUnique { get; set; }

    /// <summary>
    /// label column
    /// </summary>
    [DefaultValue("old")]
    public string Label { get; set; }

    /// <summary>
    /// required column
    /// </summary>
    public string Required { get; set; }

    /// <summary>
    /// removed column
    /// </summary>
    public string Removed { get; set; }
}
