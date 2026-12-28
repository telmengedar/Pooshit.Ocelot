using Pooshit.Ocelot.Entities.Attributes;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// table name with upper case characters
/// </summary>
[Table("SchemaMixedCase")]
public class SchemaMixedCaseEntity {

    /// <summary>
    /// id column
    /// </summary>
    [PrimaryKey]
    [AutoIncrement]
    public long Id { get; set; }

    /// <summary>
    /// name column
    /// </summary>
    [Index("name")]
    [Unique]
    public string Name { get; set; }
}
