using System.Collections.Generic;
using System.Linq;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free enchantment helpers, kept separate so they can be unit tested.</summary>
    internal static class EnchantLogic
    {
        /// <summary>The plain value of an id tag ("16"). Do not use tag + "": that gives the
        /// tag dump 'TAG_Short("id"): 16'.</summary>
        public static string IdText(NbtTag tag) { return tag.Value + ""; }

        /// <summary>The enchantments that apply to the item in its version, by catalog key.
        /// </summary>
        public static List<Data.Enchantment> Applicable(Item item)
        {
            string id = item.CatalogId;
            return item.Adapter.Enchantments.Values.Where(e => e.items.Contains(id)).ToList();
        }

        /// <summary>The stored level of an enchantment, or null when the item lacks it.
        /// </summary>
        public static int? LevelOf(Item item, string id)
        {
            foreach (var entry in item.Enchantments)
                if (entry.Key == id) return entry.Value;
            return null;
        }

        /// <summary>What the level box of the editor allows.</summary>
        /// <param name="enchantment">The enchantment, or null when the version does not know
        /// the id.</param>
        /// <param name="applies">Whether it applies to the item.</param>
        /// <param name="level">The stored (or shown) level, or null when not on the item.
        /// </param>
        /// <param name="allowAny">Whether the user allowed everything.</param>
        public static LevelRange Range(Data.Enchantment enchantment, bool applies, int? level,
            bool allowAny)
        {
            // A level that no short holds (an Int from a command) is shown but not editable:
            // any write would have to shorten it.
            if (level < short.MinValue || level > short.MaxValue)
                return new LevelRange(level.Value, level.Value, false);
            bool outside = level != null && enchantment != null
                && (level < 0 || level > enchantment.max);
            bool enabled = allowAny || (enchantment != null && applies && !outside);
            if (allowAny || enchantment == null || outside)
                return new LevelRange(short.MinValue, short.MaxValue, enabled);
            return new LevelRange(0, enchantment.max, enabled);
        }

        /// <summary>
        /// Sets the level of an enchantment on an item (level 0 removes it and cleans up empty
        /// containers). An existing level keeps its tag type; new entries are TAG_Short. Offer
        /// only the enchantments of the item's adapter.
        /// </summary>
        /// <returns>The enchantment compound, or null when there is none.</returns>
        public static NbtTag SetLevel(Item item, Data.Enchantment enchantment, short level)
        {
            return item.Adapter.WriteEnchantment(item.tag, enchantment.id, level);
        }
    }

    /// <summary>Limits of the level box.</summary>
    internal struct LevelRange
    {
        /// <summary>Lowest value.</summary>
        public int Minimum { get; }

        /// <summary>Highest value.</summary>
        public int Maximum { get; }

        /// <summary>Whether the level can be edited.</summary>
        public bool Enabled { get; }

        /// <summary>Sets all values.</summary>
        public LevelRange(int minimum, int maximum, bool enabled)
        {
            Minimum = minimum;
            Maximum = maximum;
            Enabled = enabled;
        }
    }
}
