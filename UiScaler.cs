using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Implemented by controls that need to react to a layout factor change (custom drawing, image lists).</summary>
    public interface IScalable
    {
        void ApplyScale(double factor);
    }

    /// <summary>
    /// Applies the user's font size and UI scale to forms and control trees.
    /// The first time a control is seen its design layout (bounds) is remembered; every later
    /// apply scales from that baseline, so repeated changes never compound.
    /// </summary>
    public static class UiScaler
    {
        sealed class Baseline
        {
            public Rectangle Bounds;
            public Size ClientSize;
        }

        sealed class ItemBaseline
        {
            public Size Size;
            public Padding Margin;
            public Image Image;
        }

        sealed class Entry
        {
            public Form Form;
            public bool Geometry;
        }

        static readonly ConditionalWeakTable<Control, Baseline> baselines = new ConditionalWeakTable<Control, Baseline>();
        static readonly ConditionalWeakTable<ToolStripItem, ItemBaseline> itemBaselines = new ConditionalWeakTable<ToolStripItem, ItemBaseline>();
        static readonly List<Entry> forms = new List<Entry>();

        /// <summary>The layout factor currently in effect (after fitting to the screen).</summary>
        public static double CurrentFactor { get; private set; }

        /// <summary>The layout factor the settings ask for, before it is limited to fit the screen.</summary>
        public static double WantedFactor { get; private set; }

        /// <summary>Fraction of the wanted size actually applied (1.0 = not limited). Text and layout shrink together by this ratio.</summary>
        public static double FitRatio { get; private set; }

        /// <summary>The text size in points currently in effect (after fitting to the screen).</summary>
        public static float CurrentPoints { get; private set; }

        /// <summary>True when the screen is too small for the wanted layout factor (text and layout are both reduced).</summary>
        public static bool IsLimited { get { return CurrentFactor < WantedFactor - 0.0001; } }

        // Fonts and images this class created (never the designer originals), so they can be disposed when replaced.
        static readonly ConditionalWeakTable<object, Font> ownedFonts = new ConditionalWeakTable<object, Font>();
        static readonly ConditionalWeakTable<ToolStripItem, Image> ownedImages = new ConditionalWeakTable<ToolStripItem, Image>();

        static UiScaler()
        {
            CurrentFactor = WantedFactor = ScaleCalculator.LayoutFactor(Settings.Current.UiScalePercent, Settings.Current.FontSize);
            FitRatio = 1.0;
            CurrentPoints = ScaleCalculator.FontPoints(Settings.Current.FontSize, Settings.Current.UiScalePercent);
        }

        /// <summary>
        /// Registers a form (so later setting changes reach it) and applies the current settings.
        /// Call at the end of the form constructor. With <paramref name="geometry"/> false only the
        /// font is set; use that for forms that lay themselves out (TableLayoutPanel, AutoSize).
        /// </summary>
        public static void Attach(Form form, bool geometry = true)
        {
            try
            {
                form.AutoScaleMode = AutoScaleMode.None;
                Entry added = new Entry { Form = form, Geometry = geometry };
                lock (forms) forms.Add(added);
                EventHandler remove = delegate
                {
                    lock (forms) forms.RemoveAll(e => e.Form == form);
                };
                form.Disposed += remove;
                form.FormClosed += delegate { remove(form, EventArgs.Empty); };
                // Remember the design layout before anything is modified.
                if (geometry) Remember(form);
                List<Entry> list;
                lock (forms) list = new List<Entry>(forms);
                ApplyEntry(added, ComputeFactor(list));
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not apply the UI scale.", ex); }
        }

        /// <summary>Applies the current settings to every attached form, live.</summary>
        public static void ApplyAll()
        {
            try
            {
                List<Entry> list;
                lock (forms) list = new List<Entry>(forms);
                double factor = ComputeFactor(list);
                foreach (Entry entry in list) ApplyEntry(entry, factor);
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not apply the UI scale.", ex); }
        }

        static void ApplyEntry(Entry entry, double factor)
        {
            if (entry.Form.IsDisposed) return;
            ApplyTree(entry.Form, factor, entry.Geometry);
            if (entry.Geometry && entry.Form.IsHandleCreated) EnsureOnScreen(entry.Form);
        }

        // The first geometry form (the main window) decides how far the layout may grow on this screen.
        static double ComputeFactor(List<Entry> list)
        {
            Settings s = Settings.Current;
            double raw = ScaleCalculator.LayoutFactor(s.UiScalePercent, s.FontSize);
            double factor = raw;
            foreach (Entry entry in list)
            {
                if (!entry.Geometry || entry.Form.IsDisposed) continue;
                Baseline b = Remember(entry.Form);
                Rectangle area = WorkingArea(entry.Form);
                Size chrome = entry.Form.Size - entry.Form.ClientSize;
                factor = ScaleCalculator.FitFactor(raw, b.ClientSize, area.Size - chrome);
                break;
            }
            CurrentFactor = factor;
            WantedFactor = raw;
            FitRatio = raw > 0 ? factor / raw : 1.0;
            CurrentPoints = ScaleCalculator.FontPoints(s.FontSize, s.UiScalePercent, FitRatio);
            if (factor < raw)
                Logger.Info("UI scale limited to " + factor.ToString("0.00") + " (wanted " + raw.ToString("0.00") + ") to fit the screen");
            return factor;
        }

        /// <summary>Scales the content of a control created after startup (for example a new tab page).</summary>
        public static void ApplyContent(Control container)
        {
            try { ApplyTree(container, CurrentFactor, true); }
            catch (Exception ex) { Diagnostics.ShowError("Could not apply the UI scale.", ex); }
        }

        /// <summary>Moves a form back inside the working area of the screen it is mostly on.</summary>
        public static void EnsureOnScreen(Form form)
        {
            try
            {
                List<Rectangle> areas = new List<Rectangle>();
                foreach (Screen screen in Screen.AllScreens) areas.Add(screen.WorkingArea);
                Rectangle fixedBounds = ScaleCalculator.ClampToAreas(form.Bounds, areas);
                if (fixedBounds != form.Bounds) form.Bounds = fixedBounds;
            }
            catch (Exception ex) { Logger.Error("Could not move the window onto the screen", ex); }
        }

        /// <summary>Scales an image with nearest neighbour sampling so pixel art stays sharp.</summary>
        public static Bitmap ScaleNearest(Image source, int width, int height)
        {
            Bitmap result = new Bitmap(Math.Max(width, 1), Math.Max(height, 1));
            using (Graphics g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.SmoothingMode = SmoothingMode.None;
                g.DrawImage(source, new Rectangle(0, 0, result.Width, result.Height),
                            new Rectangle(0, 0, source.Width, source.Height), GraphicsUnit.Pixel);
            }
            return result;
        }

        static Rectangle WorkingArea(Form form)
        {
            try
            {
                if (form.IsHandleCreated) return Screen.FromControl(form).WorkingArea;
                return Screen.FromPoint(Control.MousePosition).WorkingArea;
            }
            catch (Exception ex)
            {
                Logger.Error("Could not get the screen working area", ex);
                return Screen.PrimaryScreen.WorkingArea;
            }
        }

        static Baseline Remember(Control c)
        {
            Baseline b;
            if (!baselines.TryGetValue(c, out b))
            {
                b = new Baseline { Bounds = c.Bounds, ClientSize = c.ClientSize };
                baselines.Add(c, b);
            }
            return b;
        }

        static void ApplyTree(Control root, double factor, bool geometry)
        {
            float points = CurrentPoints;
            List<IDisposable> garbage = new List<IDisposable>();
            List<Control> suspended = new List<Control>();
            List<KeyValuePair<Control, AnchorStyles>> anchors = new List<KeyValuePair<Control, AnchorStyles>>();

            // Free every child from its anchors while sizes change, so nothing is moved twice.
            if (geometry) FreeAnchors(root, anchors);
            try
            {
                Walk(root, factor, points, geometry, true, suspended, garbage);
            }
            finally
            {
                foreach (KeyValuePair<Control, AnchorStyles> pair in anchors)
                    pair.Key.Anchor = pair.Value;
                for (int i = suspended.Count - 1; i >= 0; --i)
                    suspended[i].ResumeLayout(false);
                root.PerformLayout();
            }
            root.Invalidate(true);
            // The controls now use the new fonts and images, so the replaced ones can go.
            foreach (IDisposable old in garbage)
            {
                try { old.Dispose(); }
                catch (Exception ex) { Logger.Error("Could not dispose a replaced font or image", ex); }
            }
        }

        static void FreeAnchors(Control parent, List<KeyValuePair<Control, AnchorStyles>> anchors)
        {
            foreach (Control child in parent.Controls)
            {
                if (child.Dock == DockStyle.None && !(child is TabPage) && child.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                {
                    anchors.Add(new KeyValuePair<Control, AnchorStyles>(child, child.Anchor));
                    child.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                }
                FreeAnchors(child, anchors);
            }
        }

        static void Walk(Control c, double factor, float points, bool geometry, bool isRoot, List<Control> suspended, List<IDisposable> garbage)
        {
            c.SuspendLayout();
            suspended.Add(c);

            if (!(c is ItemSlot) && Math.Abs(c.Font.SizeInPoints - points) > 0.01f)
                SetOwnedFont(c, c.Font, points, f => c.Font = f, garbage);

            if (geometry)
            {
                Baseline b = Remember(c);
                Form form = c as Form;
                if (form != null)
                {
                    if (isRoot) form.ClientSize = ScaleCalculator.Scale(b.ClientSize, factor);
                }
                else if (!isRoot && !(c is TabPage) && c.Dock == DockStyle.None)
                {
                    c.Bounds = ScaleCalculator.Scale(b.Bounds, factor);
                }
            }

            foreach (Control child in c.Controls)
                Walk(child, factor, points, geometry, false, suspended, garbage);

            if (geometry)
            {
                ToolStrip strip = c as ToolStrip;
                if (strip != null) ApplyToolStrip(strip, factor, points, garbage);
            }

            IScalable scalable = c as IScalable;
            if (scalable != null) scalable.ApplyScale(factor);
        }

        static void SetOwnedFont(object owner, Font current, float points, Action<Font> assign, List<IDisposable> garbage)
        {
            Font previous;
            Font created = new Font(current.FontFamily, points, current.Style, GraphicsUnit.Point);
            assign(created);
            if (ownedFonts.TryGetValue(owner, out previous))
            {
                garbage.Add(previous);
                ownedFonts.Remove(owner);
            }
            ownedFonts.Add(owner, created);
        }

        static void ApplyToolStrip(ToolStrip strip, double factor, float points, List<IDisposable> garbage)
        {
            int icon = ScaleCalculator.Scale(16, factor);
            strip.ImageScalingSize = new Size(icon, icon);

            foreach (ToolStripItem item in strip.Items)
            {
                ItemBaseline b;
                if (!itemBaselines.TryGetValue(item, out b))
                {
                    b = new ItemBaseline { Size = item.Size, Margin = item.Margin, Image = item.Image };
                    itemBaselines.Add(item, b);
                }

                if (Math.Abs(item.Font.SizeInPoints - points) > 0.01f)
                    SetOwnedFont(item, item.Font, points, f => item.Font = f, garbage);

                item.Margin = new Padding(
                    ScaleCalculator.Scale(b.Margin.Left, factor), ScaleCalculator.Scale(b.Margin.Top, factor),
                    ScaleCalculator.Scale(b.Margin.Right, factor), ScaleCalculator.Scale(b.Margin.Bottom, factor));

                if (!item.AutoSize)
                    item.Size = ScaleCalculator.Scale(b.Size, factor);

                if (b.Image != null)
                {
                    item.ImageScaling = ToolStripItemImageScaling.SizeToFit;
                    Image scaled = ScaleCalculator.Scale(b.Image.Width, factor) == b.Image.Width
                        ? null
                        : ScaleNearest(b.Image, ScaleCalculator.Scale(b.Image.Width, factor),
                                       ScaleCalculator.Scale(b.Image.Height, factor));
                    item.Image = scaled ?? b.Image;
                    Image previousImage;
                    if (ownedImages.TryGetValue(item, out previousImage))
                    {
                        garbage.Add(previousImage);
                        ownedImages.Remove(item);
                    }
                    if (scaled != null) ownedImages.Add(item, scaled);
                }
            }
        }
    }
}
