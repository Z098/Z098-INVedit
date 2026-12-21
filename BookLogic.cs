using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free written-book helpers, kept separate so they can be unit tested.
    /// </summary>
    internal static class BookLogic
    {
        /// <summary>
        /// Signs or unsigns a book. The id keeps its stored type, and the pages are re-encoded
        /// when the era stores the two kinds of book differently. Signing writes the given
        /// title and author; unsigning removes them (the caller keeps the text).
        /// </summary>
        /// <returns>False, with nothing changed, when unsigning would lose page formatting.
        /// </returns>
        public static bool SetSigned(Item item, bool signed, string title, string author)
        {
            ItemKind from = item.Kind;
            ItemKind to = signed ? ItemKind.WrittenBook : ItemKind.WritableBook;
            NbtTag pages = null, extra;
            if (item.tag.TryGet("tag", out extra)) extra.TryGet("pages", out pages);

            // Convert every page before writing any, so a failure changes nothing.
            string[] converted = null;
            if (from != to && pages != null && pages.Type == NbtTagType.List
                && pages.ListType == NbtTagType.String)
            {
                converted = new string[pages.Count];
                for (int i = 0; i < pages.Count; i++)
                {
                    string text;
                    if (!item.Adapter.TryDecodePage(from, (string)pages[i], out text))
                        return false;
                    converted[i] = item.Adapter.EncodePage(to, text);
                }
            }

            item.Adapter.SetKind(item.tag, to);
            if (converted != null)
                for (int i = 0; i < converted.Length; i++)
                    pages[i].Value = converted[i];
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
            return true;
        }
    }
}
