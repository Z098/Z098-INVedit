using System;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free enchantment helpers, kept separate so they can be unit tested.</summary>
    internal static class EnchantLogic
    {
        /// <summary>The plain value of an id tag ("16"). Do not use tag + "": that gives the tag dump 'TAG_Short("id"): 16'.</summary>
        public static string IdText(NbtTag tag) { return tag.Value + ""; }

        /// <summary>
        /// Sets the level of an enchantment on an item (level 0 removes it and cleans up empty containers).
        /// Returns the enchantment compound, or null when it was removed. New ids are written as TAG_Short.
        /// </summary>
        public static NbtTag SetLevel(Item item, Data.Enchantment enchantment, short level)
        {
            NbtTag root = item.tag;
            NbtTag found = null;
            if (root.Contains("tag") && root["tag"].Contains("ench"))
                foreach (NbtTag ench in root["tag"]["ench"])
                    if (IdText(ench["id"]) == enchantment.id) { found = ench; break; }

            if (level != 0)
            {
                if (!root.Contains("tag")) root.Add("tag", NbtTag.CreateCompound());
                if (!root["tag"].Contains("ench")) root["tag"].Add("ench", NbtTag.CreateList(NbtTagType.Compound));
                if (found == null)
                {
                    short numericId;
                    object id = short.TryParse(enchantment.id, out numericId) ? (object)numericId : enchantment.id;
                    found = NbtTag.CreateCompound("id", id, "lvl", level);
                    root["tag"]["ench"].Add(found);
                    // Add may clone: fetch the stored tag
                    found = root["tag"]["ench"][root["tag"]["ench"].Count - 1];
                }
                else found["lvl"].Value = level;
                return found;
            }

            if (found != null)
            {
                found.Remove();
                if (root["tag"]["ench"].Count == 0) root["tag"]["ench"].Remove();
                if (root["tag"].Count == 0) root["tag"].Remove();
            }
            return null;
        }
    }
}
