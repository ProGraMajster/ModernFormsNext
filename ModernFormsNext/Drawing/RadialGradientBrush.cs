using System;
using System.Drawing;
using SkiaSharp;

namespace ModernFormsNext.Drawing
{
    /// <summary>Specifies how a radial gradient uses its paint bounds.</summary>
    public enum RadialGradientMappingMode
    {
        /// <summary>Normalized points and a single radius relative to the shorter side (default).</summary>
        Circular,
        /// <summary>Points and radii relative to the width and height independently.</summary>
        Relative,
        /// <summary>Logical units measured from the top left of the paint bounds.</summary>
        Absolute
    }

    /// <summary>
    /// Paints a circular or elliptical radial gradient with an optional focal origin.
    /// </summary>
    /// <remarks>
    /// Edit on the UI thread. Geometry changes raise Changed and invalidate paint only.
    /// The renderer resolves coordinates before applying the brush transform. An exterior
    /// focus projects to the inner edge of an ellipse. Circular mode retains Skia's original
    /// conical behavior. No native resources are held by the brush.
    /// </remarks>
    /// <example><code>
    /// var glow = new RadialGradientBrush { CenterPoint = new PointF(60, 40) };
    /// glow.SetRadii(40, 20, RadialGradientMappingMode.Absolute);
    /// </code></example>
    public class RadialGradientBrush : GradientBrush
    {
        private PointF centerPoint = new(0.5f, 0.5f);
        private PointF gradientOrigin = new(0.5f, 0.5f);
        private float radius = 0.5f;
        private bool originWasSet;
        private float radiusX = 0.5f;
        private float radiusY = 0.5f;
        private RadialGradientMappingMode mappingMode;

        /// <summary>Creates a centered circular brush with no stops.</summary>
        public RadialGradientBrush() { }

        /// <summary>Gets whether the focus is pinned, even when currently equal to the center.</summary>
        /// <value>False until the first explicit origin assignment.</value>
        public bool HasExplicitOrigin => originWasSet;

        internal void SetOrigin(PointF? value)
        {
            if (value.HasValue)
                GradientOrigin = value.Value;
            else if (originWasSet)
            {
                originWasSet = false;
                gradientOrigin = centerPoint;
                OnChanged(EventArgs.Empty);
            }
        }

        /// <summary>Gets or sets the coordinate system without converting the point values.</summary>
        /// <value>Circular by default. Selecting Circular restores the saved single radius.</value>
        /// <exception cref="ArgumentOutOfRangeException">The mode is undefined.</exception>
        public RadialGradientMappingMode MappingMode
        {
            get => mappingMode;
            set => SetRadii(value == RadialGradientMappingMode.Circular ? radius : radiusX,
                value == RadialGradientMappingMode.Circular ? radius : radiusY, value);
        }

        /// <summary>Gets or sets the horizontal radius. Writing in circular mode selects Relative.</summary>
        /// <value>Finite, non-negative width fraction or logical distance. Initially 0.5.</value>
        /// <exception cref="ArgumentOutOfRangeException">The value is negative or nonfinite.</exception>
        public float RadiusX
        {
            get => radiusX;
            set => SetRadii(value, radiusY, EllipseMode);
        }

        /// <summary>Gets or sets the vertical radius. Writing in circular mode selects Relative.</summary>
        /// <value>Finite, non-negative height fraction or logical distance. Initially 0.5.</value>
        /// <exception cref="ArgumentOutOfRangeException">The value is negative or nonfinite.</exception>
        public float RadiusY
        {
            get => radiusY;
            set => SetRadii(radiusX, value, EllipseMode);
        }

        private RadialGradientMappingMode EllipseMode => mappingMode == RadialGradientMappingMode.Circular
            ? RadialGradientMappingMode.Relative : mappingMode;

