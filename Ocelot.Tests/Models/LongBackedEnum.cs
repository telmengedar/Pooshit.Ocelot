using System;

namespace Pooshit.Ocelot.Tests.Models;

/// <summary>
/// flags backed by a long
/// </summary>
[Flags]
public enum LongBackedEnum : long {

    /// <summary>
    /// no flag
    /// </summary>
    None = 0,

    /// <summary>
    /// flag beyond the range of an int
    /// </summary>
    High = 1L << 40
}
