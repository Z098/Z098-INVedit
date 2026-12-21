using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>Editor for the enchantments of an item.</summary>
    public partial class EnchantForm : Form, IScalable
    {
        // Design widths of the two columns. ColumnHeader is not a Control, so UiScaler cannot
        // reach it; the widths are always scaled from these, never from the current widths.
        int baseNameWidth = -1, baseLevelWidth = -1;
        bool scalingColumns;

        /// <summary>The slot being edited, or null.</summary>
        ItemSlot slot;
        /// <summary>The listed enchantments and their rows, by enchantment id.</summary>
        Dictionary<string, Tuple<NbtTag, ListViewItem>> enchantments =
            new Dictionary<string, Tuple<NbtTag, ListViewItem>>();

        /// <summary>Creates the window.</summary>
        public EnchantForm()
        {
            InitializeComponent();
            editId.Text = "";
            UiScaler.Attach(this);
        }

        /// <summary>Centers the window on its owner.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CenterToParent();
        }

        /// <summary>Shows the enchantments of a slot's item.</summary>
        public void Update(ItemSlot slot)
        {
            boxEnchantments.ItemSelectionChanged -= BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged -= EditIdValueChanged;
            boxName.SelectedIndexChanged -= BoxNameSelectedIndexChanged;
            editLevel.ValueChanged -= EditLevelValueChanged;

            this.slot = slot;
            boxEnchantments.Items.Clear();
            editId.Text = "";
            boxName.Items.Clear();
            editLevel.Enabled = false;
            editLevel.Value = 0;

            if (slot == null || slot.Item == null ||
                (!slot.Item.Enchantable && !slot.Item.Enchanted && !boxAllow.Checked))
            {
                editId.Enabled = false;
                boxName.Enabled = false;
            }
            else
            {
                editId.Enabled = boxAllow.Checked;
                boxName.Enabled = (slot.Item.Enchantable || boxAllow.Checked);

                var tag = slot.Item.tag;
                foreach (var kvp in Data.enchantments)
                {
                    var enchantment = kvp.Value;
                    if (boxAllow.Checked || enchantment.items.Contains(slot.Item.CatalogId))
                        boxName.Items.Add(enchantment);
                }

                enchantments.Clear();
                if (tag.Contains("tag") && tag["tag"].Contains("ench"))
                    foreach (var ench in tag["tag"]["ench"])
                    {
                        string id = EnchantLogic.IdText(ench["id"]);
                        if (enchantments.ContainsKey(id))
                        {
                            MessageBox.Show("Duplicate enchantment with ID '" + id + "' discarded.",
                                                "Warning", MessageBoxButtons.OK,
                                                MessageBoxIcon.Warning);
                            continue;
                        }
                        string name;
                        if (Data.enchantments.ContainsKey(id))
                            name = Data.enchantments[id].name;
                        else name = "Unknown enchantment " + id;
                        var listItem = new ListViewItem(
                            new string[] { name, ((short)ench["lvl"]).ToString() });
                        listItem.Tag = id;
                        boxEnchantments.Items.Add(listItem);
                        enchantments.Add(id, Tuple.Create(ench, listItem));
                    }
            }

            boxEnchantments.ItemSelectionChanged += BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged += EditIdValueChanged;
            boxName.SelectedIndexChanged += BoxNameSelectedIndexChanged;
            editLevel.ValueChanged += EditLevelValueChanged;
        }

        /// <summary>The temporary list entry for an unknown id, or null.</summary>
        Data.Enchantment lastEnchantment = null;
        /// <summary>Shows one enchantment id in the edit controls.</summary>
        void SelectEnchantment(string id)
        {
            boxEnchantments.ItemSelectionChanged -= BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged -= EditIdValueChanged;
            boxName.SelectedIndexChanged -= BoxNameSelectedIndexChanged;
            editLevel.ValueChanged -= EditLevelValueChanged;

            Data.Enchantment enchantment = null;
            if (Data.enchantments.ContainsKey(id))
                enchantment = Data.enchantments[id];

            NbtTag tag = null;
            if (enchantments.ContainsKey(id))
                tag = enchantments[id].Item1;

            boxEnchantments.SelectedItems.Clear();
            if (enchantments.ContainsKey(id))
                enchantments[id].Item2.Selected = true;
            editId.Value = decimal.Parse(id); editId.Text = id.ToString();
            if (lastEnchantment != null)
                boxName.Items.Remove(lastEnchantment);
            if (enchantment == null)
            {
                lastEnchantment = new Data.Enchantment(
                    id, "Unknown enchantment " + id, 0, new List<string>());
                boxName.SelectedIndex = boxName.Items.Add(lastEnchantment);
            }
            else if (!boxName.Items.Contains(enchantment))
                boxName.SelectedIndex = boxName.Items.Add(enchantment);
            else boxName.Text = enchantment.name;

            editLevel.Enabled = boxAllow.Checked ||
                (enchantment != null && enchantment.items.Contains(slot.Item.CatalogId) &&
                 (tag == null ||
                  (short)tag["lvl"] >= 0 && (short)tag["lvl"] <= enchantment.max));
            bool allow = boxAllow.Checked || enchantment == null ||
                (tag != null && ((short)tag["lvl"] < 0 || (short)tag["lvl"] > enchantment.max));
            editLevel.Minimum = allow ? -32768 : 0;
            editLevel.Maximum = allow ? (short)32767 : enchantment.max;
            editLevel.Value = (tag != null) ? (short)tag["lvl"] : (short)0;

            boxEnchantments.ItemSelectionChanged += BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged += EditIdValueChanged;
            boxName.SelectedIndexChanged += BoxNameSelectedIndexChanged;
            editLevel.ValueChanged += EditLevelValueChanged;
        }
        /// <summary>Clears the edit controls.</summary>
        void DeselectEnchantment()
        {
            boxEnchantments.ItemSelectionChanged -= BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged -= EditIdValueChanged;
            boxName.SelectedIndexChanged -= BoxNameSelectedIndexChanged;
            editLevel.ValueChanged -= EditLevelValueChanged;

            boxEnchantments.SelectedItems.Clear();
            editId.Value = 0;
            editId.Text = "";
            boxName.SelectedItem = null;
            editLevel.Enabled = false;
            editLevel.Value = 0;

            boxEnchantments.ItemSelectionChanged += BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged += EditIdValueChanged;
            boxName.SelectedIndexChanged += BoxNameSelectedIndexChanged;
            editLevel.ValueChanged += EditLevelValueChanged;
        }
        /// <summary>Sets the level of the selected enchantment; 0 removes it.</summary>
        void ChangeLevel(short level)
        {
            boxEnchantments.ItemSelectionChanged -= BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged -= EditIdValueChanged;
            boxName.SelectedIndexChanged -= BoxNameSelectedIndexChanged;
            editLevel.ValueChanged -= EditLevelValueChanged;

            editLevel.Value = level;
            var enchantment = (Data.Enchantment)boxName.SelectedItem;
            bool existed = enchantments.ContainsKey(enchantment.id);
            NbtTag tag = EnchantLogic.SetLevel(slot.Item, enchantment, level);
            if (level != 0)
            {
                if (!existed)
                {
                    var listItem = new ListViewItem(
                        new string[] { enchantment.name, editLevel.Value.ToString() });
                    listItem.Tag = enchantment.id;
                    boxEnchantments.Items.Add(listItem);
                    listItem.Selected = true;
                    enchantments.Add(enchantment.id, Tuple.Create(tag, listItem));
                }
                else
                {
                    foreach (ListViewItem item in boxEnchantments.Items)
                        if ((string)item.Tag == enchantment.id)
                            item.SubItems[1].Text = editLevel.Value.ToString();
                }
            }
            else
            {
                foreach (ListViewItem item in boxEnchantments.Items)
                    if ((string)item.Tag == enchantment.id) { item.Remove(); break; }
                enchantments.Remove(enchantment.id);
            }
            slot.CallChanged();

            boxEnchantments.ItemSelectionChanged += BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged += EditIdValueChanged;
            boxName.SelectedIndexChanged += BoxNameSelectedIndexChanged;
            editLevel.ValueChanged += EditLevelValueChanged;
        }

        /// <summary>Selects the typed enchantment id.</summary>
        void EditIdValueChanged(object sender, EventArgs e)
        {
            SelectEnchantment(editId.Value + "");
        }
        /// <summary>Selects the chosen enchantment.</summary>
        void BoxNameSelectedIndexChanged(object sender, EventArgs e)
        {
            if (boxName.SelectedItem != null)
                SelectEnchantment(((Data.Enchantment)boxName.SelectedItem).id);
        }
        /// <summary>Follows the selection in the list.</summary>
        void BoxEnchantmentsItemSelectionChanged(
            object sender, ListViewItemSelectionChangedEventArgs e)
        {
            if (e.IsSelected)
                SelectEnchantment((string)e.Item.Tag);
            else DeselectEnchantment();
        }

        /// <summary>Applies a typed level.</summary>
        void EditLevelValueChanged(object sender, EventArgs e)
        {
            ChangeLevel((short)editLevel.Value);
        }

        /// <summary>Widens or narrows what may be chosen.</summary>
        void BoxAllowCheckedChanged(object sender, EventArgs e)
        {
            if (slot == null || slot.Item == null) return;

            Data.Enchantment enchantment = null;
            if (Data.enchantments.ContainsKey(editId.Value + ""))
                enchantment = Data.enchantments[editId.Value + ""];

            editId.Enabled = boxAllow.Checked;

            if (enchantment == null && editLevel.Value == 0)
            {
                DeselectEnchantment();
                return;
            }

            boxName.Enabled = (slot.Item.Enchantable || boxAllow.Checked);
            foreach (var kvp in Data.enchantments)
            {
                var ench = kvp.Value;
                if (boxAllow.Checked || ench.items.Contains(slot.Item.CatalogId))
                {
                    if (!boxName.Items.Contains(ench)) boxName.Items.Add(ench);
                }
                else if (boxName.Items.Contains(ench) &&
                         boxName.SelectedItem != ench) boxName.Items.Remove(ench);
            }

            if (boxName.SelectedItem == null) return;

            editLevel.Enabled = boxAllow.Checked ||
                (enchantment != null && enchantment.items.Contains(slot.Item.CatalogId) &&
                  editLevel.Value >= 0 && editLevel.Value <= enchantment.max);
            bool allow = boxAllow.Checked || enchantment == null || editLevel.Value < 0 ||
                editLevel.Value > enchantment.max;
            editLevel.Minimum = allow ? -32768 : 0;
            editLevel.Maximum = allow ? (short)32767 : enchantment.max;
        }

        /// <summary>Removes the selected enchantment on the Delete key.</summary>
        void BoxEnchantmentsKeyDown(object sender, KeyEventArgs e)
        {
            if ((e.KeyCode & Keys.Delete) != Keys.Delete ||
                slot == null || slot.Item == null ||
                boxName.SelectedItem == null) return;
            ChangeLevel(0);
            DeselectEnchantment();
        }

        /// <summary>Called by <see cref="UiScaler"/>: scales the list column widths from the
        /// design widths.</summary>
        public void ApplyScale(double factor)
        {
            if (baseNameWidth < 0)
            {
                baseNameWidth = headerName.Width;
                baseLevelWidth = headerLevel.Width;
            }
            scalingColumns = true;
            try
            {
                headerName.Width = ScaleCalculator.Scale(baseNameWidth, factor);
                headerLevel.Width = ScaleCalculator.Scale(baseLevelWidth, factor);
            }
            finally { scalingColumns = false; }
        }

        /// <summary>Keeps the user from resizing the columns.</summary>
        void BoxEnchantmentsColumnWidthChanging(object sender, ColumnWidthChangingEventArgs e)
        {
            if (scalingColumns) return;
            e.Cancel = true;
            e.NewWidth = boxEnchantments.Columns[e.ColumnIndex].Width;
        }
    }
}
