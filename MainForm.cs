using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Resources;
using System.Net;
using System.ComponentModel;
using System.Diagnostics;

using INVedit.Formats;
using INVedit.Saves;

namespace INVedit
{
    /// <summary>The main window: the tabs, the item list and the tool bar.</summary>
    public partial class MainForm : Form, IScalable
    {
        // The editor windows (null while closed), the group buttons and the updater's state.
        EnchantForm enchantForm = null;
        EditForm editForm = null;
        ItemDataForm itemDataForm = null;
        List<CheckBox> groups = new List<CheckBox>();

        string[][] servers = new string[][]{
            new string[]{ "http://copy.mcft.net/mc/INVedit/", "version" },
            new string[]{ "http://mirror.mcmyadmin.com/copyboy/INVedit/", "version.txt" }
        };
        WebClient[] clients;
        List<string> download;
        List<byte[]> files;
        int current;
        int currentServer;
        int serversChecked;

        /// <summary>Builds the window and opens the given files.</summary>
        public MainForm(string[] files)
        {
            InitializeComponent();

            Data.Init("items.txt");

            labelVersion.Text = Data.mcVersion;

            boxItems.LargeImageList = Data.list;
            boxItems.ItemDrag += ItemDrag;

            foreach (Data.Group group in Data.groups.Values)
            {
                CheckBox box = new CheckBox();
                box.Size = new Size(26, 26);
                box.Location = new Point(Width - 215 + (groups.Count / 12) * 27,
                    29 + (groups.Count % 12) * 27);
                box.ImageList = Data.list;
                box.ImageIndex = group.imageIndex;
                box.Appearance = Appearance.Button;
                box.Checked = true;
                box.Tag = group;
                box.MouseDown += ItemMouseDown;
                Controls.Add(box);
                groups.Add(box);
            }
            Width += ((groups.Count - 1) / 12) * 27;

            UpdateItems();

            // Apply the user's font size and UI scale, then restore the last window position.
            UiScaler.Attach(this);
            RestoreWindowPosition();
            ApplyFront();

            foreach (string file in files)
                if (File.Exists(file)) Open(file);
        }

        /// <summary>The item images at the current scale, or null.</summary>
        ImageList scaledImages;

        /// <summary>Called by <see cref="UiScaler"/>: scales the pre-drawn images (item list
        /// and group buttons).</summary>
        public void ApplyScale(double factor)
        {
            try
            {
                int px = ScaleCalculator.Scale(16, factor);
                boxItems.TileSize = ScaleCalculator.Scale(new Size(140, 19), factor);

                // Same indices as Data.list, drawn with nearest neighbour so the pixel art stays
                // sharp.
                ImageList list = new ImageList()
                    { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(px, px) };
                for (int i = 0; i < Data.list.Images.Count; ++i)
                    using (Image original = Data.list.Images[i])
                        list.Images.Add(UiScaler.ScaleNearest(original, px, px));
                ImageList old = scaledImages;
                boxItems.LargeImageList = list;
                scaledImages = list;
                if (old != null) old.Dispose();

                foreach (CheckBox box in groups)
                {
                    Data.Group group = (Data.Group)box.Tag;
                    // Always one we created below (the design uses ImageList).
                    Image previous = box.Image;
                    using (Image original = Data.list.Images[group.imageIndex])
                        box.Image = UiScaler.ScaleNearest(original, px, px);
                    if (previous != null) previous.Dispose();
                }
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not scale the item images.", ex); }
        }

        /// <summary>Moves the window to where it was last closed.</summary>
        void RestoreWindowPosition()
        {
            try
            {
                Settings s = Settings.Current;
                if (!s.HasWindow) return;
                List<Rectangle> areas = new List<Rectangle>();
                foreach (Screen screen in Screen.AllScreens) areas.Add(screen.WorkingArea);
                // Only the saved position is restored: the window is FixedSingle and its size
                // always follows the font size and UI scale. The saved size (WindowWidth/Height)
                // is kept in the settings file for information only.
                Rectangle bounds = ScaleCalculator.ClampToAreas(
                    new Rectangle(new Point(s.WindowX, s.WindowY), Size), areas);
                StartPosition = FormStartPosition.Manual;
                Location = bounds.Location;
            }
            catch (Exception ex) { Logger.Error("Could not restore the window position", ex); }
        }

        /// <summary>Shows the settings and applies them.</summary>
        void BtnSettingsClick(object sender, EventArgs e)
        {
            try
            {
                Settings current = Settings.Current;
                using (SettingsForm form = new SettingsForm(current))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    form.ApplyTo(current);
                }
                if (!current.Save())
                    Diagnostics.ShowError("Could not save the settings.", current.LastSaveError);
                UiScaler.ApplyAll();
                ApplyFront();
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not change the settings.", ex); }
        }

        /// <summary>Applies the 'Keep INVedit in front of other programs' setting to the main
        /// window and the open editor windows.</summary>
        void ApplyFront()
        {
            FrontLogic.Apply(
                this, Settings.Current.KeepInFront, enchantForm, editForm, itemDataForm);
        }

        /// <summary>Remembers the window position.</summary>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (scaledImages != null) { scaledImages.Dispose(); scaledImages = null; }
            try
            {
                Rectangle bounds = (WindowState == FormWindowState.Normal) ? Bounds : RestoreBounds;
                Settings.Current.SetWindow(bounds.X, bounds.Y, bounds.Width, bounds.Height);
                Settings.Current.Save();
            }
            catch (Exception ex) { Logger.Error("Could not save the window position", ex); }
        }

