using System;

namespace Pooshit.Ocelot.Tests.Entities;

/// <summary>
/// flags of a sample, stored in a byte
/// </summary>
[Flags]
public enum SampleKind : byte {

    /// <summary>
    /// no flag
    /// </summary>
    None = 0,

    /// <summary>
    /// first flag
    /// </summary>
    First = 1,

    /// <summary>
    /// second flag
    /// </summary>
    Second = 2
}
