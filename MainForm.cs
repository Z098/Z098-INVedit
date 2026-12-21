using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Resources;
using System.Net;
using System.ComponentModel;
using System.Diagnostics;

using INVedit.Model;
using Minecraft.NBT;

namespace INVedit
{
    public partial class MainForm : Form, IScalable
    {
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

        void Open(string file)
        {
            Page page = new Page();
            page.Changed += Change;
            Change(null);
            Open(page, file);
            tabControl.TabPages.Add(page);
            tabControl.SelectedTab = page;
        }

        void Open(Page page, string file)
        {
            try
            {
                FileInfo info = new FileInfo(file);
                page.file = info.FullName;
                if (info.Name == "level.dat") { page.Text = info.Directory.Name; }
                else { page.Text = info.Name; }
                Text = "INVedit - " + page.Text;
                page.changed = false;
                btnSave.Enabled = true;
                btnCloseTab.Enabled = true;
                btnReload.Enabled = true;
                NbtTag tag = NbtTag.Load(file);
                if (tag.Type == NbtTagType.Compound && tag.Contains("Data")) { tag = tag["Data"]; }
                if (tag.Type == NbtTagType.Compound && tag.Contains("Player"))
                    tag = tag["Player"];
                if (tag.Type == NbtTagType.Compound && tag.Contains("Inventory"))
                    tag = tag["Inventory"];
                if (tag.Name != "Inventory") { throw new Exception("Can't find Inventory tag."); }
                // Read completely before the tab changes; tag is the list, its parent the player.
                PlayerInventory model = PlayerInventory.Load(tag.Parent);
                page.inventory = model;
                Page.Fill(model, page.slots);
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not complete the operation.", ex); }
        }

        /// <summary>Writes a tab to a file, backing up an existing .dat first.</summary>
        void Save(Page page, string file, bool confirmed = false)
        {
            try
            {
                FileInfo info = new FileInfo(file);
                if (info.Exists && page.file != info.FullName && !confirmed)
                {
                    string str;
                    if (info.Name == "level.dat")
                        str = "Are you sure you want to overwrite " + info.Directory.Name + "?";
                    else str = "Are you sure you want to overwrite '" + info.Name + "'?";
                    DialogResult result = MessageBox.Show(str, "Question",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (result != DialogResult.Yes) return;
                }
                // page.file only changes after the save succeeds (a failure keeps the old file)
                string target = info.FullName;
                NbtTag root, tag;
                if (info.Exists)
                {
                    root = NbtTag.Load(target);
                    tag = root;
                }
                else
                {
                    if (info.Extension.ToLower() == ".dat")
                    {
                        MessageBox.Show("You can't create a new Minecraft level/player file.\n" +
                                        "Select an existing one instead.", "Error",
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    root = NbtTag.CreateCompound(
                        "Inventory", NbtTag.CreateList(NbtTagType.Compound));
                    tag = root;
                }
                if (tag.Type == NbtTagType.Compound && tag.Contains("Data")) { tag = tag["Data"]; }
                if (tag.Type == NbtTagType.Compound && tag.Contains("Player"))
                    tag = tag["Player"];
                if (tag.Type != NbtTagType.Compound || !tag.Contains("Inventory"))
                    throw new Exception("Can't find Inventory tag.");
                // A new or different .inv gets the tab's whole list; a world keeps its own
                // hidden entries.
                bool replaceFile = !info.Exists
                    || page.file != target && SaveLogic.IsInvFile(target);
                Page.Collect(page.inventory, page.slots);
                int converted = page.inventory.WriteTo(tag, replaceFile);
                if (info.Exists && info.Extension.ToLower() == ".dat")
                {
                    // A new timestamped backup must exist before the world is overwritten.
                    // If it cannot be made, abort with nothing written.
                    try { BackupLogic.Create(target); }
                    catch (Exception bex)
                    {
                        Diagnostics.ShowError("The save was cancelled because a backup of "
                            + SaveLogic.DisplayName(target) + " could not be made. Nothing was "
                            + "written and the world was not changed.", bex);
                        return;
                    }
                }
                root.Save(target);
                page.inventory.Accept(tag);
                page.file = target;
                if (info.Name == "level.dat") { page.Text = info.Directory.Name; }
                else { page.Text = info.Name; }
                Text = "INVedit - " + page.Text;
                page.changed = false;
                btnReload.Enabled = true;
                if (converted > 0)
                {
                    // The file is written, so the tab's items can now be changed to match it.
                    page.inventory.FixStringIds();
                    string notice = SaveLogic.ConvertedIdsText(converted);
                    Logger.Info(notice);
                    MessageBox.Show(this, notice, "Item ids converted",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not complete the operation.", ex); }
        }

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
        protected override void OnDragDrop(DragEventArgs e)
        {
            OnDragEnter(e);
            BringToFront();
            if (e.Effect == DragDropEffects.None) return;
            string[] files = ((string[])e.Data.GetData(DataFormats.FileDrop));
            foreach (string file in files)
                if (File.Exists(file)) Open(file);
        }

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
                string id;
                short testShort;
                if (short.TryParse(boxSearch.Text, out testShort))
                {
                    id = testShort + "";
                    if (Data.items.ContainsKey(id))
                        foreach (Data.Item item in Data.items[id].Values)
                            AddListed(item);
                    else boxItems.Items.Add(
                        new ListViewItem("Unknown item " + id, 0) { Tag = new Item(id) });
                }
                else foreach (CheckBox box in groups) if (box.Checked)
                            foreach (Data.Item item in ((Data.Group)box.Tag).items)
                                if (item.name.IndexOf(boxSearch.Text,
                                        StringComparison.InvariantCultureIgnoreCase) >= 0)
                                    AddListed(item);
            }
            boxItems.EndUpdate();
        }

        /// <summary>Adds an items.txt entry to the item list.</summary>
        void AddListed(Data.Item item)
        {
            boxItems.Items.Add(new ListViewItem(item.name, item.imageIndex)
                { Tag = new Item(item.id, 0, 0, item.damage) });
        }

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

        void BoxSearchEnter(object sender, EventArgs e)
        {
            if (!boxSearch.Font.Italic) return;
            boxSearch.Font = new Font(boxSearch.Font, FontStyle.Regular);
            boxSearch.ForeColor = SystemColors.ControlText;
            boxSearch.Text = "";
        }

        void BoxSearchLeave(object sender, EventArgs e)
        {
            if (boxSearch.Text != "") return;
            boxSearch.Font = new Font(boxSearch.Font, FontStyle.Italic);
            boxSearch.ForeColor = Color.Gray;
            boxSearch.Text = "Search...";
        }

        void BoxSearchTextChanged(object sender, EventArgs e)
        {
            UpdateItems();
        }

        void ItemDrag(object sender, ItemDragEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Item item = (Item)((ListViewItem)e.Item).Tag;
            item = new Item(item.ID, item.Preferred, 0, item.Damage);
            DoDragDrop(item, DragDropEffects.Copy | DragDropEffects.Move);
        }

        void BtnNewClick(object sender, EventArgs e)
        {
            Page page = new Page();
            page.Changed += Change;
            Change(null);
            page.Text = "unnamed.inv";
            Text = "INVedit - unnamed.inv";
            tabControl.TabPages.Add(page);
            tabControl.SelectedTab = page;
            btnSave.Enabled = true;
            btnCloseTab.Enabled = true;
            btnReload.Enabled = false;
        }

        void BtnOpenClick(object sender, EventArgs e)
        {
            if (openFileDialog.ShowDialog() == DialogResult.OK)
                Open(openFileDialog.FileName);
        }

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

        void BtnReloadClick(object sender, EventArgs e)
        {
            if (((Page)tabControl.SelectedTab).changed)
            {
                DialogResult result = MessageBox.Show(
                    "Are you sure you want to reload this tab?\n" +
                    "All unsaved changes will be lost.", "Question",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result != DialogResult.Yes) return;
            }
            try
            {
                Page page = (Page)tabControl.SelectedTab;
                Open(page, page.file);
                page.ItemChanged(false);
            }
            catch (Exception ex) { Diagnostics.ShowError("Could not complete the operation.", ex); }
        }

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

        void Change(ItemSlot slot)
        {
            if (enchantForm != null)
                enchantForm.Update(slot);
            if (editForm != null)
                editForm.Update(slot);
            if (itemDataForm != null)
                itemDataForm.Update(slot);
        }

        void BtnDiagnosticsClick(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(Diagnostics.BuildReport());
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

        void BtnAboutClick(object sender, EventArgs e)
        {
            using (AboutForm about = new AboutForm())
            {
                about.TopMost = TopMost;
                about.ShowDialog(this);
            }
        }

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

        void TabControlDragOver(object sender, DragEventArgs e)
        {
            Point point = tabControl.PointToClient(new Point(e.X, e.Y));
            TabPage hover = null;
            for (int i = 0; i < tabControl.TabPages.Count; ++i)
                if (tabControl.GetTabRect(i).Contains(point))
                {
                    hover = tabControl.TabPages[i];
                    break;
                }
            if (hover == null || hover == tabControl.SelectedTab) return;
            if (!e.Data.GetDataPresent(typeof(Item))) return;
            tabControl.SelectedTab = hover;
            Change(((Page)tabControl.SelectedTab).selected);
        }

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

        void BtnOpenDropDownOpening(object sender, EventArgs e)
        {
            FillWorldItems(btnOpen, "Open from ");
        }

        void BtnOpenDropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            string file = e.ClickedItem.Tag as string;
            if (file == null) return;
            // Close the menu first; open from the message queue so the menu is gone before any
            // dialog or work.
            DeferLogic.AfterClose(this, CloseOpenMenu, delegate { Open(file); });
        }

        void CloseOpenMenu()
        {
            btnOpen.HideDropDown();
            btnOpen.DropDown.Close();
        }

        void CloseSaveMenu()
        {
            btnSave.HideDropDown();
            btnSave.DropDown.Close();
        }

        void BtnSaveDropDownOpening(object sender, EventArgs e)
        {
            FillWorldItems(btnSave, "Save to ");
            btnSave.DropDownItems.Add(new ToolStripSeparator());
            ToolStripItem other = btnSave.DropDownItems.Add(
                "Save to a world file (level.dat / playerdata)...");
            other.Tag = SaveToFileTag;
        }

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

        /// <summary>Overwrites an EXISTING world file after a clear confirmation; Save makes the
        /// .backup copy first.</summary>
        void SaveToWorld(Page page, string file)
        {
            if (!SaveLogic.IsDatFile(file) || !File.Exists(file))
            {
                MessageBox.Show(this,
                    "Select an existing Minecraft .dat file. INVedit cannot create a new one.",
                    "Save to world", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            DialogResult result = MessageBox.Show(this, SaveLogic.ConfirmText(file),
                "Save to world", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes) return;
            Save(page, file, true);
        }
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
        void FileProgress(object sender, DownloadProgressChangedEventArgs e)
        {
            barUpdate.Value = current * 100 + e.ProgressPercentage;
        }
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
