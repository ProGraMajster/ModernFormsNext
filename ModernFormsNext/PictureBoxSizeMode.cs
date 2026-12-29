// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace ModernFormsNext
{
    /// <summary>
    ///  Specifies how an image is positioned within a <see cref='PictureBox'/>.
    /// </summary>
    public enum PictureBoxSizeMode
    {
        /// <summary>Draw at the control origin in device pixels and clip any overflow.</summary>
        Normal = 0,

        /// <summary>Fill the padded client rectangle, allowing the aspect ratio to change.</summary>
        StretchImage = 1,

        /// <summary>Reserved for automatic sizing. The default renderer does not draw an image in this mode.</summary>
        AutoSize = 2,

        /// <summary>Center the unscaled bitmap in the padded client rectangle. The control edges clip overflow.</summary>
        CenterImage = 3,

        /// <summary>Scale the bitmap proportionally to fit and center it in the padded client rectangle.</summary>
        Zoom = 4
    }
}
