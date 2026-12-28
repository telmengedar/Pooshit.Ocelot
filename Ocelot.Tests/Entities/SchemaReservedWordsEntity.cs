using System;
using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// columns named like sql keywords, indexed and unique
/// </summary>
public class SchemaReservedWordsEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// timestamp column
    /// </summary>
    [Index("timestamp")]
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// time column
    /// </summary>
    [Index("time")]
    public long Time { get; set; }

    /// <summary>
    /// order column
    /// </summary>
    [Unique]
    public string Order { get; set; }

    /// <summary>
    /// user column
    /// </summary>
    [Unique("usergroup")]
    [Index("usergroup")]
    public string User { get; set; }

    /// <summary>
    /// group column
    /// </summary>
    [Unique("usergroup")]
    [Index("usergroup")]
    public string Group { get; set; }

    /// <summary>
    /// offset column
    /// </summary>
    [Index("offset")]
    [Unique]
    public int Offset { get; set; }

    /// <summary>
    /// upper column
    /// </summary>
    [Column("UpperCase")]
    [Index("UpperIndex")]
    [Unique]
    public string Upper { get; set; }

    /// <summary>
    /// key column
    /// </summary>
    public string Key { get; set; }

    /// <summary>
    /// select column
    /// </summary>
    public bool Select { get; set; }
}
