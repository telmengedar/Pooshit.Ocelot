using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity before 64 bit enum properties are added to it
/// </summary>
[Table("wideenumentity")]
public class WideEnumBaseEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// name of the entity
    /// </summary>
    public string Name { get; set; }
}
