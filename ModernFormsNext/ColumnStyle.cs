// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;

namespace ModernFormsNext;

/// <summary>
/// Represents a column style for a TableLayoutPanel.
/// </summary>
/// <remarks>Bounds apply to the computed content width, before cell borders. They do not
/// change the declaration. Set attached styles on the UI thread. Each changed bound
/// requests layout and repaint of the owning table. Widen a range before narrowing it.</remarks>
/// <example><code>var style = new ColumnStyle (SizeType.Percent, 1) { MinWidth = 24, MaxWidth = 120 };</code></example>
public class ColumnStyle : TableLayoutStyle
{
    /// <summary>
    /// Initializes a new instance of the ColumnStyle class.
    /// </summary>
    public ColumnStyle ()
    {
    }

    /// <summary>
    /// Initializes a new instance of the ColumnStyle class.
    /// </summary>
    /// <param name="sizeType">The sizing policy.</param>
    public ColumnStyle (SizeType sizeType)
    {
        SizeType = sizeType;
    }

    /// <summary>
    /// Initializes a new instance of the ColumnStyle class.
    /// </summary>
    /// <param name="sizeType">The sizing policy.</param>
    /// <param name="width">Logical pixels for Absolute, a weight for Percent, ignored for AutoSize.</param>
    /// <exception cref="ArgumentOutOfRangeException">The declaration is negative.</exception>
    public ColumnStyle (SizeType sizeType, float width)
    {
        SizeType = sizeType;
        Width = width;
    }

    /// <summary>
    /// The width of the column.
    /// </summary>
    /// <value>Nonnegative logical pixels or percentage weight, initially zero. AutoSize ignores it.</value>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public float Width {
        get => Size;
        set => Size = value;
    }

    /// <summary>Creates a style with both limits for serialization.</summary>
    /// <param name="sizeType">The sizing policy.</param>
    /// <param name="width">The declared size or weight.</param>
    /// <param name="minimum">Minimum logical pixels.</param>
    /// <param name="maximum">Maximum logical pixels, or null for no limit.</param>
    /// <exception cref="ArgumentOutOfRangeException">Negative declaration or invalid bounds.</exception>
    public ColumnStyle (SizeType sizeType, float width, float minimum, float? maximum) : this (sizeType, width)
    {
        MinWidth = minimum;
        MaxWidth = maximum;
    }

    /// <summary>Gets or sets the minimum width.</summary>
    /// <value>Finite nonnegative logical pixels, initially zero. Rounded to nearest, ties to even.</value>
    /// <exception cref="ArgumentOutOfRangeException">Negative, nonfinite or above <see cref="MaxWidth"/>.</exception>
    [DefaultValue (0f)]
    public float MinWidth {
        get => Minimum;
        set => Minimum = value;
    }

    /// <summary>Gets or sets the maximum width.</summary>
    /// <value>Finite logical pixels rounded to nearest, ties to even. Null (default) removes the limit.</value>
    /// <exception cref="ArgumentOutOfRangeException">Nonfinite or below <see cref="MinWidth"/>.</exception>
    [DefaultValue (null)]
    public float? MaxWidth {
        get => Maximum;
        set => Maximum = value;
    }
}
