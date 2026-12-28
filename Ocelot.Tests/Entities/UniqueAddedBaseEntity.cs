using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity before unique properties are added to it
/// </summary>
[Table("uniqueaddedentity")]
public class UniqueAddedBaseEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }
}
