using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity after unique properties were added to it
/// </summary>
[Table("uniqueaddedentity")]
public class UniqueAddedEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// column with an unnamed unique constraint
    /// </summary>
    [Unique]
    public string Slug { get; set; }

    /// <summary>
    /// column with a named unique constraint
    /// </summary>
    [Unique("uq_uniqueaddedentity_url")]
    public string Url { get; set; }

    /// <summary>
    /// first column of a combined unique constraint, also unique on its own
    /// </summary>
    [Unique, Unique("pair")]
    public string Region { get; set; }

    /// <summary>
    /// second column of a combined unique constraint
    /// </summary>
    [Unique("pair")]
    public string Code { get; set; }
}
