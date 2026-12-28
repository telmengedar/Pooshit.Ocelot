using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// <see cref="SmallIntegerEntity"/> after its short value was widened to an int
/// </summary>
[Table("smallintegerentity")]
public class WidenedSmallIntegerEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// widened value
    /// </summary>
    public int Short { get; set; }

    /// <summary>
    /// byte value
    /// </summary>
    public byte Byte { get; set; }

    /// <summary>
    /// signed byte value
    /// </summary>
    public sbyte SByte { get; set; }

    /// <summary>
    /// unsigned short value
    /// </summary>
    public ushort UShort { get; set; }

    /// <summary>
    /// character value
    /// </summary>
    public char Char { get; set; }
}
