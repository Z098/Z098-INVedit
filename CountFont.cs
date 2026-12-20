using System;
using System.Collections.Generic;
using System.Drawing;

namespace INVedit
{
    /// <summary>Pure logic for the item count text of a slot: font choice, size and outline offsets.</summary>
    public static class CountFont
    {
        public const string PreferredFamily = "Segoe UI";

        /// <summary>The preferred family when installed; otherwise null, meaning use the generic bold sans-serif.</summary>
        public static string ChooseFamily(IEnumerable<string> installed)
        {
            if (installed != null)
                foreach (string name in installed)
                    if (string.Equals(name, PreferredFamily, StringComparison.OrdinalIgnoreCase)) return PreferredFamily;
            return null;
        }

        /// <summary>The family used on this machine.</summary>
        public static FontFamily CreateFamily()
        {
            try
            {
                List<string> names = new List<string>();
                foreach (FontFamily f in FontFamily.Families) { names.Add(f.Name); f.Dispose(); }
                string chosen = ChooseFamily(names);
                if (chosen != null) return new FontFamily(chosen);
            }
            catch (Exception ex) { Logger.Error("Could not look up the count font", ex); }
            return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif);
        }

        /// <summary>Text size in pixels for a slot width: 14 pixels per 48 pixel slot, at least 8.</summary>
        public static float PixelSize(int slotWidth)
        {
            return (float)Math.Max(8.0, slotWidth * 14.0 / 48.0);
        }

        /// <summary>Outline/shadow offset in pixels for a layout factor: 1 at 100 percent, never less than 1.</summary>
        public static int OutlineOffset(double scale)
        {
            return Math.Max(1, ScaleCalculator.Scale(1, scale));
        }

        /// <summary>The offsets at which the dark outline is drawn: four sides plus a shadow down and right, all the same distance.</summary>
        public static Point[] OutlinePoints(int o)
        {
            return new[] { new Point(-o, 0), new Point(o, 0), new Point(0, -o), new Point(0, o), new Point(o, o) };
        }
    }
}
