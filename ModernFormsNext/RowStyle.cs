// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;

namespace ModernFormsNext;

/// <summary>
/// Represents a row style for a TableLayoutPanel.
/// </summary>
/// <remarks>Bounds apply to the computed content height, before cell borders. They do not
/// change the declaration. Set attached styles on the UI thread. Each changed bound
/// requests layout and repaint of the owning table. Widen a range before narrowing it.</remarks>
/// <example><code>var style = new RowStyle (SizeType.Percent, 1) { MinHeight = 24, MaxHeight = 120 };</code></example>
public class RowStyle : TableLayoutStyle
{
    /// <summary>
    /// Initializes a new instance of the RowStyle class.
    /// </summary>
    public RowStyle ()
    {
    }

    /// <summary>
    /// Initializes a new instance of the RowStyle class.
    /// </summary>
    /// <param name="sizeType">The sizing policy.</param>
    public RowStyle (SizeType sizeType)
    {
        SizeType = sizeType;
    }

    /// <summary>
    /// Initializes a new instance of the RowStyle class.
    /// </summary>
    /// <param name="sizeType">The sizing policy.</param>
    /// <param name="height">Logical pixels for Absolute, a weight for Percent, ignored for AutoSize.</param>
    /// <exception cref="ArgumentOutOfRangeException">The declaration is negative.</exception>
    public RowStyle (SizeType sizeType, float height)
    {
        SizeType = sizeType;
        Height = height;
    }

    /// <summary>
    /// The height of the row.
    /// </summary>
    /// <value>Nonnegative logical pixels or percentage weight, initially zero. AutoSize ignores it.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public float Height {
        get => Size;
        set => Size = value;
    }

    /// <summary>Creates a style with both limits for serialization.</summary>
    /// <param name="sizeType">The sizing policy.</param>
    /// <param name="height">The declared size or weight.</param>
    /// <param name="minimum">Minimum logical pixels.</param>
    /// <param name="maximum">Maximum logical pixels, or null for no limit.</param>
    /// <exception cref="ArgumentOutOfRangeException">Negative declaration or invalid bounds.</exception>
    public RowStyle (SizeType sizeType, float height, float minimum, float? maximum) : this (sizeType, height)
    {
        MinHeight = minimum;
        MaxHeight = maximum;
    }

    /// <summary>Gets or sets the minimum height.</summary>
    /// <value>Finite nonnegative logical pixels, initially zero. Rounded to nearest, ties to even.</value>
    /// <exception cref="ArgumentOutOfRangeException">Negative, nonfinite or above <see cref="MaxHeight"/>.</exception>
    [DefaultValue (0f)]
    public float MinHeight {
        get => Minimum;
        set => Minimum = value;
    }

    /// <summary>Gets or sets the maximum height.</summary>
    /// <value>Finite logical pixels rounded to nearest, ties to even. Null (default) removes the limit.</value>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite or below <see cref="MinHeight"/>.</exception>
    [DefaultValue (null)]
    public float? MaxHeight {
        get => Maximum;
        set => Maximum = value;
    }
}
