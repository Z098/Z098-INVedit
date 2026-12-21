using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using INVedit.Formats;

namespace INVedit
{
    /// <summary>Editor for an item's name, lore, leather color and head owner.</summary>
    public partial class ItemDataForm : Form
    {
        /// <summary>The slot being edited, or null.</summary>
        ItemSlot slot;

        /// <summary>Explains the read-only owner box.</summary>
        readonly ToolTip ownerTip = new ToolTip();

        /// <summary>Asks a yes or no question. Replaced by tests.</summary>
        internal static Func<Form, string, bool> Confirm = (owner, text) => MessageBox.Show(
            owner, text, "Head owner", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        /// <summary>Creates the window.</summary>
        public ItemDataForm()
        {
            InitializeComponent();
            boxPlayer.Click += (sender, e) => UnlockOwner();
            boxPlayer.KeyPress += (sender, e) => UnlockOwner();
            Disposed += (sender, e) => ownerTip.Dispose();
            UiScaler.Attach(this);
        }

        /// <summary>Centers the window on its owner.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CenterToParent();
        }

        /// <summary>Shows the data of a slot's item.</summary>
        public void Update(ItemSlot slot)
        {
            boxName.TextChanged -= BoxNameTextChanged;
            boxLore.TextChanged -= BoxLoreTextChanged;
            boxColor.TextChanged -= BoxColorTextChanged;
            boxPlayer.TextChanged -= BoxPlayerTextChanged;

            this.slot = slot;
            Item item = ((slot != null) ? slot.Item : null);

            boxName.Text = "";
            boxLore.Text = "";
            boxColor.Text = "";
            panelColor.BackColor = Color.Transparent;
            boxPlayer.Text = "";

            boxName.Enabled = (item != null);
            boxLore.Enabled = (item != null);
            boxColor.Enabled = (item != null && item.Kind == ItemKind.LeatherArmor);
            panelColor.Enabled = boxColor.Enabled;
            boxPlayer.Enabled = (item != null && item.Kind == ItemKind.PlayerHead);
            // A resolved skin profile is only replaced after a confirmation.
            boxPlayer.ReadOnly = boxPlayer.Enabled && item.HasSkullProfile;
            ownerTip.SetToolTip(boxPlayer, boxPlayer.ReadOnly
                ? "This head has a saved skin profile. Click to replace it." : "");

            if (item != null)
            {
                boxName.Text = item.CustomName ?? "";
                boxLore.Lines = item.Lore;
                int? stored = boxColor.Enabled ? item.Color : null;
                if (stored != null)
                {
                    Color color = FromRgb(stored.Value);
                    boxColor.Text = (color.ToArgb() & 0xFFFFFF).ToString("X6");
                    panelColor.BackColor = color;
                }
                if (boxPlayer.Enabled)
                    boxPlayer.Text = item.SkullOwner ?? "";
            }

            boxName.TextChanged += BoxNameTextChanged;
            boxLore.TextChanged += BoxLoreTextChanged;
            boxColor.TextChanged += BoxColorTextChanged;
            boxPlayer.TextChanged += BoxPlayerTextChanged;
        }

        /// <summary>Offers the wiki page on formatting codes.</summary>
        void BtnHelpClick(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                "There's a number of formatting codes which you can use\n" +
                "to make text in different colors and styles. Do you want\n" +
                "to go to the Minecraft Wiki page on formatting codes?",
                "Information", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (result == DialogResult.Yes)
                Process.Start("http://www.minecraftwiki.net/wiki/Formatting_codes");
        }

        /// <summary>Explains what happens to the data of a placed head.</summary>
        void BtnHelp2Click(object sender, EventArgs e)
        {
            MessageBox.Show("When items are placed in the world, they lose their item NBT data.\n" +
                            "Player heads, when placed, will use the skin of a player if you " +
                            "entered\n" +
                            "their name here, but it will always drop a generic head when broken.",
                            "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>After a confirmation, lets a resolved skin profile be replaced by a
        /// typed name. Nothing changes until the name is edited.</summary>
        internal void UnlockOwner()
        {
            if (!boxPlayer.Enabled || !boxPlayer.ReadOnly) return;
            if (Confirm(this, "Typing a new owner replaces the saved skin profile of this " +
                    "head with just the name. Continue?"))
                boxPlayer.ReadOnly = false;
        }

        /// <summary>Stores or removes the custom name.</summary>
        void BoxNameTextChanged(object sender, EventArgs e)
        {
            slot.Item.CustomName = boxName.Text;
            slot.CallChanged();
        }

        /// <summary>Stores or removes the lore.</summary>
        void BoxLoreTextChanged(object sender, EventArgs e)
        {
            slot.Item.Lore = boxLore.Text == "" ? null : boxLore.Lines;
            slot.CallChanged();
        }

        /// <summary>Picks a color with the color dialog.</summary>
        void PanelColorClick(object sender, EventArgs e)
        {
            if (colorDialog.ShowDialog() == DialogResult.Cancel) return;
            var color = colorDialog.Color;
            boxColor.Text = (color.ToArgb() & 0xFFFFFF).ToString("X6");
        }

        /// <summary>Stores or removes the leather color.</summary>
        void BoxColorTextChanged(object sender, EventArgs e)
        {
            Color color;
            if (!ValidateColor(boxColor.Text, out color)) return;
            if (color == panelColor.BackColor) return;
            panelColor.BackColor = color;

            slot.Item.Color = color == Color.Transparent
                ? (int?)null : color.ToArgb() & 0xFFFFFF;
            slot.CallChanged();
        }

        /// <summary>Stores or removes the head owner.</summary>
        void BoxPlayerTextChanged(object sender, EventArgs e)
        {
            slot.Item.SkullOwner = boxPlayer.Text;
            slot.CallChanged();
        }

        /// <summary>The opaque color of a 0xRRGGBB number; higher bits are ignored.</summary>
        static Color FromRgb(int c)
        {
            return Color.FromArgb((c >> 16) & 0xFF, (c >> 8) & 0xFF, c & 0xFF);
        }

        /// <summary>Parses a RRGGBB color; empty text means no color.</summary>
        bool ValidateColor(string str, out Color color)
        {
            color = Color.Transparent;
            if (str == "") return true;
            if (str.Length != 6) return false;
            int c;
            if (!int.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c))
                return false;
            color = FromRgb(c);
            return true;
        }
    }
}
