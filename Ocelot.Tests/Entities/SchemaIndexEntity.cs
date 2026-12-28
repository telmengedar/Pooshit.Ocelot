using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// index shapes
/// </summary>
public class SchemaIndexEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// first column
    /// </summary>
    [Index("single")]
    [Index("multiple")]
    public string First { get; set; }

    /// <summary>
    /// second column
    /// </summary>
    [Index("multiple")]
    public int Second { get; set; }

    /// <summary>
    /// third column
    /// </summary>
    [Index("first_second_third")]
    public int Third { get; set; }

    /// <summary>
    /// userid column
    /// </summary>
    [Index("ByUser")]
    public long UserId { get; set; }

    /// <summary>
    /// created_at column
    /// </summary>
    [Index(null)]
    public long Created_At { get; set; }

    /// <summary>
    /// hashed column
    /// </summary>
    [Index("hashed", "hash")]
    public string Hashed { get; set; }

    /// <summary>
    /// tree column
    /// </summary>
    [Index("tree", "BTREE")]
    public string Tree { get; set; }

    /// <summary>
    /// weights column
    /// </summary>
    [Index("weights", "gin")]
    public float[] Weights { get; set; }

    /// <summary>
    /// longname column
    /// </summary>
    [Index("an_index_name_which_is_far_longer_than_the_identifier_limit_of_postgresql")]
    public string Longname { get; set; }
}
