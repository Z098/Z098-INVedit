using System;
using System.Collections.Generic;

namespace INVedit.Model
{
    /// <summary>The part of a player's storage a slot belongs to.</summary>
    internal enum SlotGroup
    {
        /// <summary>Hotbar (0 to 8) and main inventory (9 to 35).</summary>
        Main,

        /// <summary>The worn armor: feet (0), legs, chest, head (3).</summary>
        Armor,

        /// <summary>The second hand, from Minecraft 1.9 on.</summary>
        Offhand,

        /// <summary>The Ender Chest (0 to 26), stored in its own list.</summary>
        Ender
    }

    /// <summary>
    /// A slot named independently of how a file stores it. Eras A and B use the same list
    /// names and Slot bytes, so the mapping lives here; an era that stores slots differently
    /// has to move it into its adapter.
    /// </summary>
    internal struct SlotKey : IEquatable<SlotKey>
    {
        /// <summary>Number of hotbar and main slots.</summary>
        const int MainCount = 36;
        /// <summary>Number of armor slots.</summary>
        const int ArmorCount = 4;
        /// <summary>Number of Ender Chest slots.</summary>
        const int EnderCount = 27;
        /// <summary>Slot byte of the boots; the other armor follows.</summary>
        const byte FirstArmorByte = 100;
        /// <summary>The offhand slot, -106, as a byte.</summary>
        const byte OffhandByte = Formats.EraAdapterBase.OffhandSlot;

        /// <summary>The list that holds the inventory, offhand and armor.</summary>
        public const string InventoryList = "Inventory";
        /// <summary>The list that holds the Ender Chest.</summary>
        public const string EnderList = "EnderItems";

        /// <summary>Which part of the storage.</summary>
        public SlotGroup Group { get; }

        /// <summary>Position within the group.</summary>
        public int Index { get; }

        /// <summary>Use the factory methods, which keep the index in range.</summary>
        SlotKey(SlotGroup group, int index)
        {
            Group = group;
            Index = index;
        }

        /// <summary>The name of the list that stores the slot.</summary>
        public string ListName
        {
            get { return Group == SlotGroup.Ender ? EnderList : InventoryList; }
        }

        /// <summary>The Slot byte in that list.</summary>
        public byte SlotByte
        {
            get
            {
                if (Group == SlotGroup.Armor) return (byte)(FirstArmorByte + Index);
                return Group == SlotGroup.Offhand ? OffhandByte : (byte)Index;
            }
        }

        /// <summary>Every slot, in the order in which new entries are added to a list.
        /// </summary>
        public static IEnumerable<SlotKey> All
        {
            get
            {
                for (int i = 0; i < MainCount; i++) yield return new SlotKey(SlotGroup.Main, i);
                for (int i = 0; i < ArmorCount; i++)
                    yield return new SlotKey(SlotGroup.Armor, i);
                yield return new SlotKey(SlotGroup.Offhand, 0);
                for (int i = 0; i < EnderCount; i++)
                    yield return new SlotKey(SlotGroup.Ender, i);
            }
        }

        /// <summary>The slot that a Slot byte of the Inventory list names.</summary>
        /// <param name="slot">The Slot byte.</param>
        /// <param name="key">The slot.</param>
        /// <returns>False for a byte that names no known slot.</returns>
        public static bool TryFromInventory(byte slot, out SlotKey key)
        {
            key = default(SlotKey);
            if (slot < MainCount) key = new SlotKey(SlotGroup.Main, slot);
            else if (slot >= FirstArmorByte && slot < FirstArmorByte + ArmorCount)
                key = new SlotKey(SlotGroup.Armor, slot - FirstArmorByte);
            else if (slot == OffhandByte) key = new SlotKey(SlotGroup.Offhand, 0);
            else return false;
            return true;
        }

        /// <summary>The slot that a Slot byte of the EnderItems list names.</summary>
        /// <param name="slot">The Slot byte.</param>
        /// <param name="key">The slot.</param>
        /// <returns>False for a byte that names no known slot.</returns>
        public static bool TryFromEnder(byte slot, out SlotKey key)
        {
            key = slot < EnderCount ? new SlotKey(SlotGroup.Ender, slot) : default(SlotKey);
            return slot < EnderCount;
        }

        /// <inheritdoc/>
        public bool Equals(SlotKey other)
        {
            return Group == other.Group && Index == other.Index;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is SlotKey && Equals((SlotKey)obj);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return ((int)Group << 8) | Index;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return Group + " " + Index;
        }
    }
}
