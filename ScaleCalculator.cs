using System;
using System.Collections.Generic;
using System.Drawing;

namespace INVedit
{
    /// <summary>
    /// Pure scaling math for the UI scale feature. No WinForms controls are used here, only the
    /// System.Drawing value types, so everything can be unit tested without a GUI.
    /// </summary>
    public static class ScaleCalculator
    {
        /// <summary>The fixed UI scale presets in percent.</summary>
        public static readonly int[] Presets = { 100, 125, 150, 200, 250, 300 };

        public const int DefaultScalePercent = 100;
        public const int DefaultFontSize = 12;
        public const int MinFontSize = 8;
        public const int MaxFontSize = 32;

        /// <summary>Smallest layout factor ever returned by <see cref="FitFactor"/>.</summary>
        public const double MinFactor = 0.5;

        /// <summary>Snaps any percent value to the nearest preset (ties go to the smaller preset).</summary>
        public static int SnapPreset(int percent)
        {
            // long math: percent - preset overflows int for values near int.MinValue
            int best = Presets[0];
            long bestDistance = Math.Abs((long)percent - best);
            for (int i = 1; i < Presets.Length; ++i)
            {
                long distance = Math.Abs((long)percent - Presets[i]);
                if (distance < bestDistance) { best = Presets[i]; bestDistance = distance; }
            }
            return best;
        }

        public static int ClampFontSize(int size)
        {
            return Math.Min(Math.Max(size, MinFontSize), MaxFontSize);
        }

        /// <summary>The scale factor of a preset, e.g. 150 gives 1.5. Other values are snapped first.</summary>
        public static double Factor(int percent)
        {
            return SnapPreset(percent) / 100.0;
        }

        /// <summary>The font size (points) the Designer layout was drawn for.</summary>
        public const double DesignFontSize = 8.25;

        /// <summary>
        /// The factor applied to the layout (positions, sizes, images): the preset factor times the
        /// font size relative to the design font, so layout and text always stay in proportion.
        /// At the defaults (12 pt, 100%) this is 12 / 8.25 = about 1.45.
        /// </summary>
        public static double LayoutFactor(int percent, int fontSize)
        {
            return Factor(percent) * ClampFontSize(fontSize) / DesignFontSize;
        }

        /// <summary>
        /// Text size in points: the chosen font size times the preset factor, times the optional
        /// screen-fit ratio (1.0 = no limit). At the defaults this is exactly 12 pt.
        /// </summary>
        public static float FontPoints(int fontSize, int percent, double fitRatio = 1.0)
        {
            return (float)(ClampFontSize(fontSize) * Factor(percent) * fitRatio);
        }

        /// <summary>
        /// Limits a layout factor so that a baseline size, scaled by the factor, still fits into the
        /// available size. Never returns more than <paramref name="factor"/> and never less than <see cref="MinFactor"/>.
        /// </summary>
        public static double FitFactor(double factor, Size baseline, Size available)
        {
            double result = factor;
            if (baseline.Width > 0 && available.Width > 0)
                result = Math.Min(result, (double)available.Width / baseline.Width);
            if (baseline.Height > 0 && available.Height > 0)
                result = Math.Min(result, (double)available.Height / baseline.Height);
            return Math.Max(result, Math.Min(MinFactor, factor));
        }

        public static int Scale(int value, double factor)
        {
            return (int)Math.Round(value * factor, MidpointRounding.AwayFromZero);
        }

        public static Size Scale(Size size, double factor)
        {
            return new Size(Scale(size.Width, factor), Scale(size.Height, factor));
        }

        public static Point Scale(Point point, double factor)
        {
            return new Point(Scale(point.X, factor), Scale(point.Y, factor));
        }

        public static Rectangle Scale(Rectangle rect, double factor)
        {
            return new Rectangle(Scale(rect.Location, factor), Scale(rect.Size, factor));
        }

        /// <summary>
        /// Moves (and if needed shrinks) a window rectangle so that it lies on one of the given
        /// screen areas. The area with the largest overlap is used; with no overlap the first area.
        /// </summary>
        public static Rectangle ClampToAreas(Rectangle bounds, IList<Rectangle> areas)
        {
            if (areas == null || areas.Count == 0) return bounds;

            Rectangle area = areas[0];
            long bestOverlap = -1;
            foreach (Rectangle candidate in areas)
            {
                Rectangle overlap = Rectangle.Intersect(candidate, bounds);
                long size = overlap.IsEmpty ? 0 : (long)overlap.Width * overlap.Height;
                if (size > bestOverlap) { bestOverlap = size; area = candidate; }
            }

            int width = Math.Min(bounds.Width, area.Width);
            int height = Math.Min(bounds.Height, area.Height);
            int x = Math.Min(Math.Max(bounds.X, area.Left), area.Right - width);
            int y = Math.Min(Math.Max(bounds.Y, area.Top), area.Bottom - height);
            return new Rectangle(x, y, width, height);
        }
    }
}
