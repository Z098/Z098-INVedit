using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using INVedit.Formats;
using INVedit.Model;
using Minecraft.NBT;

namespace INVedit.Saves
{
    /// <summary>How a save ended. Only <see cref="Saved"/> changed the target.</summary>
    internal enum SaveStatus
    {
        /// <summary>The target's format does not fit the items.</summary>
        RefusedFormat,

        /// <summary>The target is not a file that can be saved to.</summary>
        RefusedTarget,

        /// <summary>Minecraft, or another program, has the world open.</summary>
        RefusedLocked,

        /// <summary>The file changed since it was opened; the user should reload it.</summary>
        RefusedChanged,

        /// <summary>An error stopped the save.</summary>
        Failed,

        /// <summary>The target holds the new contents.</summary>
        Saved
    }

    /// <summary>The outcome of <see cref="SafeWriter.Save"/>.</summary>
    internal sealed class SaveResult
    {
        /// <summary>How the save ended.</summary>
        public SaveStatus Status { get; internal set; }

        /// <summary>What to tell the user when nothing was saved; null after a save.</summary>
        public string Message { get; internal set; }

        /// <summary>A note about a successful save, or null.</summary>
        public string Warning { get; internal set; }

        /// <summary>The backup made before the write, or null.</summary>
        public string BackupPath { get; internal set; }

        /// <summary>The temporary file kept because a failed replace left no target.</summary>
        internal string KeptTemp { get; set; }

        /// <summary>The number of text item ids written as numbers.</summary>
        public int Converted { get; internal set; }

        /// <summary>The number of items converted for a world of another version.</summary>
        public int Adapted { get; internal set; }

        /// <summary>The version <see cref="Adapted"/> items were converted for.</summary>
        public string AdaptedFor { get; internal set; }

        /// <summary>The written file with its new baseline, to be kept by the tab. Null when
        /// nothing was saved, and also after a save whose file could not be read again: the tab
        /// then has to reload it.</summary>
        public WorldFile File { get; internal set; }
    }

    /// <summary>
    /// Writes the items of a tab into a .dat or .inv file without ever leaving it partly
    /// written: the new contents go to a temporary file beside it, are read back and compared,
    /// and only then take the target's place.
    /// </summary>
    internal sealed class SafeWriter
    {
        /// <summary>Ends the temporary file's name, after the target's name and a random part.
        /// </summary>
        public const string TempSuffix = ".invedit-tmp";

        /// <summary>Test hook: called with the temporary file's path before it is checked.
        /// </summary>
        internal Action<string> TempWritten { get; set; }

        /// <summary>Test hook: called with the target's path just before it is replaced.
        /// </summary>
        internal Action<string> BeforeReplace { get; set; }

        /// <summary>
        /// Saves into an existing file, or a new .inv. The caller then calls
        /// <see cref="PlayerInventory.Accept"/> with the result's player and, when ids were
        /// converted, <see cref="PlayerInventory.FixStringIds"/>. The model is otherwise not
        /// changed, so a failed save can be repeated.
        /// </summary>
        /// <param name="target">The file to write.</param>
        /// <param name="items">The tab's items.</param>
        /// <param name="era">The tab's era, A or B.</param>
        /// <param name="opened">The file the tab was opened from or last saved to; null for a
        /// new tab. Its baseline is checked when it is the target.</param>
        /// <returns>The outcome. File errors are reported here, not thrown.</returns>
        public SaveResult Save(string target, PlayerInventory items, FormatEra era,
            WorldFile opened = null)
        {
            return Save(target, items, era, null, opened);
        }

        /// <summary>As the other overload, for a tab whose version is known: a .inv file then
        /// records it.</summary>
        /// <param name="target">The file to write.</param>
        /// <param name="items">The tab's items.</param>
        /// <param name="tab">The tab's adapter.</param>
        /// <param name="opened">The file the tab was opened from or last saved to.</param>
        /// <returns>The outcome.</returns>
        public SaveResult Save(string target, PlayerInventory items, IEraAdapter tab,
            WorldFile opened = null)
        {
            if (tab == null)
                throw new ArgumentNullException(nameof(tab));
            return Save(target, items, tab.Era, tab, opened);
        }

