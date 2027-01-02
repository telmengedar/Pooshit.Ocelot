namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// read access to the first whole number of a sample row
/// </summary>
public interface ISampleRow {

    /// <summary>
    /// first whole number
    /// </summary>
    int A { get; }
}
