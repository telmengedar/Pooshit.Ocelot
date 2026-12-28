using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity with properties whose values exceed the range of the column type created for them, and one which fits
/// </summary>
[Table("rangeexceedingentity")]
public class RangeExceedingEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// unsigned 32 bit number
    /// </summary>
    public uint Count { get; set; }

    /// <summary>
    /// optional unsigned 32 bit number
    /// </summary>
    public uint? Optional { get; set; }

    /// <summary>
    /// unsigned 16 bit number
    /// </summary>
    public ushort Port { get; set; }

    /// <summary>
    /// character
    /// </summary>
    public char Letter { get; set; }

    /// <summary>
    /// unsigned 64 bit number
    /// </summary>
    public ulong Total { get; set; }

    /// <summary>
    /// flags backed by a long
    /// </summary>
    public LongBackedEnum Rights { get; set; }

    /// <summary>
    /// flags backed by a ulong
    /// </summary>
    public UlongBackedEnum Mask { get; set; }

    /// <summary>
    /// number fitting the column type created for it
    /// </summary>
    public int Plain { get; set; }

    /// <summary>
    /// number filling the column type created for it
    /// </summary>
    public long Big { get; set; }

    /// <summary>
    /// enum whose range the column type created for it holds
    /// </summary>
    public UshortBackedEnum Level { get; set; }
}
