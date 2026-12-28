namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// number with a conversion operator of its own
/// </summary>
public readonly struct Ratio {

    /// <summary>
    /// creates a new <see cref="Ratio"/>
    /// </summary>
    /// <param name="value">value of the ratio</param>
    public Ratio(int value) {
        Value = value;
    }

    /// <summary>
    /// value of the ratio
    /// </summary>
    public int Value { get; }

    /// <summary>
    /// converts a percentage into a ratio
    /// </summary>
    /// <param name="percent">percentage</param>
    public static explicit operator Ratio(int percent) {
        return new(percent / 100);
    }
}
