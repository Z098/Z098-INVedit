using System;
using System.Drawing;
using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Dialog for the font size and UI scale preset. Lays itself out (TableLayoutPanel, AutoSize) so it never clips at large sizes.</summary>
    public partial class SettingsForm : Form
    {
        /// <summary>The chosen font size in points (8 to 32).</summary>
        public int FontSize { get { return (int)boxFontSize.Value; } }

        /// <summary>The chosen UI scale preset in percent.</summary>
        public int UiScalePercent
        {
            get { return boxScale.SelectedIndex >= 0 ? ScaleCalculator.Presets[boxScale.SelectedIndex] : ScaleCalculator.DefaultScalePercent; }
        }

        public SettingsForm(int fontSize, int uiScalePercent)
        {
            InitializeComponent();

            boxFontSize.Value = ScaleCalculator.ClampFontSize(fontSize);
            foreach (int preset in ScaleCalculator.Presets) boxScale.Items.Add(preset + "%");
            SelectScale(uiScalePercent);

            // Tell the user when the screen limits the layout (the text still uses the chosen font size).
            if (UiScaler.IsLimited)
            {
                labelLimit.Text = "Your screen is too small for the current setting. The scale you picked asks for a "
                    + UiScaler.WantedFactor.ToString("0.00") + "x layout; "
                    + (UiScaler.FitRatio * 100).ToString("0") + "% of it is applied ("
                    + UiScaler.CurrentFactor.ToString("0.00") + "x). Text and layout are both reduced by the same amount; text is "
                    + UiScaler.CurrentPoints.ToString("0.#") + " pt.";
                labelLimit.MaximumSize = new Size(ScaleCalculator.Scale(380, Math.Max(1.0, fontSize / (double)ScaleCalculator.DefaultFontSize)), 0);
                labelLimit.Visible = true;
            }

            // Font only: this dialog flows its own layout.
            UiScaler.Attach(this, false);
        }

        void SelectScale(int percent)
        {
            int snapped = ScaleCalculator.SnapPreset(percent);
            boxScale.SelectedIndex = Array.IndexOf(ScaleCalculator.Presets, snapped);
        }

        void BtnResetClick(object sender, EventArgs e)
        {
            boxFontSize.Value = ScaleCalculator.DefaultFontSize;
            SelectScale(ScaleCalculator.DefaultScalePercent);
        }
    }
}
