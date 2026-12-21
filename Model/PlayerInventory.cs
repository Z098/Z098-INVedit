using System;
using System.Collections.Generic;
using System.Linq;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit.Model
{
    /// <summary>
    /// The items of one player or .inv file. Writing changes only the slots that differ: an
    /// entry is replaced in place, added at the end or removed, and everything else in the
    /// lists stays as and where it is. A slot that differs is left with at most one entry:
    /// its repeated and Count 0 entries are removed with the write.
    /// </summary>
    /// <remarks>
    /// An entry is "shown" when it has an id, a Slot and a Count above 0, and its slot is
    /// known. When a slot is repeated, the last shown entry is the slot's item, as in the game.
    /// </remarks>
    internal sealed class PlayerInventory
    {
        /// <summary>The item of each occupied slot.</summary>
        readonly Dictionary<SlotKey, Item> items = new Dictionary<SlotKey, Item>();

        /// <summary>A copy of each shown entry as the file has it.</summary>
        readonly Dictionary<SlotKey, NbtTag> originals = new Dictionary<SlotKey, NbtTag>();

        /// <summary>The slots whose id the last <see cref="WriteTo"/> converted.</summary>
        readonly List<SlotKey> convertedSlots = new List<SlotKey>();

        /// <summary>A copy of the file's Inventory list, or null.</summary>
        NbtTag inventory;

        /// <summary>A copy of the file's EnderItems list, or null.</summary>
        NbtTag ender;

        /// <summary>Whether the loaded file's version has an offhand slot, which the window
        /// then shows even while it is empty.</summary>
        bool offhandShown;

        /// <summary>
        /// Whether the tab holds what the offhand is to contain, so that a save makes any
        /// target match it: its version has the slot, or there is an item in it.
        /// </summary>
        public bool HoldsOffhand
        {
            get { return offhandShown || items.Keys.Any(k => k.Group == SlotGroup.Offhand); }
        }

        /// <summary>
        /// Whether the tab holds an Ender Chest: the loaded file had the list. A new tab, or a
        /// .inv file without the list, writes only the slots that were filled, so that a
        /// target's chest is not emptied by a tab that never had one.
        /// </summary>
        public bool HoldsEnder { get { return ender != null; } }

        /// <summary>
        /// The Ender Chest slots of a target whose item a save would remove or replace. A tab
        /// that holds a chest empties the slots it has no item in; other tabs only touch the
        /// slots they fill. An item that a conversion rewrites counts as replaced.
        /// </summary>
        /// <param name="player">The target's player compound. It is not changed.</param>
        /// <returns>The slot numbers, 0 to 26.</returns>
        /// <exception cref="InvalidOperationException">The list has another tag type.
        /// </exception>
        public IList<int> EnderLosses(NbtTag player)
        {
            var target = new PlayerInventory();
            target.Index(FindList(player, SlotKey.EnderList), SlotKey.TryFromEnder);
            var lost = new List<int>();
            foreach (SlotKey key in SlotKey.All)
            {
                NbtTag entry;
                if (!target.originals.TryGetValue(key, out entry)) continue;
                Item item = this[key];
                if (item == null)
                {
                    if (HoldsEnder) lost.Add(key.Index);
                    continue;
                }
                NbtTag stack = item.tag.Clone();
                item.Adapter.WriteSlot(stack, key.SlotByte);
                if (!NbtCompare.AreEqual(entry, stack)) lost.Add(key.Index);
            }
            return lost;
        }

        /// <summary>The item of a slot, or null. Setting null empties the slot.</summary>
        /// <param name="key">The slot.</param>
        public Item this[SlotKey key]
        {
            get
            {
                Item item;
                return items.TryGetValue(key, out item) ? item : null;
            }
            set
            {
                if (value == null) items.Remove(key);
                else items[key] = value;
            }
        }

        /// <summary>Reads the lists of a player, or of the root of a .inv file.</summary>
        /// <param name="player">The compound holding Inventory and, maybe, EnderItems. It is
        /// not changed.</param>
        /// <param name="adapter">The adapter of the file, when the caller detected it; null to
        /// tell it from the player and the items.</param>
        /// <returns>The model.</returns>
        /// <exception cref="ArgumentException">Not a compound.</exception>
        /// <exception cref="InvalidOperationException">A list has another tag type.
        /// </exception>
        public static PlayerInventory Load(NbtTag player, IEraAdapter adapter = null)
        {
            var model = new PlayerInventory();
            int hidden = model.Read(player, false, adapter);
            if (hidden > 0)
                Logger.Info(hidden + " item entries are not shown and are kept unchanged.");
            return model;
        }

        /// <summary>
        /// Takes a player's lists as the file's content after a successful write, so that later
        /// changes are compared with what the file now holds. The items of the main and armor
        /// slots are kept (the window holds them); offhand and Ender Chest items are read
        /// again.
        /// </summary>
        /// <param name="player">The compound that was read or written.</param>
        /// <param name="adapter">As for <see cref="Load"/>.</param>
        /// <remarks>A window that shows the offhand or the Ender Chest must refill those slots
        /// afterwards (see <c>Page.RefillItems</c>).</remarks>
        public void Accept(NbtTag player, IEraAdapter adapter = null)
        {
            Read(player, true, adapter);
        }

        /// <summary>Copies the lists and reads their items.</summary>
        /// <param name="player">The compound to read.</param>
        /// <param name="keepShown">True to leave the main and armor items as they are.</param>
        /// <param name="adapter">The file's adapter, or null to tell it here.</param>
        /// <returns>The number of entries that are not shown.</returns>
        int Read(NbtTag player, bool keepShown, IEraAdapter adapter)
        {
            CheckCompound(player);
            NbtTag newInventory = FindList(player, SlotKey.InventoryList);
            NbtTag newEnder = FindList(player, SlotKey.EnderList);
            inventory = newInventory == null ? null : newInventory.Clone();
            ender = newEnder == null ? null : newEnder.Clone();

            originals.Clear();
            int hidden = Index(inventory, SlotKey.TryFromInventory)
                + Index(ender, SlotKey.TryFromEnder);

            // A player's DataVersion tells the era better than a single item can.
            if (adapter == null) adapter = EraAdapterBase.ForPlayer(player);
            offhandShown = adapter != null && adapter.HasOffhand;
            foreach (SlotKey key in SlotKey.All)
            {
                if (keepShown && (key.Group == SlotGroup.Main || key.Group == SlotGroup.Armor))
                    continue;
                NbtTag stack;
                if (!originals.TryGetValue(key, out stack)) items.Remove(key);
                else items[key] = adapter == null ? new Item(stack) : new Item(stack, adapter);
            }
            return hidden;
        }

        /// <summary>
        /// Writes the items into a freshly loaded player or .inv root. Main and armor slots are
        /// made to match the model, and so are the offhand and Ender Chest when the tab holds
        /// them (see <see cref="HoldsOffhand"/> and <see cref="HoldsEnder"/>), else only where
        /// the model's item was changed, so that what the tab never had is not replaced. In a
        /// 1.7 file,
        /// digit-only text ids of the written items become TAG_Short. The model's items are not
        /// changed, so that a failed save can be repeated (see <see cref="FixStringIds"/>).
        /// </summary>
        /// <param name="player">The target compound.</param>
        /// <param name="replaceFile">True for a .inv file that is new or is not the one that
        /// was loaded: its Inventory and EnderItems lists are first replaced by the loaded ones
        /// (or removed), so that entries that are not shown go along and nothing of the
        /// overwritten file is mixed in.</param>
        /// <returns>The number of ids converted in the written items.</returns>
        /// <exception cref="InvalidOperationException">A list has another tag type.
        /// </exception>
        public int WriteTo(NbtTag player, bool replaceFile = false)
        {
            CheckCompound(player);
            // Both checked before anything is written, so a bad file is left whole.
            FindList(player, SlotKey.InventoryList);
            FindList(player, SlotKey.EnderList);
            bool numericIds = UsesNumericIds(player); // before the list is changed
            if (replaceFile) CopyLists(player);

            convertedSlots.Clear();
            int repeated = 0;
            foreach (SlotKey key in SlotKey.All)
            {
                if (!IsAlwaysWritten(key) && !IsChanged(key)) continue;
                Item item = this[key];
                NbtTag stack = null;
                if (item != null)
                {
                    stack = item.tag.Clone();
                    // The slot it is in decides, whatever the item carried along.
                    item.Adapter.WriteSlot(stack, key.SlotByte);
                    if (numericIds && item.Era == FormatEra.A && Item.FixStringId(stack))
                        convertedSlots.Add(key);
                }
                repeated += Put(player, key, stack);
            }
            if (repeated > 0)
                Logger.Info(repeated + " repeated item entries of changed slots were removed.");
            return convertedSlots.Count;
        }

        /// <summary>
        /// The model to write into a world of a version: this one when every item that
        /// <see cref="WriteTo"/> would write is of it, else a copy with those converted. This
        /// model is not changed.
        /// </summary>
        /// <param name="target">The world's adapter.</param>
        /// <param name="converted">The model to write, or null when refused.</param>
        /// <param name="count">The number of items converted.</param>
        /// <param name="problems">One line for each item the version cannot take.</param>
        /// <returns>False when any item would be lost or changed in meaning.</returns>
        public bool TryConvert(IEraAdapter target, out PlayerInventory converted,
            out int count, out IList<string> problems)
        {
            var copy = new PlayerInventory
                { inventory = inventory, ender = ender, offhandShown = offhandShown };
            foreach (var pair in originals) copy.originals.Add(pair.Key, pair.Value);
            foreach (var pair in items) copy.items.Add(pair.Key, pair.Value);
            count = 0;
            problems = new List<string>();
            foreach (SlotKey key in SlotKey.All)
            {
                Item item = this[key];
                // An item of another era is left for the writer's check to refuse.
                if (item == null || item.Era != target.Era
                    || DragLogic.SameVersion(item.Adapter, target)
                    || !IsAlwaysWritten(key) && !IsChanged(key))
                    continue;
                Item result;
                string problem;
                if (item.TryConvert(target, key.SlotByte, out result, out problem))
                {
                    copy.items[key] = result;
                    count++;
                }
                else problems.Add(key + ": " + problem);
            }
            converted = problems.Count > 0 ? null : count > 0 ? copy : this;
            return problems.Count == 0;
        }

        /// <summary>After a successful save, converts the digit-only ids of the items whose
        /// written copy was converted. Items that were not written stay as they are.</summary>
        public void FixStringIds()
        {
            foreach (SlotKey key in convertedSlots)
            {
                Item item = this[key];
                if (item != null) Item.FixStringId(item.tag);
            }
        }

        /// <summary>Whether the tab holds the slot, so that the model decides it.</summary>
        bool IsAlwaysWritten(SlotKey key)
        {
            if (key.Group == SlotGroup.Offhand) return HoldsOffhand;
            return key.Group != SlotGroup.Ender || HoldsEnder;
        }

        /// <summary>Whether the slot's item differs from the loaded entry.</summary>
        bool IsChanged(SlotKey key)
        {
            NbtTag original;
            Item item = this[key];
            if (!originals.TryGetValue(key, out original)) return item != null;
            return item == null || !NbtCompare.AreEqual(original, item.tag);
        }

        /// <summary>Maps a Slot byte of one list to a slot.</summary>
        delegate bool SlotMap(byte slot, out SlotKey key);

        /// <summary>Records the shown entries of a list.</summary>
        /// <returns>The number of entries that are not shown.</returns>
        int Index(NbtTag list, SlotMap map)
        {
            int hidden = 0;
            if (list == null) return hidden;
            foreach (NbtTag entry in list)
            {
                byte slot;
                SlotKey key;
                if (!TryGetShownSlot(entry, out slot) || !map(slot, out key)) hidden++;
                else
                {
                    if (originals.ContainsKey(key)) hidden++;
                    originals[key] = entry;
                }
            }
            return hidden;
        }

        /// <summary>The Slot byte and Count of an entry, when both are readable.</summary>
        static bool TryGetSlot(NbtTag entry, out byte slot, out long count)
        {
            slot = 0;
            count = 0;
            NbtTag slotTag, countTag;
            long number;
            if (entry.Type != NbtTagType.Compound
                || !entry.TryGet("Slot", out slotTag) || !entry.TryGet("Count", out countTag)
                || !NbtNumbers.TryReadLong(slotTag, out number)
                || !NbtNumbers.TryReadLong(countTag, out count)
                || number < 0 || number > byte.MaxValue)
                return false;
            slot = (byte)number;
            return true;
        }

        /// <summary>The Slot byte of an entry that can be shown as an item.</summary>
        static bool TryGetShownSlot(NbtTag entry, out byte slot)
        {
            long count;
            return TryGetSlot(entry, out slot, out count) && count != 0
                && entry.Contains("id");
        }

        /// <summary>
        /// Makes the slot's item in the target equal to a stack; null empties the slot. The
        /// slot's item is its last shown entry. While that already matches, nothing is
        /// touched. Otherwise the slot is left with that stack only: the game reads the last
        /// entry of a slot and writes just one, so an earlier one must not come back.
        /// </summary>
        /// <returns>The number of other entries of the slot that were removed.</returns>
        static int Put(NbtTag player, SlotKey key, NbtTag stack)
        {
            NbtTag list = FindList(player, key.ListName);
            var entries = new List<int>(); // shown and Count 0 entries of this slot
            int last = -1; // the shown one among them that counts
            for (int i = 0; list != null && i < list.Count; i++)
            {
                byte slot;
                long count;
                if (!TryGetSlot(list[i], out slot, out count) || slot != key.SlotByte)
                    continue;
                if (count != 0 && !list[i].Contains("id")) continue;
                entries.Add(i);
                if (count != 0) last = i;
            }

            // A slot that was and stays empty keeps even its Count 0 entry.
            bool same = last < 0 ? stack == null
                : stack != null && NbtCompare.AreEqual(list[last], stack);
            if (same) return 0;

            if (last >= 0 && stack != null) list[last] = stack;
            int removed = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i] == last && stack != null) continue;
                list.RemoveAt(entries[i]); // from the end, so earlier indexes stay valid
                if (entries[i] != last) removed++;
            }
            if (last >= 0 || stack == null) return removed;

            // An empty list may have another element type (1.7 writes TAG_Byte).
            if (list == null || list.Count == 0 && list.ListType != NbtTagType.Compound)
            {
                // The indexer replaces an existing list in place, keeping the key order.
                player[key.ListName] = NbtTag.CreateList(NbtTagType.Compound);
                list = player[key.ListName];
            }
            list.Add(stack);
            return removed;
        }

        /// <summary>Makes the lists of a .inv file that is being replaced those that were
        /// loaded. An empty EnderItems list is copied too: it says that the tab holds an Ender
        /// Chest.</summary>
        void CopyLists(NbtTag player)
        {
            player[SlotKey.InventoryList] = inventory != null
                ? inventory.Clone() : NbtTag.CreateList(NbtTagType.Compound);
            NbtTag old;
            if (ender != null) player[SlotKey.EnderList] = ender.Clone();
            else if (player.TryGet(SlotKey.EnderList, out old)) old.Remove();
        }

        /// <summary>Refuses anything but a compound.</summary>
        static void CheckCompound(NbtTag player)
        {
            if (player == null || player.Type != NbtTagType.Compound)
                throw new ArgumentException("A compound is needed.", nameof(player));
        }

        /// <summary>A list of the player, or null when the key is missing.</summary>
        static NbtTag FindList(NbtTag player, string name)
        {
            NbtTag list;
            if (!player.TryGet(name, out list)) return null;
            if (list.Type != NbtTagType.List)
                throw new InvalidOperationException("The " + name + " tag is not a list.");
            return list;
        }

        /// <summary>
        /// Whether the player or .inv compound, as loaded, is in the 1.7 format: it has no
        /// DataVersion and no 1.8 player key, and without a 1.7 player key its list is not
        /// made of text names only.
        /// </summary>
        static bool UsesNumericIds(NbtTag parent)
        {
            if (parent.Contains("DataVersion")) return false;
            IEraAdapter player = EraAdapterBase.ForPlayer(parent);
            if (player != null) return player.Era == FormatEra.A;
            NbtTag list = FindList(parent, SlotKey.InventoryList);
            if (list == null) return true;
            bool named = false;
            foreach (NbtTag item in list)
            {
                NbtTag id;
                if (!item.TryGet("id", out id)) continue;
                if (NbtNumbers.IsInteger(id)) return true;
                named |= EraAdapterBase.Infer(item).Era == FormatEra.B;
            }
            return !named;
        }
    }
}
