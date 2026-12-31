// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using ModernFormsNext.Layout;

namespace ModernFormsNext;

/// <summary>
/// Base class for TableLayout styles.
/// </summary>
[TypeConverter (typeof (TableLayoutSettings.StyleConverter))]
public abstract class TableLayoutStyle
{
    private SizeType _sizeType = SizeType.AutoSize;
    private float _size;
    private float _minimum;
    private float? _maximum;

    internal bool HasBounds => _minimum != 0 || _maximum.HasValue;
    internal float Minimum {
        get => _minimum;
        set {
            if (!float.IsFinite (value) || value < 0 || value > _maximum)
                throw new ArgumentOutOfRangeException (nameof (value));
            if (value == _minimum) return;
            _minimum = value;
            BoundsChanged ();
        }
    }

    internal float? Maximum {
        get => _maximum;
        set {
            if (value is float limit && (!float.IsFinite (limit) || limit < _minimum))
                throw new ArgumentOutOfRangeException (nameof (value));
            if (value == _maximum) return;
            _maximum = value;
            BoundsChanged ();
        }
    }

    private void BoundsChanged ()
    {
        if (Owner is not { } owner) return;
        TableLayout.GetContainerInfo (owner).BoundsVersion++;
        LayoutTransaction.DoLayout (owner, owner, PropertyNames.Style);
        (owner as Control)?.Invalidate ();
    }

    /// <summary>
    /// Gets or sets a value indicating the size type of the style.
    /// </summary>
    [DefaultValue (SizeType.AutoSize)]
    public SizeType SizeType {
        get => _sizeType;
        set {
            if (_sizeType != value) {
                _sizeType = value;

                if (Owner is not null) {
                    LayoutTransaction.DoLayout (Owner, Owner, PropertyNames.Style);

                    if (Owner is Control owner)
                        owner.Invalidate ();
                }
            }
        }
    }

    internal float Size {
        get => _size;
        set {
            if (value < 0)
                throw new ArgumentOutOfRangeException (nameof (value), value, string.Format (SR.InvalidLowBoundArgumentEx, nameof (Size), value, 0));

            if (_size != value) {
                _size = value;

                if (Owner is not null) {
                    LayoutTransaction.DoLayout (Owner, Owner, PropertyNames.Style);

                    if (Owner is Control owner)
                        owner.Invalidate ();
                }
            }
        }
    }

    private bool ShouldSerializeSize ()
    {
        return SizeType != SizeType.AutoSize;
    }

    internal IArrangedElement? Owner { get; set; }
}
