using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity with all types stored as two byte integers
/// </summary>
[Table("smallintegerentity")]
public class SmallIntegerEntity {

    /// <summary>
    /// primary key
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// short value
    /// </summary>
    public short Short { get; set; }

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