        /// <summary>Sets both radii and their mapping atomically, raising Changed once if changed.</summary>
        /// <param name="x">Finite non-negative horizontal radius.</param>
        /// <param name="y">Finite non-negative vertical radius.</param>
        /// <param name="mode">Relative fractions by default, absolute logical units, or equal circular radii.</param>
        /// <remarks>Either zero axis fills with the final stop. Validation precedes any mutation.</remarks>
        /// <exception cref="ArgumentOutOfRangeException">A radius is negative or nonfinite, or the mode is undefined.</exception>
        /// <exception cref="ArgumentException">Circular radii differ.</exception>
        public void SetRadii(float x, float y, RadialGradientMappingMode mode = RadialGradientMappingMode.Relative)
        {
            if (!float.IsFinite(x) || x < 0)
                throw new ArgumentOutOfRangeException(nameof(x));
            if (!float.IsFinite(y) || y < 0)
                throw new ArgumentOutOfRangeException(nameof(y));
            if (!Enum.IsDefined(mode))
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (mode == RadialGradientMappingMode.Circular && x != y)
                throw new ArgumentException("Circular radii must match.", nameof(y));
            ApplyRadii(mode == RadialGradientMappingMode.Circular ? x : radius, x, y, mode);
        }

        // Animation snapshots have already validated all components. Preserve the dormant
        // circular preset without a transient switch to circular mode on every frame.
        internal void ApplyRadii(float preset, float x, float y, RadialGradientMappingMode mode)
        {
            if (radius == preset && mappingMode == mode && radiusX == x && radiusY == y)
                return;

            radius = preset;
            radiusX = x;
            radiusY = y;
            mappingMode = mode;
            OnChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Gets or sets the platform-neutral center of the outer circle or ellipse.
        /// </summary>
        /// <value>A finite point in the selected mapping. The default is (0.5, 0.5).</value>
        /// <remarks>
        /// Until <see cref="GradientOrigin"/> is assigned explicitly, changing this property keeps
        /// the origin at the same point for compatibility with the original centered radial brush.
        /// Coordinates do not receive a second DPI conversion.
        /// </remarks>
        /// <exception cref="ArgumentException">Thrown when either component is not finite.</exception>
        public PointF CenterPoint
        {
            get => centerPoint;
            set
            {
                ValidatePoint(value, nameof(CenterPoint));
                if (centerPoint.Equals(value))
                    return;

                centerPoint = value;
                if (!originWasSet)
                    gradientOrigin = value;
                OnChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Gets or sets the platform-neutral focal origin of the gradient.
        /// </summary>
        /// <value>A finite point in the selected mapping. The default follows the center.</value>
        /// <remarks>
        /// An explicit assignment pins the focus even when equal to the current center.
        /// Only a change in coordinates invalidates rendering. An elliptical focus on or beyond
        /// the boundary is projected to 99.9% of its center-to-edge distance for rendering.
        /// </remarks>
        /// <exception cref="ArgumentException">Thrown when either component is not finite.</exception>
        public PointF GradientOrigin
        {
            get => gradientOrigin;
            set
            {
                ValidatePoint(value, nameof(GradientOrigin));
                originWasSet = true;
                if (gradientOrigin.Equals(value))
                    return;

                gradientOrigin = value;
                OnChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Gets the saved normalized radius. Assignment resets both axes and selects Circular.
        /// </summary>
        /// <value>
        /// A finite non-negative multiplier of the smaller painted dimension. The default is 0.5.
        /// A zero radius is valid and renders the final stop color across the area.
        /// </value>
        /// <remarks>
        /// The smaller-dimension rule preserves the established circular behavior across control
        /// resizing and on Windows and Android. Changing the radius invalidates rendering only.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the assigned value is negative, NaN, or infinity.
        /// </exception>
        public float Radius
        {
            get => radius;
            set => SetRadii(value, value, RadialGradientMappingMode.Circular);
        }

        /// <summary>
        /// Gets or sets the Skia-compatible view of <see cref="CenterPoint"/>.
        /// </summary>
        /// <remarks>
        /// This ModernFormsNext 1.8 compatibility property shares the same backing value. Prefer
        /// <see cref="CenterPoint"/> in platform-neutral code.
        /// </remarks>
        public SKPoint Center
        {
            get => new(centerPoint.X, centerPoint.Y);
            set => CenterPoint = new PointF(value.X, value.Y);
        }
    }
}
