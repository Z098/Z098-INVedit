using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free written-book helpers, kept separate so they can be unit tested.</summary>
    internal static class BookLogic
    {
        /// <summary>
        /// Signs (387) or unsigns (386) a book. The id keeps its stored type (see <see cref="Item.ID"/>).
        /// Signing writes the given title/author; unsigning removes them from the NBT (the caller keeps the text).
        /// </summary>
        public static void SetSigned(Item item, bool signed, string title, string author)
        {
            item.ID = signed ? "387" : "386";
            if (!item.tag.Contains("tag")) item.tag["tag"] = NbtTag.CreateCompound();
            NbtTag tag = item.tag["tag"];
            if (signed)
            {
                tag["title"] = NbtTag.Create(title ?? "");
                tag["author"] = NbtTag.Create(author ?? "");
            }
            else
            {
                if (tag.Contains("title")) tag["title"].Remove();
                if (tag.Contains("author")) tag["author"].Remove();
            }
        }
    }
}
