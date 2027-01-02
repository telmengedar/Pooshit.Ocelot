using System.Numerics;
using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// row of values of differing number kinds
/// </summary>
public class Sample : ISampleRow {

    /// <summary>
    /// id
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// text
    /// </summary>
    public string Text { get; set; }

    /// <summary>
    /// fractional number
    /// </summary>
    public double Dbl { get; set; }

    /// <summary>
    /// exact fractional number
    /// </summary>
    public decimal Dec { get; set; }

    /// <summary>
    /// large whole number
    /// </summary>
    public long Big { get; set; }

    /// <summary>
    /// first whole number
    /// </summary>
    public int A { get; set; }

    /// <summary>
    /// second whole number, never zero
    /// </summary>
    public int B { get; set; }

    /// <summary>
    /// flags
    /// </summary>
    public SampleKind Kind { get; set; }

    /// <summary>
    /// optional whole number
    /// </summary>
    public int? Maybe { get; set; }

    /// <summary>
    /// optional large whole number
    /// </summary>
    public long? MaybeBig { get; set; }

    /// <summary>
    /// small unsigned number
    /// </summary>
    public byte Tiny { get; set; }

    /// <summary>
    /// flags to remove
    /// </summary>
    public SampleKind Mask { get; set; }

    /// <summary>
    /// single precision number
    /// </summary>
    public float Flt { get; set; }

    /// <summary>
    /// whole number without an upper bound
    /// </summary>
    public BigInteger Huge { get; set; }

    /// <summary>
    /// small signed number
    /// </summary>
    public short Small { get; set; }
}
