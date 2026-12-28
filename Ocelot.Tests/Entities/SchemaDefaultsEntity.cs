using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// declared default values
/// </summary>
public class SchemaDefaultsEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// empty column
    /// </summary>
    [DefaultValue("")]
    public string Empty { get; set; }

    /// <summary>
    /// comma column
    /// </summary>
    [DefaultValue("a, b")]
    public string Comma { get; set; }

    /// <summary>
    /// words column
    /// </summary>
    [DefaultValue("two words")]
    [NotNull]
    public string Words { get; set; }

    /// <summary>
    /// number column
    /// </summary>
    [DefaultValue(5)]
    public int Number { get; set; }

    /// <summary>
    /// ratio column
    /// </summary>
    [DefaultValue(1.5)]
    public double Ratio { get; set; }

    /// <summary>
    /// flag column
    /// </summary>
    [DefaultValue(1)]
    public bool Flag { get; set; }

    /// <summary>
    /// required column
    /// </summary>
    [NotNull]
    public string Required { get; set; }
}
