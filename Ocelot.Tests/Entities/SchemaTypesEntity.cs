using System;
using System.Numerics;
using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Tests.Models;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// every column type both SQLite and PostgreSQL create
/// </summary>
public class SchemaTypesEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// text column
    /// </summary>
    public string Text { get; set; }

    /// <summary>
    /// int column
    /// </summary>
    public int Int { get; set; }

    /// <summary>
    /// optionalint column
    /// </summary>
    public int? OptionalInt { get; set; }

    /// <summary>
    /// uint column
    /// </summary>
    public uint UInt { get; set; }

    /// <summary>
    /// optionaluint column
    /// </summary>
    public uint? OptionalUInt { get; set; }

    /// <summary>
    /// long column
    /// </summary>
    public long Long { get; set; }

    /// <summary>
    /// optionallong column
    /// </summary>
    public long? OptionalLong { get; set; }

    /// <summary>
    /// ulong column
    /// </summary>
    public ulong ULong { get; set; }

    /// <summary>
    /// optionalulong column
    /// </summary>
    public ulong? OptionalULong { get; set; }

    /// <summary>
    /// short column
    /// </summary>
    public short Short { get; set; }

    /// <summary>
    /// optionalshort column
    /// </summary>
    public short? OptionalShort { get; set; }

    /// <summary>
    /// ushort column
    /// </summary>
    public ushort UShort { get; set; }

    /// <summary>
    /// optionalushort column
    /// </summary>
    public ushort? OptionalUShort { get; set; }

    /// <summary>
    /// byte column
    /// </summary>
    public byte Byte { get; set; }

    /// <summary>
    /// optionalbyte column
    /// </summary>
    public byte? OptionalByte { get; set; }

    /// <summary>
    /// sbyte column
    /// </summary>
    public sbyte SByte { get; set; }

    /// <summary>
    /// optionalsbyte column
    /// </summary>
    public sbyte? OptionalSByte { get; set; }

    /// <summary>
    /// flag column
    /// </summary>
    public bool Flag { get; set; }

    /// <summary>
    /// optionalflag column
    /// </summary>
    public bool? OptionalFlag { get; set; }

    /// <summary>
    /// single column
    /// </summary>
    public float Single { get; set; }

    /// <summary>
    /// optionalsingle column
    /// </summary>
    public float? OptionalSingle { get; set; }

    /// <summary>
    /// double column
    /// </summary>
    public double Double { get; set; }

    /// <summary>
    /// optionaldouble column
    /// </summary>
    public double? OptionalDouble { get; set; }

    /// <summary>
    /// money column
    /// </summary>
    public decimal Money { get; set; }

    /// <summary>
    /// optionalmoney column
    /// </summary>
    public decimal? OptionalMoney { get; set; }

    /// <summary>
    /// huge column
    /// </summary>
    public BigInteger Huge { get; set; }

    /// <summary>
    /// optionalhuge column
    /// </summary>
    public BigInteger? OptionalHuge { get; set; }

    /// <summary>
    /// moment column
    /// </summary>
    public DateTime Moment { get; set; }

    /// <summary>
    /// optionalmoment column
    /// </summary>
    public DateTime? OptionalMoment { get; set; }

    /// <summary>
    /// span column
    /// </summary>
    public TimeSpan Span { get; set; }

    /// <summary>
    /// optionalspan column
    /// </summary>
    public TimeSpan? OptionalSpan { get; set; }

    /// <summary>
    /// token column
    /// </summary>
    public Guid Token { get; set; }

    /// <summary>
    /// optionaltoken column
    /// </summary>
    public Guid? OptionalToken { get; set; }

    /// <summary>
    /// byteenum column
    /// </summary>
    public ByteBackedEnum ByteEnum { get; set; }

    /// <summary>
    /// optionalbyteenum column
    /// </summary>
    public ByteBackedEnum? OptionalByteEnum { get; set; }

    /// <summary>
    /// intenum column
    /// </summary>
    public TestEnum IntEnum { get; set; }

    /// <summary>
    /// optionalintenum column
    /// </summary>
    public TestEnum? OptionalIntEnum { get; set; }

    /// <summary>
    /// longenum column
    /// </summary>
    public LongBackedEnum LongEnum { get; set; }

    /// <summary>
    /// optionallongenum column
    /// </summary>
    public LongBackedEnum? OptionalLongEnum { get; set; }

    /// <summary>
    /// ulongenum column
    /// </summary>
    public UlongBackedEnum ULongEnum { get; set; }

    /// <summary>
    /// optionalulongenum column
    /// </summary>
    public UlongBackedEnum? OptionalULongEnum { get; set; }

    /// <summary>
    /// release column
    /// </summary>
    public Version Release { get; set; }

    /// <summary>
    /// blob column
    /// </summary>
    public byte[] Blob { get; set; }

    /// <summary>
    /// weights column
    /// </summary>
    public float[] Weights { get; set; }

    /// <summary>
    /// sizedweights column
    /// </summary>
    [Size(3)]
    public float[] SizedWeights { get; set; }
}
