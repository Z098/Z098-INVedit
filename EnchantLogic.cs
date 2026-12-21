using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free enchantment helpers, kept separate so they can be unit tested.</summary>
    internal static class EnchantLogic
    {
        /// <summary>The plain value of an id tag ("16"). Do not use tag + "": that gives the
        /// tag dump 'TAG_Short("id"): 16'.</summary>
        public static string IdText(NbtTag tag) { return tag.Value + ""; }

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
}
