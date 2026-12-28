using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity with nullable 64 bit enum properties
/// </summary>
[Table("wideenumentity")]
public class NullableWideEnumEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// name of the entity
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// flags backed by a long
    /// </summary>
    public LongBackedEnum? Rights { get; set; }

    /// <summary>
    /// flags backed by a ulong
    /// </summary>
    public UlongBackedEnum? Mask { get; set; }
}
