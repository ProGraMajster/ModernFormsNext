// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;

namespace ModernFormsNext;

public sealed partial class TableLayoutSettings
{
    internal class StyleConverter : TypeConverter
    {
        public override bool CanConvertTo (ITypeDescriptorContext? context, Type? destinationType)
        {
            if (destinationType == typeof (InstanceDescriptor))
                return true;

            return base.CanConvertTo (context, destinationType);
        }

        public override object? ConvertTo (ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType)
        {
            if (destinationType == typeof (InstanceDescriptor) && value is TableLayoutStyle style) {
                if (style.HasBounds)
                    return new InstanceDescriptor (
                        style.GetType ().GetConstructor ([typeof (SizeType), typeof (float), typeof (float), typeof (float?)]),
                        new object?[] { style.SizeType, style.Size, style.Minimum, style.Maximum });
                switch (style.SizeType) {
                    case SizeType.AutoSize:
                        return new InstanceDescriptor (
                            style.GetType ().GetConstructor (Array.Empty<Type> ()),
                            Array.Empty<object> ());
                    case SizeType.Absolute:
                    case SizeType.Percent:
                        return new InstanceDescriptor (
                            style.GetType ().GetConstructor (new Type[] { typeof (SizeType), typeof (float) }),
                            new object[] { style.SizeType, style.Size });
                    default:
                        break;
                }
            }

            return base.ConvertTo (context, culture, value, destinationType);
        }
    }
}
