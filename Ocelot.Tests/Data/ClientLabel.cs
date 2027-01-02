namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// value built by a constructor computed in C#
/// </summary>
public class ClientLabel {

    /// <summary>
    /// creates a new <see cref="ClientLabel"/>
    /// </summary>
    /// <param name="value">value to format</param>
    public ClientLabel(object value) {
        Text = ClientCalls.Format(value);
    }

    /// <summary>
    /// formatted value
    /// </summary>
    public string Text { get; }
}
