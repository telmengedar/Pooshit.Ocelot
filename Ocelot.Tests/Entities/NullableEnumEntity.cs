using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity after enum properties were added to it
/// </summary>
[Table("nullableenumentity")]
public class NullableEnumEntity {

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
    /// nullable enum backed by an int
    /// </summary>
    public TestEnum? Mood { get; set; }

    /// <summary>
    /// nullable enum backed by a byte
    /// </summary>
    public ByteBackedEnum? Kind { get; set; }

    /// <summary>
    /// mandatory enum backed by a byte
    /// </summary>
    [DefaultValue(0)]
    public ByteBackedEnum Rank { get; set; }
}