        /// <summary>Runs a save and turns errors into a result.</summary>
        SaveResult Save(string target, PlayerInventory items, FormatEra era, IEraAdapter tab,
            WorldFile opened)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));
            if (items == null)
                throw new ArgumentNullException(nameof(items));
            var result = new SaveResult();
            Logger.Info("Save: started, tab era " + era + ", "
                + (SaveLogic.IsInvFile(target) ? ".inv" : ".dat") + " target.");
            var locks = new List<FileStream>();
            try
            {
                Write(Path.GetFullPath(target), items, era, tab, opened, locks, result);
            }
            catch (Exception ex)
            {
                Logger.Error("Save failed.", ex);
                // An error after the replace (re-reading for the baseline) is not a failure.
                if (result.Status != SaveStatus.Saved)
                    Stop(result, SaveStatus.Failed, "The file could not be saved: "
                        + ex.Message + BackupNote(result) + KeptNote(result));
            }
            finally
            {
                foreach (FileStream held in locks) held.Dispose();
            }
            if (result.Status != SaveStatus.Saved)
                Logger.Warn("Save stopped: " + result.Status);
            return result;
        }

        /// <summary>The steps of a save, in order. Every early return leaves the target as it
        /// was.</summary>
        void Write(string target, PlayerInventory items, FormatEra era, IEraAdapter tab,
            WorldFile opened, List<FileStream> locks, SaveResult result)
        {
            bool isInv = SaveLogic.IsInvFile(target);
            bool exists = File.Exists(target);
            bool isOpened = opened != null
                && string.Equals(opened.Path, target, StringComparison.OrdinalIgnoreCase);
            if (!DataVersionPolicy.IsEditable(era))
            {
                Stop(result, SaveStatus.RefusedFormat,
                    "Nothing was saved: the format of this tab is not one that can be saved.");
                return;
            }
            if (!exists && !isInv)
            {
                Stop(result, SaveStatus.RefusedTarget,
                    "Select an existing .dat file; INVedit cannot create a new one.");
                return;
            }
            // Held until the save is over, so the game cannot open the world meanwhile.
            if (!isInv && !TryLockWorld(target, locks))
            {
                Stop(result, SaveStatus.RefusedLocked, "Nothing was saved: the world is in "
                    + "use. Close the world in Minecraft first.");
                return;
            }

            Logger.Info("Save: world locks held: " + locks.Count + ".");

            byte[] original = null;
            WorldFile current = null;
            NbtDocument document;
            NbtTag player;
            if (exists)
            {
                DateTime time = File.GetLastWriteTimeUtc(target);
                original = File.ReadAllBytes(target);
                if (isOpened && !opened.Baseline.Matches(original, time))
                {
                    Stop(result, SaveStatus.RefusedChanged, "Nothing was saved: the file "
                        + "changed since it was opened. Reload it and edit it again.");
                    return;
                }
                Logger.Info(isOpened ? "Save: the file is unchanged since it was opened."
                    : "Save: no baseline for this target.");
                current = WorldFile.FromBytes(target, original, time);
                if (current.Status != OpenStatus.Opened)
                {
                    Stop(result, SaveStatus.RefusedTarget,
                        "Nothing was saved. " + current.Message);
                    return;
                }
                if (current.Era != FormatEra.Unknown && current.Era != era)
                {
                    Stop(result, SaveStatus.RefusedFormat, "Nothing was saved: the file is "
                        + "from " + current.Era.DisplayName() + " and these items are from "
                        + era.DisplayName() + ".");
                    return;
                }
                document = current.Document;
                player = current.Player;
            }
            else
            {
                player = NbtTag.CreateCompound(
                    "Inventory", NbtTag.CreateList(NbtTagType.Compound));
                document = new NbtDocument(player);
            }

            if (!isInv && LacksOffhandSupport(items, player, current.Detection.DataVersion))
            {
                Stop(result, SaveStatus.RefusedFormat, "Nothing was saved: this world is "
                    + "from a version without an offhand slot. Empty the offhand first.");
                return;
            }
            // The items know their versions, so no caller can skip this: a world of another
            // version gets converted copies, or nothing at all.
            if (!isInv && current != null)
            {
                IEraAdapter world = current.Adapter;
                PlayerInventory adapted;
                int count;
                IList<string> problems;
                if (!items.TryConvert(world, out adapted, out count, out problems))
                {
                    Stop(result, SaveStatus.RefusedFormat, "Nothing was saved. These items "
                        + "cannot be saved to " + world.VersionName + ":\n"
                        + string.Join("\n", problems));
                    return;
                }
                items = adapted;
                result.Adapted = count;
                result.AdaptedFor = world.VersionName;
            }
            if (isInv)
            {
                player[EraDetector.InvMarkerKey] = NbtTag.Create(era.ToString());
                RecordVersion(player, tab);
            }
            // A new or different .inv gets the tab's whole list; a world keeps its own
            // hidden entries.
            result.Converted = items.WriteTo(player, isInv && !(exists && isOpened));

            byte[] data = document.Serialize();
            if (!IsSound(data, target, document, current, era))
            {
                Stop(result, SaveStatus.RefusedFormat, "Nothing was saved: the result would "
                    + "not be a valid " + era.DisplayName() + " file. An item may be of "
                    + "another version.");
                return;
            }

            Logger.Info("Save: the new contents passed the format check.");

            // An overwritten .inv is backed up too: it may not be the opened one.
            if (exists)
            {
                result.BackupPath = BackupLogic.Create(target);
                Logger.Info("Save: backup made: " + Logger.Scrub(result.BackupPath));
            }
            if (!Replace(target, data, original, result))
                return;

            result.Status = SaveStatus.Saved;
            result.Warning = OlderTargetWarning(opened, isOpened, current, isInv);
            result.File = WorldFile.FromBytes(target, data, File.GetLastWriteTimeUtc(target));
            Logger.Info("Saved a file.");
        }

        /// <summary>Records in a .inv which version its items are of. What the file said
        /// before is removed, so that it never describes other items.</summary>
        /// <param name="root">The .inv root.</param>
        /// <param name="tab">The tab's adapter, or null when not known.</param>
        static void RecordVersion(NbtTag root, IEraAdapter tab)
        {
            NbtTag tag;
            if (root.TryGet("DataVersion", out tag)) tag.Remove();
            if (root.TryGet(WorldFile.InvVersionKey, out tag)) tag.Remove();
            if (tab == null || tab.Era != FormatEra.B || !tab.IsVersionKnown) return;
            if (tab.DataVersion != null)
                root["DataVersion"] = NbtTag.Create((int)tab.DataVersion.Value);
            else
                root[WorldFile.InvVersionKey] = NbtTag.Create(WorldFile.Version18);
        }

        /// <summary>Writes the bytes beside the target, checks them and moves them into its
        /// place.</summary>
        /// <param name="target">The file to replace or create.</param>
        /// <param name="data">The new contents.</param>
        /// <param name="original">The target's contents as read; null for a new file.</param>
        /// <param name="result">Receives the reason when this returns false.</param>
        /// <returns>True when the target holds the new contents.</returns>
        bool Replace(string target, byte[] data, byte[] original, SaveResult result)
        {
            // A name of its own, so that another instance, or a file kept by an earlier failure,
            // is never overwritten. It stays shorter than a backup name.
            string temp = target + "." + Guid.NewGuid().ToString("N").Substring(0, 8)
                + TempSuffix;
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    created = true;
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                Logger.Info("Save: temporary file written.");
                TempWritten?.Invoke(temp);
                if (!File.ReadAllBytes(temp).SequenceEqual(data))
                {
                    Stop(result, SaveStatus.Failed, "Nothing was saved: the new file did not "
                        + "read back as written." + BackupNote(result));
                    return false;
                }
                Logger.Info("Save: temporary file verified.");
                BeforeReplace?.Invoke(target);
                if (original == null)
                    File.Move(temp, target); // fails if a file has appeared meanwhile
                else if (!File.ReadAllBytes(target).SequenceEqual(original))
                {
                    Stop(result, SaveStatus.RefusedChanged, "Nothing was saved: the file "
                        + "changed during the save. Reload it and edit it again."
                        + BackupNote(result));
                    return false;
                }
                else
                {
                    // Windows can fail a replace after the target is already gone; the
                    // checked new file then takes its place.
                    try { File.Replace(temp, target, null); }
                    catch (Exception ex) when (!File.Exists(target) && File.Exists(temp))
                    {
                        Logger.Error("The replace removed the target; moving the new file.", ex);
                        File.Move(temp, target);
                    }
                }
                Logger.Info(original == null ? "Save: new file moved into place."
                    : "Save: target replaced.");
                return true;
            }
            finally
            {
                if (created) CleanUp(temp, target, original != null, result);
            }
        }

        /// <summary>
        /// Removes a temporary file that is left over, unless the target is gone and the
        /// temporary file is the only copy of the new contents.
        /// </summary>
        static void CleanUp(string temp, string target, bool hadTarget, SaveResult result)
        {
            try
            {
                if (hadTarget && !File.Exists(target) && File.Exists(temp))
                {
                    result.KeptTemp = temp;
                    Logger.Warn("The target is missing; the temporary file is kept.");
                }
                else if (File.Exists(temp))
                    File.Delete(temp);
            }
            catch (Exception ex) { Logger.Error("Could not clean up a temporary file.", ex); }
        }

        /// <summary>Names the temporary file when a failed replace left it as the only new
        /// copy.</summary>
        static string KeptNote(SaveResult result)
        {
            return result.KeptTemp == null ? "" : " The new contents are in " + result.KeptTemp;
        }

        /// <summary>
        /// Whether the new bytes parse back to the same tree and are still detected as the
        /// tab's era, which catches items of another era that the game would read as empty.
        /// </summary>
        static bool IsSound(byte[] data, string target, NbtDocument document, WorldFile current,
            FormatEra era)
        {
            WorldFile check = WorldFile.FromBytes(target, data, DateTime.MinValue);
            if (!NbtCompare.AreEqual(document.Root, check.Document.Root))
                return false;
            if (check.Status == OpenStatus.Opened && check.Era == era)
                return true;
            // A file told apart only by its items shows nothing once they are all removed.
            return current != null && current.Era == era && HasNoItems(check.Document.Root);
        }

        /// <summary>Whether no item list anywhere under the root or player has an entry.
        /// </summary>
        static bool HasNoItems(NbtTag root)
        {
            NbtTag data, player = root, list;
            if (root.TryGet("Data", out data) && !data.TryGet("Player", out player))
                return false;
            foreach (string name in new[] { "Inventory", "EnderItems" })
                if (player.TryGet(name, out list) && list.Count > 0)
                    return false;
            return true;
        }

        /// <summary>An occupied offhand needs a world with a DataVersion (1.9 or later),
        /// unless the world already has an offhand entry.</summary>
        static bool LacksOffhandSupport(PlayerInventory items, NbtTag player,
            long? dataVersion)
        {
            SlotKey offhand = SlotKey.All.First(k => k.Group == SlotGroup.Offhand);
            // The detected version: a level.dat may hold it in Data only, not in Data.Player.
            if (items[offhand] == null || dataVersion != null)
                return false;
            NbtTag list, slot;
            long number;
            return !(player.TryGet("Inventory", out list) && list.Any(entry =>
                entry.Type == NbtTagType.Compound && entry.TryGet("Slot", out slot)
                && NbtNumbers.TryReadLong(slot, out number) && number == offhand.SlotByte));
        }

        /// <summary>
        /// Opens the world's session.lock for exclusive use. The game holds it open from 1.13
        /// on; older versions do not, and for them only the baseline check applies.
        /// </summary>
        /// <returns>False when the lock file exists and cannot be opened.</returns>
        static bool TryLockWorld(string target, List<FileStream> locks)
        {
            string folder = Path.GetDirectoryName(target);
            var worlds = new List<string> { folder };
            string name = Path.GetFileName(folder);
            // Player files sit in playerdata, players or (26.x) players/data.
            if (IsName(name, "playerdata") || IsName(name, "players"))
                worlds.Add(Path.GetDirectoryName(folder));
            string parent = Path.GetDirectoryName(folder);
            if (IsName(name, "data") && parent != null
                && IsName(Path.GetFileName(parent), "players"))
                worlds.Add(Path.GetDirectoryName(parent));

            foreach (string world in worlds)
            {
                if (world == null) continue;
                string file = Path.Combine(world, "session.lock");
                if (!File.Exists(file)) continue;
                try
                {
                    locks.Add(new FileStream(file, FileMode.Open, FileAccess.Read,
                        FileShare.None));
                }
                catch (Exception ex) when (ex is IOException
                    || ex is UnauthorizedAccessException)
                {
                    Logger.Warn("session.lock cannot be opened: " + ex.GetType().Name);
                    return false;
                }
            }
            return true;
        }

        /// <summary>Compares folder names as Windows does.</summary>
        static bool IsName(string name, string expected)
        {
            return string.Equals(name, expected, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The note for items saved into another world of an older version within the
        /// same era.</summary>
        static string OlderTargetWarning(WorldFile opened, bool isOpened, WorldFile current,
            bool isInv)
        {
            if (isInv || isOpened || opened == null || current == null)
                return null;
            long? from = opened.Detection.DataVersion;
            if (from == null || (current.Detection.DataVersion ?? 0) >= from)
                return null;
            return "That world is from an older Minecraft version than these items; newer "
                + "items or features may be missing in game.";
        }

        /// <summary>Names the backup in a failure message.</summary>
        static string BackupNote(SaveResult result)
        {
            return result.BackupPath == null ? "" : " A backup is at " + result.BackupPath;
        }

        /// <summary>Records why nothing was saved.</summary>
        static void Stop(SaveResult result, SaveStatus status, string message)
        {
            result.Status = status;
            result.Message = message;
        }
    }
}
