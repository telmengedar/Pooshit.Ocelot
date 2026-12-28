using System;

namespace Pooshit.Ocelot.Tests.Models;

/// <summary>
/// flags backed by a ulong
/// </summary>
[Flags]
public enum UlongBackedEnum : ulong {

    /// <summary>
    /// no flag
    /// </summary>
    None = 0,

    /// <summary>
    /// flag beyond the range of an int
    /// </summary>
    High = 1UL << 40
}
