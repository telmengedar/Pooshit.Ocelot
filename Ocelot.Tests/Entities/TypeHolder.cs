using System;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// entity with a property of type <see cref="Type"/>
/// </summary>
public class TypeHolder {

    /// <summary>
    /// type stored as its name
    /// </summary>
    public Type Kind { get; set; }
}