        /// <summary>Opens a file in a new tab, or says why it cannot.</summary>
        void Open(string file)
        {
            try
            {
                LoadResult result = TabLogic.OpenInto(tabControl, file, ChoosePlayer,
                    page => { page.Changed += Change; Change(null); });
                if (result.Content == null) ReportLoad(result, file);
                else ShowTabState();
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not open the file.", ex); }
        }

        /// <summary>Shows the refusal or error of a failed load; nothing after a cancel.
        /// </summary>
        void ReportLoad(LoadResult result, string file)
        {
            string name = SaveLogic.DisplayName(file);
            if (result.Error != null)
                Diagnostics.ShowError("Could not open " + name + ".", result.Error);
            else if (result.Refusal != null)
                MessageBox.Show(this, result.Refusal, "Cannot open " + name,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Asks for one of a world's player files.</summary>
        string ChoosePlayer(IList<string> playerFiles)
        {
            using (PlayerChooserForm form = new PlayerChooserForm(playerFiles))
            {
                form.TopMost = TopMost;
                // Files from the command line open before the window is shown.
                return form.ShowDialog(Visible ? this : null) == DialogResult.OK
                    ? form.SelectedFile : null;
            }
        }

        /// <summary>Sets the title and buttons to match the selected tab.</summary>
        void ShowTabState()
        {
            Page page = (Page)tabControl.SelectedTab;
            Text = "INVedit - " + (page == null ? "Minecraft Inventory Editor" : page.Text);
            btnSave.Enabled = btnCloseTab.Enabled = tabControl.TabPages.Count > 0;
            btnReload.Enabled = page != null && page.file != null;
        }

        /// <summary>Writes a tab to a file, asking before another file is overwritten.
        /// </summary>
        void Save(Page page, string file, bool confirmed = false)
        {
            try
            {
                FileInfo info = new FileInfo(file);
                if (info.Exists && page.file != info.FullName && !confirmed)
                {
                    string str = "Are you sure you want to overwrite '" + info.Name + "'?";
                    DialogResult answer = MessageBox.Show(str, "Question",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                }
                SaveResult result = TabLogic.Save(page, info.FullName);
                if (result.Status != SaveStatus.Saved)
                {
                    ReportRefusedSave(page, info.FullName, result);
                    return;
                }
                ShowTabState();
                // The items may have been rewritten for the file.
                page.ItemChanged(false);
                Change(page.selected);
                if (result.Adapted > 0)
                    MessageBox.Show(this, result.Adapted + " items converted for "
                        + result.AdaptedFor + ".", "Saved",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (result.Converted > 0)
                {
                    string notice = SaveLogic.ConvertedIdsText(result.Converted);
                    Logger.Info(notice);
                    MessageBox.Show(this, notice, "Item ids converted",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                if (result.Warning != null)
                    MessageBox.Show(this, result.Warning, "Saved",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (page.NeedsReload)
                    MessageBox.Show(this, "The file was saved but could not be read again. "
                        + "Reload the tab before saving it once more.", "Saved",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not save the file.", ex); }
        }

        /// <summary>Says why nothing was saved, and offers a reload for a changed file.
        /// </summary>
        void ReportRefusedSave(Page page, string target, SaveResult result)
        {
            bool offer = result.Status == SaveStatus.RefusedChanged
                && string.Equals(page.file, target, StringComparison.OrdinalIgnoreCase);
            if (!offer)
            {
                MessageBox.Show(this, result.Message, "Not saved",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult answer = MessageBox.Show(this, result.Message
                + "\n\nReload it now? Unsaved changes will be lost.", "Not saved",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes) Reload(page);
        }

        /// <summary>Reads a tab's file again; the tab is closed when that fails.</summary>
        void Reload(Page page)
        {
            try
            {
                string file = page.file;
                LoadResult result = TabLogic.Reload(tabControl, page, ChoosePlayer);
                if (result.Content == null) ReportLoad(result, file);
                else page.ItemChanged(false);
                ShowTabState();
                Page shown = (Page)tabControl.SelectedTab;
                Change(shown == null ? null : shown.selected);
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not reload the file.", ex); }
        }

        /// <summary>Accepts dragged .inv and .dat files.</summary>
        protected override void OnDragEnter(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = ((string[])e.Data.GetData(DataFormats.FileDrop));
                foreach (string file in files)
                {
                    FileInfo info = new FileInfo(file);
                    if (info.Extension.ToLower() == ".inv" || info.Extension.ToLower() == ".dat")
                        e.Effect = DragDropEffects.Copy;
                }
            }
        }

        /// <summary>Opens the dropped files.</summary>
        protected override void OnDragDrop(DragEventArgs e)
        {
            OnDragEnter(e);
            BringToFront();
            if (e.Effect == DragDropEffects.None) return;
            string[] files = ((string[])e.Data.GetData(DataFormats.FileDrop));
            foreach (string file in files)
                if (File.Exists(file)) Open(file);
        }

        /// <summary>Fills the item list from the groups or the search.</summary>
        void UpdateItems()
        {
            boxItems.BeginUpdate();
            boxItems.Clear();
            if (boxSearch.Text == "" || boxSearch.Font.Italic)
            {
                foreach (CheckBox box in groups) if (box.Checked)
                        foreach (Data.Item item in ((Data.Group)box.Tag).items)
                            AddListed(item);
            }
            else
            {
                string typed = boxSearch.Text.Trim().ToLowerInvariant();
                List<Data.Item> byName = DragLogic.EntriesByName(typed);
                string id;
                short testShort;
                if (short.TryParse(boxSearch.Text, out testShort))
                {
                    id = testShort + "";
                    if (Data.items.ContainsKey(id))
                        foreach (Data.Item item in Data.items[id].Values)
                            AddListed(item);
                    else boxItems.Items.Add(
                        new ListViewItem("Unknown item " + id, 0) { Tag = new CatalogDrag(id) });
                }
                // A full id such as "minecraft:x"; one the tables lack is for 1.8 to 1.12.
                else if (typed.IndexOf(':') >= 0)
                {
                    foreach (Data.Item item in byName) AddListed(item);
                    if (byName.Count == 0 && !typed.EndsWith(":"))
                        boxItems.Items.Add(new ListViewItem("Unknown item " + typed, 0)
                            { Tag = new CatalogDrag(typed) });
                }
                else
                {
                    foreach (Data.Item item in byName) AddListed(item);
                    foreach (CheckBox box in groups) if (box.Checked)
                            foreach (Data.Item item in ((Data.Group)box.Tag).items)
                                if (!byName.Contains(item) && item.name.IndexOf(
                                        boxSearch.Text,
                                        StringComparison.InvariantCultureIgnoreCase) >= 0)
                                    AddListed(item);
                }
            }
            boxItems.EndUpdate();
        }

        /// <summary>Adds an items.txt entry to the item list.</summary>
        void AddListed(Data.Item item)
        {
            boxItems.Items.Add(new ListViewItem(item.name, item.imageIndex)
                { Tag = new CatalogDrag(item) });
        }

        /// <summary>Selects the item groups.</summary>
        void ItemMouseDown(object sender, MouseEventArgs e)
        {
            CheckBox self = (CheckBox)sender;
            bool changed = false;
            if (e.Button == MouseButtons.Left)
            {
                bool other = true;
                foreach (CheckBox box in groups)
                    if (box.Checked == (self != box))
                        other = false;
                foreach (CheckBox box in groups)
                    if (box.Checked == (self != box) || other)
                    {
                        changed = true;
                        box.Checked = (self == box) || other;
                    }
            }
            else if (e.Button == MouseButtons.Right)
            {
                self.Checked = !self.Checked;
                changed = true;
            }
            else return;
            self.Select();
            if (changed) UpdateItems();
            if (e.Button == MouseButtons.Left)
                self.Checked = !self.Checked;
        }

        /// <summary>Clears the search hint.</summary>
        void BoxSearchEnter(object sender, EventArgs e)
        {
            if (!boxSearch.Font.Italic) return;
            boxSearch.Font = new Font(boxSearch.Font, FontStyle.Regular);
            boxSearch.ForeColor = SystemColors.ControlText;
            boxSearch.Text = "";
        }

        /// <summary>Restores the search hint.</summary>
        void BoxSearchLeave(object sender, EventArgs e)
        {
            if (boxSearch.Text != "") return;
            boxSearch.Font = new Font(boxSearch.Font, FontStyle.Italic);
            boxSearch.ForeColor = Color.Gray;
            boxSearch.Text = "Search...";
        }

        /// <summary>Searches as the user types.</summary>
        void BoxSearchTextChanged(object sender, EventArgs e)
        {
            UpdateItems();
        }

        /// <summary>Drags a list entry; the target slot builds the stack.</summary>
        void ItemDrag(object sender, ItemDragEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            DoDragDrop(((ListViewItem)e.Item).Tag,
                DragDropEffects.Copy | DragDropEffects.Move);
        }

        /// <summary>Adds an empty 1.7 tab (the button and the first menu entry).</summary>
        void BtnNewClick(object sender, EventArgs e)
        {
            AddNewTab(EraAAdapter.Instance);
        }

        /// <summary>Adds an empty 1.8 to 1.12 tab. The exact version is not known, so it
        /// allows no more than 1.8 does.</summary>
        void BtnNew18Click(object sender, EventArgs e)
        {
            AddNewTab(EraBAdapter.UnknownVersion);
        }

        /// <summary>Adds an empty tab of a version.</summary>
        void AddNewTab(IEraAdapter adapter)
        {
            try
            {
                TabLogic.NewTab(tabControl, adapter,
                    page => { page.Changed += Change; Change(null); });
                ShowTabState();
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not add a tab.", ex); }
        }

        /// <summary>Asks for a file and opens it.</summary>
        void BtnOpenClick(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog() == DialogResult.OK)
                Open(openFileDialog.FileName);
        }

        /// <summary>Saves the tab as a .inv file.</summary>
        void BtnSaveClick(object sender, EventArgs e)
        {
            // Plain Save / Save As writes .inv files only. Worlds are saved from the drop-down
            // (Save to world).
            Page page = (Page)tabControl.SelectedTab;
            saveFileDialog.FileName = SaveLogic.SuggestInvName(page.file, page.Text);
            if (SaveLogic.IsInvFile(page.file))
                saveFileDialog.InitialDirectory = Path.GetDirectoryName(page.file);
            if (saveFileDialog.ShowDialog() == DialogResult.OK)
                Save(page, SaveLogic.EnsureInvExtension(saveFileDialog.FileName));
        }

        /// <summary>Reloads the tab, asking first when it has changes.</summary>
        void BtnReloadClick(object sender, EventArgs e)
        {
            Page page = (Page)tabControl.SelectedTab;
            if (page.changed)
            {
                DialogResult result = MessageBox.Show(
                    "Are you sure you want to reload this tab?\n" +
                    "All unsaved changes will be lost.", "Question",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes) return;
            }
            Reload(page);
        }

        /// <summary>Closes the tab, asking first when it has changes.</summary>
        void BtnCloseTabClick(object sender, EventArgs e)
        {
            if (((Page)tabControl.SelectedTab).changed)
            {
                DialogResult result = MessageBox.Show(
                    "Are you sure you want to close this tab?\n" +
                    "All unsaved changes will be lost.", "Question",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes) return;
            }

            tabControl.TabPages.Remove(tabControl.SelectedTab);
            if (tabControl.TabPages.Count == 0)
            {
                btnSave.Enabled = false;
                btnCloseTab.Enabled = false;
            }
        }

        /// <summary>Opens the enchantment editor.</summary>
        void BtnEnchantClick(object sender, EventArgs e)
        {
            btnEnchant.Enabled = false;
            enchantForm = new EnchantForm();
            enchantForm.Closed += delegate
            {
                btnEnchant.Enabled = true;
                enchantForm = null;
            };
            if (tabControl.SelectedTab != null)
                enchantForm.Update(((Page)tabControl.SelectedTab).selected);
            enchantForm.TopMost = TopMost;
            enchantForm.Show(this);
        }

        /// <summary>Opens the book editor.</summary>
        void BtnEditClick(object sender, EventArgs e)
        {
            btnEdit.Enabled = false;
            editForm = new EditForm();
            editForm.Closed += delegate
            {
                btnEdit.Enabled = true;
                editForm = null;
            };
            if (tabControl.SelectedTab != null)
                editForm.Update(((Page)tabControl.SelectedTab).selected);
            editForm.TopMost = TopMost;
            editForm.Show(this);
        }

        /// <summary>Opens the name, lore and owner editor.</summary>
        void BtnItemDataClick(object sender, EventArgs e)
        {
            btnItemData.Enabled = false;
            itemDataForm = new ItemDataForm();
            itemDataForm.Closed += delegate
            {
                btnItemData.Enabled = true;
                itemDataForm = null;
            };
            if (tabControl.SelectedTab != null)
                itemDataForm.Update(((Page)tabControl.SelectedTab).selected);
            itemDataForm.TopMost = TopMost;
            itemDataForm.Show(this);
        }

        /// <summary>Shows a slot in the open editors.</summary>
        void Change(ItemSlot slot)
        {
            if (enchantForm != null)
                enchantForm.Update(slot);
            if (editForm != null)
                editForm.Update(slot);
            if (itemDataForm != null)
                itemDataForm.Update(slot);
        }

        /// <summary>Copies the diagnostics report.</summary>
        void BtnDiagnosticsClick(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(Diagnostics.BuildReport(
                    tabControl.TabPages.Cast<Page>().Select(page => page.EraSummary)));
                MessageBox.Show(
                    "Diagnostics report copied to the clipboard.\nLog file: "
                        + Logger.CurrentLogPath,
                    "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Diagnostics.ShowError("Could not copy the diagnostics report.", ex);
            }
        }

        /// <summary>Shows the about window.</summary>
        void BtnAboutClick(object sender, EventArgs e)
        {
            using (AboutForm about = new AboutForm())
            {
                about.TopMost = TopMost;
                about.ShowDialog(this);
            }
        }

        /// <summary>Asks before unsaved tabs are lost.</summary>
        void MainFormFormClosing(object sender, FormClosingEventArgs e)
        {
            foreach (TabPage page in tabControl.TabPages)
                if (((Page)page).changed)
                {
                    DialogResult result = MessageBox.Show(
                        "Are you sure you want to close INVedit?\n" +
                        "There still are unsaved inventory tabs.", "Question",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (result != DialogResult.Yes) e.Cancel = true;
                    break;
                }
        }

        /// <summary>Switches tabs while an item is dragged over them.</summary>
        void TabControlDragOver(object sender, DragEventArgs e)
        {
            Point point = tabControl.PointToClient(new Point(e.X, e.Y));
            TabPage hover = TabLogic.TabAt(tabControl, point);
            if (hover == null || hover == tabControl.SelectedTab) return;
            if (DragLogic.Payload(e.Data) == null) return;
            tabControl.SelectedTab = hover;
            Change(((Page)tabControl.SelectedTab).selected);
        }

        /// <summary>Updates the title, buttons and editors.</summary>
        void TabControlSelected(object sender, TabControlEventArgs e)
        {
            if (e.TabPage != null)
            {
                Text = "INVedit - " + e.TabPage.Text;
                btnReload.Enabled = (((Page)e.TabPage).file != null);
                Change(((Page)tabControl.SelectedTab).selected);
            }
            else
            {
                Text = "INVedit - Minecraft Inventory Editor";
                btnReload.Enabled = false;
                Change(null);
            }

        }

        /// <summary>Marks the menu entry that asks for a file.</summary>
        static readonly object SaveToFileTag = new object();

        /// <summary>Fills a drop-down with one entry per world, or a disabled message when there
        /// are none.</summary>
        void FillWorldItems(ToolStripSplitButton button, string prefix)
        {
            button.DropDownItems.Clear();
            string folder = WorldsLogic.Resolve(Settings.Current.WorldsFolder);
            List<WorldEntry> worlds = WorldsLogic.FindWorlds(folder);
            if (worlds.Count == 0)
            {
                ToolStripItem none = button.DropDownItems.Add(WorldsLogic.EmptyMessage(folder));
                none.Enabled = false;
                return;
            }
            ResourceManager manager =
                new ResourceManager("INVedit.Resources", GetType().Assembly);
            Image world = (Image)manager.GetObject("world");
            foreach (WorldEntry entry in worlds)
            {
                ToolStripItem item = button.DropDownItems.Add(
                    prefix + "\u201E" + entry.Name + "\u201C", world);
                item.Tag = entry.LevelDat;
            }
        }

        /// <summary>Lists the worlds to open.</summary>
        void BtnOpenDropDownOpening(object sender, EventArgs e)
        {
            FillWorldItems(btnOpen, "Open from ");
        }

        /// <summary>Opens the chosen world.</summary>
        void BtnOpenDropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            string file = e.ClickedItem.Tag as string;
            if (file == null) return;
            // Close the menu first; open from the message queue so the menu is gone before any
            // dialog or work.
            DeferLogic.AfterClose(this, CloseOpenMenu, delegate { Open(file); });
        }

        /// <summary>Closes the Open drop-down.</summary>
        void CloseOpenMenu()
        {
            btnOpen.HideDropDown();
            btnOpen.DropDown.Close();
        }

        /// <summary>Closes the Save drop-down.</summary>
        void CloseSaveMenu()
        {
            btnSave.HideDropDown();
            btnSave.DropDown.Close();
        }

        /// <summary>Lists the worlds to save to.</summary>
        void BtnSaveDropDownOpening(object sender, EventArgs e)
        {
            FillWorldItems(btnSave, "Save to ");
            btnSave.DropDownItems.Add(new ToolStripSeparator());
            ToolStripItem other = btnSave.DropDownItems.Add(
                "Save to a world file (level.dat / playerdata)...");
            other.Tag = SaveToFileTag;
        }

        /// <summary>Saves to the chosen world or file.</summary>
        void BtnSaveDropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            Page page = (Page)tabControl.SelectedTab;
            if (page == null) return;
            string file = e.ClickedItem.Tag as string;
            bool chooseFile = e.ClickedItem.Tag == SaveToFileTag;
            if (file == null && !chooseFile) return;
            // Close the menu first; show the file dialog / confirmation from the message queue so
            // the menu is gone before they appear (otherwise the drop-down stays on top of them).
            DeferLogic.AfterClose(this, CloseSaveMenu, delegate
            {
                string target = file;
                if (chooseFile)
                {
                    using (OpenFileDialog dialog = new OpenFileDialog())
                    {
                        dialog.Title = "Save to a world file";
                        dialog.Filter = "Minecraft files (*.dat)|*.dat";
                        dialog.CheckFileExists = true;
                        if (dialog.ShowDialog(this) != DialogResult.OK) return;
                        target = dialog.FileName;
                    }
                }
                if (target == null) return;
                SaveToWorld(page, target);
            });
        }

        /// <summary>Overwrites an EXISTING world file after a clear confirmation; the writer
        /// makes the .backup copy first. A level.dat without a player asks for the player
        /// file.</summary>
        void SaveToWorld(Page page, string file)
        {
            if (!SaveLogic.IsDatFile(file) || !File.Exists(file))
            {
                MessageBox.Show(this,
                    "Select an existing Minecraft .dat file. INVedit cannot create a new one.",
                    "Save to world", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            try { file = TabLogic.WorldTarget(file, ChoosePlayer); }
            catch (Exception ex)
            {
                Diagnostics.ShowError("Could not read the world file.", ex);
                return;
            }
            if (file == null) return;
            string question = SaveLogic.ConfirmText(file) + TabLogic.ReplaceNote(page, file);
            DialogResult result = MessageBox.Show(this, question,
                "Save to world", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes) return;
            Save(page, file, true);
        }

        /// <summary>Checks for, downloads and installs an update.</summary>
        void BtnUpdateClick(object sender, EventArgs e)
        {
            switch (btnUpdate.Text)
            {
                case "Check for updates":
                    btnUpdate.Text = "Checking ...";
                    btnUpdate.Enabled = false;
                    currentServer = -1;
                    serversChecked = 0;
                    clients = new WebClient[servers.Length];
                    for (int i = 0; i < servers.Length; i++)
                    {
                        clients[i] = new WebClient();
                        clients[i].DownloadStringCompleted += VersionCompleted;
                        clients[i].DownloadDataCompleted += FileCompleted;
                        clients[i].DownloadProgressChanged += FileProgress;
                        clients[i].DownloadStringAsync(new Uri(servers[i][0] + servers[i][1]), i);
                    }
                    break;
                case "Download":
                    btnUpdate.Text = "";
                    btnUpdate.Enabled = false;
                    barUpdate.Visible = true;
                    barUpdate.Value = 0;
                    barUpdate.Maximum = download.Count * 100;
                    int current = 0;
                    files = new List<byte[]>();
                    Uri uri = new Uri(servers[currentServer][0] + download[current]);
                    clients[currentServer].DownloadDataAsync(uri);
                    break;
                case "Restart":
                    for (int i = 0; i < download.Count; i++)
                    {
                        string name = download[i];
                        byte[] data = files[i];
                        if (name == "INVedit.exe" ||
                            name == "NBT.dll") name = "_" + name;
                        File.WriteAllBytes(name, data);
                    }
                    if (File.Exists("_INVedit.exe"))
                        Process.Start("_INVedit.exe", "-update");
                    else Process.Start("INVedit.exe", "-update");
                    Application.Exit();
                    break;
            }
        }

        /// <summary>Reads a server's version list.</summary>
        void VersionCompleted(object sender, DownloadStringCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                serversChecked++;
                if (serversChecked == servers.Length)
                    btnUpdate.Text = "Error while checking for updates";
                return;
            }
            if (currentServer != -1) return;
            currentServer = (int)e.UserState;
            int version = 1;
            string[] lines = e.Result.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            download = new List<string>();
            foreach (string line in lines)
            {
                if (line == "") version++;
                else if (version > Data.version &&
                         !download.Contains(line)) download.Add(line);
            }
            if (download.Count > 0)
            {
                btnUpdate.Text = "Download";
                btnUpdate.Enabled = true;
            }
            else btnUpdate.Text = "No update available";
        }

        /// <summary>Shows the download progress.</summary>
        void FileProgress(object sender, DownloadProgressChangedEventArgs e)
        {
            barUpdate.Value = current * 100 + e.ProgressPercentage;
        }

        /// <summary>Keeps a downloaded file and starts the next.</summary>
        void FileCompleted(object sender, DownloadDataCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                btnUpdate.Text = "Download";
                btnUpdate.Enabled = true;
                barUpdate.Visible = false;
                Diagnostics.ShowError("The update download failed.", e.Error);
                return;
            }
            files.Add(e.Result);
            ++current;
            if (current == download.Count)
            {
                btnUpdate.Text = "Restart";
                btnUpdate.Enabled = true;
                barUpdate.Visible = false;
            }
            else
            {
                Uri uri = new Uri(servers[currentServer][0] + download[current]);
                clients[currentServer].DownloadDataAsync(uri);
            }
        }
    }
}
