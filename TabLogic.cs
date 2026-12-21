using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using INVedit.Formats;
using INVedit.Model;
using INVedit.Saves;

namespace INVedit
{
    /// <summary>Asks which player file to use; null when the user cancels.</summary>
    internal delegate string PlayerChooser(IList<string> playerFiles);

    /// <summary>A file that was read completely and can be shown in a tab.</summary>
    internal sealed class TabContent
    {
        /// <summary>The opened file.</summary>
        public WorldFile File;

        /// <summary>Its items.</summary>
        public PlayerInventory Inventory;

        /// <summary>How its items are stored.</summary>
        public IEraAdapter Adapter;
    }

    /// <summary>How opening a file ended. Without content, a refusal or an error says why; with
    /// none of the three the user cancelled.</summary>
    internal sealed class LoadResult
    {
        /// <summary>What was read, or null.</summary>
        public TabContent Content;

        /// <summary>Why the file must not be edited, or null.</summary>
        public string Refusal;

        /// <summary>The error that stopped the read, or null.</summary>
        public Exception Error;
    }

    /// <summary>
    /// Opening, reloading and saving of tabs, kept out of the window so that it can be tested.
    /// A tab only exists, and only stays, with a completely read file.
    /// </summary>
    internal static class TabLogic
    {
        /// <summary>A completely read file as a tab shows it.</summary>
        static TabContent Content(WorldFile file)
        {
            IEraAdapter adapter = file.Adapter;
            return new TabContent
            {
                File = file,
                Adapter = adapter,
                Inventory = PlayerInventory.Load(file.Player, adapter)
            };
        }

        /// <summary>The tab title of a file: the world folder for level.dat.</summary>
        public static string TabName(string path)
        {
            return SaveLogic.DisplayName(path);
        }

        /// <summary>Reads a file completely, asking for the player file when a level.dat has
        /// no player. Nothing is changed, and errors are returned, not thrown.</summary>
        /// <param name="path">A .dat or .inv file.</param>
        /// <param name="choose">The player file chooser.</param>
        public static LoadResult Load(string path, PlayerChooser choose)
        {
            var result = new LoadResult();
            try
            {
                WorldFile file = WorldFile.Open(path);
                if (file.Status == OpenStatus.NeedsPlayer)
                {
                    string player = choose(file.PlayerFiles);
                    if (player == null) return result;
                    file = WorldFile.Open(player);
                }
                if (file.Status != OpenStatus.Opened)
                {
                    result.Refusal = file.Message;
                    return result;
                }
                result.Content = Content(file);
            }
            catch (Exception ex) { result.Error = ex; }
            return result;
        }

        /// <summary>Adds an empty tab of a version and selects it.</summary>
        /// <param name="tabs">The tab control.</param>
        /// <param name="adapter">How the new tab's items are stored.</param>
        /// <param name="added">Called with the page before it is added.</param>
        public static Page NewTab(TabControl tabs, IEraAdapter adapter,
            Action<Page> added = null)
        {
            var page = new Page();
            page.Adapter = adapter;
            page.Text = "unnamed.inv";
            if (added != null) added(page);
            tabs.TabPages.Add(page);
            tabs.SelectedTab = page;
            return page;
        }

        /// <summary>The tab whose header is at a point of a tab control, or null.</summary>
        /// <param name="tabs">The tab control.</param>
        /// <param name="point">The point in its client coordinates.</param>
        public static TabPage TabAt(TabControl tabs, Point point)
        {
            for (int i = 0; i < tabs.TabPages.Count; ++i)
                if (tabs.GetTabRect(i).Contains(point)) return tabs.TabPages[i];
            return null;
        }

