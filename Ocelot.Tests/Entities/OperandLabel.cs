namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// label of a number, sharing no column with <see cref="Operands"/>
/// </summary>
public class OperandLabel {

    /// <summary>
    /// number the label belongs to
    /// </summary>
    public int Number { get; set; }

    /// <summary>
    /// text of the label
    /// </summary>
    public string Label { get; set; }
}
