using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// unique shapes
/// </summary>
public class SchemaUniqueEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// single column
    /// </summary>
    [Unique]
    [Index("single")]
    public string Single { get; set; }

    /// <summary>
    /// named column
    /// </summary>
    [Unique("named_single")]
    public string Named { get; set; }

    /// <summary>
    /// left column
    /// </summary>
    [Unique("pair")]
    public string Left { get; set; }

    /// <summary>
    /// right column
    /// </summary>
    [Unique("pair")]
    public int Right { get; set; }

    /// <summary>
    /// third column
    /// </summary>
    [Unique("pair_reverse")]
    public int Third { get; set; }

    /// <summary>
    /// fourth column
    /// </summary>
    [Unique("pair_reverse")]
    public int Fourth { get; set; }

    /// <summary>
    /// fifth column
    /// </summary>
    [Unique]
    [Unique("shared")]
    public int Fifth { get; set; }

    /// <summary>
    /// sixth column
    /// </summary>
    [Unique("shared")]
    public int Sixth { get; set; }

    /// <summary>
    /// mixed column
    /// </summary>
    [Column("MixedCase")]
    [Unique("mixed")]
    public string Mixed { get; set; }
}
