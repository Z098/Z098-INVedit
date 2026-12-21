using System;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit.Tests.Builders
{
    /// <summary>
    /// Builds small synthetic players, level.dat trees and .inv files in the shape of each format
    /// era. Everything is made up; nothing comes from a real world.
    /// </summary>
    internal static class NbtSamples
    {
        /// <summary>A DataVersion typical of the era, or null for era A, which has none.
        /// </summary>
        /// <param name="era">A known era.</param>
        /// <returns>1343, 3700, 4189 or 5141 for B to E.</returns>
        public static int? DataVersionOf(FormatEra era)
        {
            switch (era)
            {
                case FormatEra.A: return null;
                case FormatEra.B: return 1343;
                case FormatEra.C: return 3700;
                case FormatEra.D: return 4189;
                case FormatEra.E: return 5141;
                default: throw new ArgumentOutOfRangeException(nameof(era));
            }
        }

        /// <summary>One inventory entry (a diamond sword) as the era stores it.</summary>
        /// <param name="era">A known era.</param>
        /// <param name="slot">The Slot byte.</param>
        /// <returns>The item compound.</returns>
        public static NbtTag Item(FormatEra era, byte slot = 0)
        {
            const string name = "minecraft:diamond_sword";
            switch (era)
            {
                case FormatEra.A:
                    return NbtTag.CreateCompound("id", (short)276, "Count", (byte)1,
                        "Slot", slot, "Damage", (short)0);
                case FormatEra.B:
                    return NbtTag.CreateCompound("id", name, "Count", (byte)1,
                        "Slot", slot, "Damage", (short)0);
                case FormatEra.C:
                    return NbtTag.CreateCompound("id", name, "Count", (byte)1, "Slot", slot,
                        "tag", NbtTag.CreateCompound("Damage", 0));
                case FormatEra.D:
                case FormatEra.E:
                    return NbtTag.CreateCompound("id", name, "count", 1, "Slot", slot,
                        "components", NbtTag.CreateCompound("minecraft:damage", 0));
                default:
                    throw new ArgumentOutOfRangeException(nameof(era));
            }
        }

        /// <summary>A list of compounds, as used for Inventory and EnderItems.</summary>
        /// <param name="items">The entries; none gives an empty list.</param>
        /// <returns>The list.</returns>
        public static NbtTag ItemList(params NbtTag[] items)
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
            foreach (NbtTag item in items)
                list.Add(item);
            return list;
        }

        /// <summary>A player compound with the era's usual keys and DataVersion.</summary>
        /// <param name="era">A known era.</param>
        /// <param name="empty">True for empty Inventory and EnderItems lists.</param>
        /// <returns>The player, which is also the root of a player .dat file.</returns>
        public static NbtTag Player(FormatEra era, bool empty = false)
        {
            NbtTag player = NbtTag.CreateCompound();
            if (era == FormatEra.A)
                player.Add("AttackTime", (short)0);
            else
            {
                player.Add("XpSeed", 0);
                player.Add("HurtByTimestamp", 0);
            }
            player.Add("Inventory", empty ? ItemList() : ItemList(Item(era)));
            player.Add("EnderItems", empty ? ItemList() : ItemList(Item(era, 12)));
            if (era == FormatEra.E)
                player.Add("equipment", NbtTag.CreateCompound());
            int? version = DataVersionOf(era);
            if (version.HasValue)
                player.Add("DataVersion", version.Value);
            return player;
        }

        /// <summary>A level.dat root. Era E has no Data.Player, as in 26.4.1.</summary>
        /// <param name="era">A known era.</param>
        /// <param name="empty">True for empty item lists.</param>
        /// <returns>The root compound.</returns>
        public static NbtTag Level(FormatEra era, bool empty = false)
        {
            NbtTag data = NbtTag.CreateCompound();
            if (era != FormatEra.A)
                data.Add("BorderSize", 60000000.0);
            int? version = DataVersionOf(era);
            if (version.HasValue)
                data.Add("DataVersion", version.Value);
            if (era != FormatEra.E)
                data.Add("Player", Player(era, empty));
            return NbtTag.CreateCompound("Data", data);
        }

        /// <summary>A .inv root: an Inventory list and optionally the era marker.</summary>
        /// <param name="marker">The marker value, or null for none (as 1.1.0 wrote).</param>
        /// <param name="items">The inventory entries.</param>
        /// <returns>The root compound.</returns>
        public static NbtTag Inv(string marker, params NbtTag[] items)
        {
            NbtTag root = NbtTag.CreateCompound("Inventory", ItemList(items));
            if (marker != null)
                root.Add(EraDetector.InvMarkerKey, marker);
            return root;
        }
    }
}
