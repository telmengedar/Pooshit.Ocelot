using System;
using System.Numerics;
using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.CustomTypes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// column types only PostgreSQL creates
/// </summary>
public class SchemaPostgresTypesEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// letter column
    /// </summary>
    public char Letter { get; set; }

    /// <summary>
    /// optionalletter column
    /// </summary>
    public char? OptionalLetter { get; set; }

    /// <summary>
    /// ints column
    /// </summary>
    public Range<int> Ints { get; set; }

    /// <summary>
    /// longs column
    /// </summary>
    public Range<long> Longs { get; set; }

    /// <summary>
    /// days column
    /// </summary>
    public Range<DateTime> Days { get; set; }

    /// <summary>
    /// numbers column
    /// </summary>
    public Range<BigInteger> Numbers { get; set; }

    /// <summary>
    /// embedding column
    /// </summary>
    [Vector(3)]
    public float[] Embedding { get; set; }
}
