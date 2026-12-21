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
        /// <summary>The listed enchantments' rows, by enchantment id.</summary>
        Dictionary<string, ListViewItem> enchantments = new Dictionary<string, ListViewItem>();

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
            ResetLevel();
            enchantments.Clear();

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

                var table = slot.Item.Adapter.Enchantments;
                string catalogId = slot.Item.CatalogId;
                foreach (var enchantment in table.Values)
                    if (boxAllow.Checked || enchantment.items.Contains(catalogId))
                        boxName.Items.Add(enchantment);

                foreach (var entry in slot.Item.Enchantments)
                {
                    string id = entry.Key;
                    if (enchantments.ContainsKey(id))
                    {
                        MessageBox.Show("Duplicate enchantment with ID '" + id + "' discarded.",
                            "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }
                    Data.Enchantment known;
                    string name = table.TryGetValue(id, out known)
                        ? known.name : "Unknown enchantment " + id;
                    var listItem = new ListViewItem(
                        new string[] { name, entry.Value.ToString() });
                    listItem.Tag = id;
                    boxEnchantments.Items.Add(listItem);
                    enchantments.Add(id, listItem);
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

            Data.Enchantment enchantment;
            slot.Item.Adapter.Enchantments.TryGetValue(id, out enchantment);
            int? level = EnchantLogic.LevelOf(slot.Item, id);

            boxEnchantments.SelectedItems.Clear();
            if (enchantments.ContainsKey(id))
                enchantments[id].Selected = true;
            // A hand-made file can hold an id that the id box cannot show.
            decimal number;
            if (decimal.TryParse(id, out number) && number >= editId.Minimum
                && number <= editId.Maximum)
            {
                editId.Value = number;
                editId.Text = id;
            }
            else editId.Text = "";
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
            else boxName.SelectedItem = enchantment;

            SetRange(EnchantLogic.Range(enchantment, Applies(enchantment), level,
                boxAllow.Checked));
            editLevel.Value = level ?? 0;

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
            ResetLevel();

            boxEnchantments.ItemSelectionChanged += BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged += EditIdValueChanged;
            boxName.SelectedIndexChanged += BoxNameSelectedIndexChanged;
            editLevel.ValueChanged += EditLevelValueChanged;
        }
        /// <summary>Whether an enchantment applies to the shown item.</summary>
        bool Applies(Data.Enchantment enchantment)
        {
            return enchantment != null && enchantment.items.Contains(slot.Item.CatalogId);
        }

        /// <summary>Applies limits to the level box.</summary>
        void SetRange(LevelRange range)
        {
            editLevel.Enabled = range.Enabled;
            editLevel.Minimum = range.Minimum;
            editLevel.Maximum = range.Maximum;
        }

        /// <summary>Empties and disables the level box.</summary>
        void ResetLevel()
        {
            SetRange(new LevelRange(0, short.MaxValue, false));
            editLevel.Value = 0;
        }

        /// <summary>Sets the level of the selected enchantment; 0 removes it.</summary>
        void ChangeLevel(short level)
        {
            boxEnchantments.ItemSelectionChanged -= BoxEnchantmentsItemSelectionChanged;
            editId.ValueChanged -= EditIdValueChanged;
            boxName.SelectedIndexChanged -= BoxNameSelectedIndexChanged;
            editLevel.ValueChanged -= EditLevelValueChanged;

            // Removing: the box may be limited to a stored level that excludes 0.
            if (level == 0 && (editLevel.Minimum > 0 || editLevel.Maximum < 0))
                SetRange(new LevelRange(0, short.MaxValue, editLevel.Enabled));
            editLevel.Value = level;
            var enchantment = (Data.Enchantment)boxName.SelectedItem;
            bool existed = enchantments.ContainsKey(enchantment.id);
            NbtTag stored = EnchantLogic.SetLevel(slot.Item, enchantment, level);
            // Damaged enchantment data takes no new entry, so no row may be shown for one.
            if (level != 0 && stored != null)
            {
                if (!existed)
                {
                    var listItem = new ListViewItem(
                        new string[] { enchantment.name, editLevel.Value.ToString() });
                    listItem.Tag = enchantment.id;
                    boxEnchantments.Items.Add(listItem);
                    listItem.Selected = true;
                    enchantments.Add(enchantment.id, listItem);
                }
                else
                {
                    foreach (ListViewItem item in boxEnchantments.Items)
                        if ((string)item.Tag == enchantment.id)
                            item.SubItems[1].Text = editLevel.Value.ToString();
                }
            }
            else if (level == 0)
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
            if (slot == null || slot.Item == null || boxName.SelectedItem == null) return;
            ChangeLevel((short)editLevel.Value);
        }

        /// <summary>Widens or narrows what may be chosen.</summary>
        void BoxAllowCheckedChanged(object sender, EventArgs e)
        {
            if (slot == null || slot.Item == null) return;

            var table = slot.Item.Adapter.Enchantments;
            var selected = boxName.SelectedItem as Data.Enchantment;
            Data.Enchantment enchantment = null;
            if (selected != null) table.TryGetValue(selected.id, out enchantment);

            editId.Enabled = boxAllow.Checked;

            // Without a selection there is nothing to clear; the list still has to be refilled.
            if (selected != null && enchantment == null && editLevel.Value == 0)
            {
                DeselectEnchantment();
                return;
            }

            boxName.Enabled = (slot.Item.Enchantable || boxAllow.Checked);
            foreach (var ench in table.Values)
            {
                if (boxAllow.Checked || Applies(ench))
                {
                    if (!boxName.Items.Contains(ench)) boxName.Items.Add(ench);
                }
                else if (boxName.Items.Contains(ench) &&
                         boxName.SelectedItem != ench) boxName.Items.Remove(ench);
            }

            if (selected == null) return;

            int level = EnchantLogic.LevelOf(slot.Item, selected.id) ?? (int)editLevel.Value;
            SetRange(EnchantLogic.Range(enchantment, Applies(enchantment), level,
                boxAllow.Checked));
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
