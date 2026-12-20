using System;
using System.Drawing;
using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Dialog for the font size, UI scale preset, stay-in-front option and worlds folder. Lays itself out (TableLayoutPanel, AutoSize) so it never clips at large sizes.</summary>
    public partial class SettingsForm : Form
    {
        /// <summary>The chosen font size in points (8 to 32).</summary>
        public int FontSize { get { return (int)boxFontSize.Value; } }

        /// <summary>The chosen UI scale preset in percent.</summary>
        public int UiScalePercent
        {
            get { return boxScale.SelectedIndex >= 0 ? ScaleCalculator.Presets[boxScale.SelectedIndex] : ScaleCalculator.DefaultScalePercent; }
        }

        /// <summary>True when INVedit should stay in front of other programs.</summary>
        public bool KeepInFront { get { return checkFront.Checked; } }

        /// <summary>The worlds folder to store: empty when it is the default folder.</summary>
        public string WorldsFolder { get { return WorldsLogic.ToStored(boxFolder.Text); } }

        public SettingsForm(Settings settings)
        {
            InitializeComponent();

            boxFontSize.Value = ScaleCalculator.ClampFontSize(settings.FontSize);
            foreach (int preset in ScaleCalculator.Presets) boxScale.Items.Add(preset + "%");
            SelectScale(settings.UiScalePercent);
            checkFront.Checked = settings.KeepInFront;
            boxFolder.Text = WorldsLogic.Resolve(settings.WorldsFolder);
            boxFolder.MinimumSize = new Size(ScaleCalculator.Scale(260, ScaleCalculator.FontPoints(settings.FontSize, settings.UiScalePercent) / ScaleCalculator.DefaultFontSize), 0);
            TopMost = settings.KeepInFront;

            // Tell the user when the screen limits the layout (the text still uses the chosen font size).
            if (UiScaler.IsLimited)
            {
                labelLimit.Text = "Your screen is too small for the current setting. The scale you picked asks for a "
                    + UiScaler.WantedFactor.ToString("0.00") + "x layout; "
                    + (UiScaler.FitRatio * 100).ToString("0") + "% of it is applied ("
                    + UiScaler.CurrentFactor.ToString("0.00") + "x). Text and layout are both reduced by the same amount; text is "
                    + UiScaler.CurrentPoints.ToString("0.#") + " pt.";
                labelLimit.MaximumSize = new Size(ScaleCalculator.Scale(380, Math.Max(1.0, settings.FontSize / (double)ScaleCalculator.DefaultFontSize)), 0);
                labelLimit.Visible = true;
            }

            // Font only: this dialog flows its own layout.
            UiScaler.Attach(this, false);
        }

        /// <summary>Copies the chosen values into the settings (window position is untouched).</summary>
        public void ApplyTo(Settings settings)
        {
            settings.FontSize = FontSize;
            settings.UiScalePercent = UiScalePercent;
            settings.KeepInFront = KeepInFront;
            settings.WorldsFolder = WorldsFolder;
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
            checkFront.Checked = false;
            boxFolder.Text = WorldsLogic.DefaultFolder();
        }

        void BtnBrowseClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the folder that contains your Minecraft worlds.";
                string current = boxFolder.Text.Trim();
                if (System.IO.Directory.Exists(current)) dialog.SelectedPath = current;
                if (dialog.ShowDialog(this) == DialogResult.OK) boxFolder.Text = dialog.SelectedPath;
            }
        }
    }
}
