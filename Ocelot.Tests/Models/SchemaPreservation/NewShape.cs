namespace Pooshit.Ocelot.Tests.Models.SchemaPreservation;

/// <summary>Model containing a newer nullable column.</summary>
public class NewShape : OldShape {
    /// <summary>Newer stored value.</summary>
    public string Future { get; set; }
}
