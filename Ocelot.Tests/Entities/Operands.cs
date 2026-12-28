using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// row of values to combine in predicates
/// </summary>
public class Operands {

    /// <summary>
    /// id
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// first number
    /// </summary>
    public int A { get; set; }

    /// <summary>
    /// second number, always positive
    /// </summary>
    public int B { get; set; }

    /// <summary>
    /// third number, never zero
    /// </summary>
    public int C { get; set; }

    /// <summary>
    /// first flag
    /// </summary>
    public bool Flag { get; set; }

    /// <summary>
    /// second flag
    /// </summary>
    public bool Other { get; set; }

    /// <summary>
    /// lower case name
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// optional flag, left empty by the stored rows
    /// </summary>
    public bool? Maybe { get; set; }
}