        /// <summary>Opens a file in a new tab. No tab is added unless the whole file was read.
        /// </summary>
        /// <param name="tabs">The tab control.</param>
        /// <param name="path">The file.</param>
        /// <param name="choose">The player file chooser.</param>
        /// <param name="added">Called with the new page before it is filled.</param>
        public static LoadResult OpenInto(TabControl tabs, string path, PlayerChooser choose,
            Action<Page> added = null)
        {
            LoadResult result = Load(path, choose);
            if (result.Content == null) return result;
            var page = new Page();
            if (added != null) added(page);
            page.Show(result.Content);
            tabs.TabPages.Add(page);
            tabs.SelectedTab = page;
            return result;
        }

        /// <summary>Reads a tab's file again. When that does not succeed, the tab is removed,
        /// so that what is left of it cannot be saved.</summary>
        /// <param name="tabs">The tab control.</param>
        /// <param name="page">A tab with a file.</param>
        /// <param name="choose">The player file chooser.</param>
        public static LoadResult Reload(TabControl tabs, Page page, PlayerChooser choose)
        {
            LoadResult result = Load(page.file, choose);
            if (result.Content == null) tabs.TabPages.Remove(page);
            else page.Show(result.Content);
            return result;
        }

        /// <summary>
        /// The file a "save to world" writes: the chosen player file for a level.dat without a
        /// player, else the file itself (the writer refuses what cannot be saved to).
        /// </summary>
        /// <returns>The path, or null when the user cancels.</returns>
        public static string WorldTarget(string path, PlayerChooser choose)
        {
            WorldFile file = WorldFile.Open(path);
            return file.Status == OpenStatus.NeedsPlayer ? choose(file.PlayerFiles) : path;
        }

        /// <summary>What the confirmation of a "save to world" adds about the offhand and
        /// Ender Chest. The slots are collected first and the target is read, not changed.
        /// </summary>
        /// <param name="page">The tab.</param>
        /// <param name="target">The file that would be written.</param>
        public static string ReplaceNote(Page page, string target)
        {
            page.CollectItems();
            IList<int> lost = null;
            try
            {
                WorldFile file = WorldFile.Open(target);
                if (file.Status == OpenStatus.Opened)
                    lost = page.inventory.EnderLosses(file.Player);
            }
            catch (Exception ex) { Logger.Error("Could not check the target's chest.", ex); }
            return SaveLogic.ReplacesText(
                page.inventory.HoldsOffhand, page.inventory.HoldsEnder, lost);
        }

        /// <summary>Saves a tab. Only a successful save changes which file the tab belongs to.
        /// </summary>
        /// <param name="page">The tab.</param>
        /// <param name="target">The file to write.</param>
        /// <param name="writer">The writer; null for a new one.</param>
        public static SaveResult Save(Page page, string target, SafeWriter writer = null)
        {
            string full = Path.GetFullPath(target);
            // After a save that could not be read back there is no baseline to check against.
            if (page.NeedsReload)
                return new SaveResult
                {
                    Status = SaveStatus.RefusedChanged,
                    Message = "Nothing was saved: reload this tab first."
                };
            page.CollectItems();
            SaveResult result = (writer ?? new SafeWriter()).Save(
                full, page.inventory, page.Adapter, page.source);
            if (result.Status != SaveStatus.Saved) return result;

            WorldFile saved = result.File;
            if (saved != null && saved.Status == OpenStatus.Opened)
            {
                // Items of another version were written as copies: show what the file holds.
                if (!DragLogic.SameVersion(page.Adapter, saved.Adapter))
                {
                    page.Show(Content(saved));
                    return result;
                }
                page.inventory.Accept(saved.Player, saved.Adapter);
                page.source = saved;
            }
            else
            {
                page.source = null;
                page.NeedsReload = true;
            }
            // The file is written, so the tab's items can now be changed to match it.
            if (result.Converted > 0) page.inventory.FixStringIds();
            // Accept read the offhand and Ender Chest again; show what the file holds.
            page.RefillItems();
            page.file = full;
            page.Text = TabName(full);
            page.changed = false;
            return result;
        }
    }
}
