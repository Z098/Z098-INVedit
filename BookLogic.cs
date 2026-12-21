using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>UI-free written-book helpers, kept separate so they can be unit tested.
    /// </summary>
    internal static class BookLogic
    {
        /// <summary>Whether the item is a book that the editor handles.</summary>
        public static bool IsBook(Item item)
        {
            return item != null && (item.Kind == ItemKind.WritableBook
                || item.Kind == ItemKind.WrittenBook);
        }

        /// <summary>A text such as "title" or "author", or null. Reading changes nothing.
        /// </summary>
        public static string ReadText(Item item, string key)
        {
            NbtTag value = Child(item, key);
            return value != null && value.Type == NbtTagType.String ? (string)value : null;
        }

        /// <summary>Stores a text such as "title" or "author".</summary>
        public static void WriteText(Item item, string key, string text)
        {
            if (HasDamagedExtra(item) || ReadText(item, key) == text) return;
            EnsureExtra(item)[key] = NbtTag.Create(text);
        }

        /// <summary>The number of stored pages.</summary>
        public static int PageCount(Item item)
        {
            NbtTag pages = Child(item, "pages");
            return pages != null && pages.Type == NbtTagType.List ? pages.Count : 0;
        }

        /// <summary>The text of a page; "" for a page that is not stored.</summary>
        /// <param name="item">The book.</param>
        /// <param name="index">The page, from 0.</param>
        /// <param name="text">The plain text, or the stored text when this fails.</param>
        /// <returns>False when the page cannot be edited as plain text without loss.</returns>
        public static bool TryReadPage(Item item, int index, out string text)
        {
            text = "";
            if (HasDamagedExtra(item)) return false;
            NbtTag pages = Child(item, "pages");
            if (pages == null) return true;
            if (pages.Type != NbtTagType.List
                || (pages.Count > 0 && pages.ListType != NbtTagType.String))
                return false;
            return index >= pages.Count
                || item.Adapter.TryDecodePage(item.Kind, (string)pages[index], out text);
        }

        /// <summary>Stores the text of a page in the version's encoding. Missing pages before
        /// it are added empty; emptying the last page removes the empty pages at the end, but
        /// never the first. An unchanged text leaves the stored form alone.</summary>
        /// <returns>True when the book was changed.</returns>
        public static bool WritePage(Item item, int index, string text)
        {
            string old;
            if (!TryReadPage(item, index, out old) || text == old) return false;

            NbtTag extra = EnsureExtra(item);
            if (!extra.Contains("pages"))
                extra.Add("pages", NbtTag.CreateList(NbtTagType.String));
            NbtTag pages = extra["pages"];
            if (pages.Count == 0) pages.ListType = NbtTagType.String;
            string empty = item.Adapter.EncodePage(item.Kind, "");
            while (pages.Count <= index) pages.Add((object)empty);
            pages[index].Value = item.Adapter.EncodePage(item.Kind, text);

            if (text == "" && index == pages.Count - 1)
                for (int p = index; p > 0; p--)
                {
                    if (!TryReadPage(item, p, out old) || old != "") break;
                    pages[p].Remove();
                }
            return true;
        }

        /// <summary>Whether the book's "tag" is not a compound, so that nothing can be
        /// stored in it.</summary>
        static bool HasDamagedExtra(Item item)
        {
            NbtTag extra;
            return item.tag.TryGet("tag", out extra) && extra.Type != NbtTagType.Compound;
        }

        /// <summary>A value in the book's "tag" compound, or null.</summary>
        static NbtTag Child(Item item, string key)
        {
            NbtTag extra, value;
            return item.tag.TryGet("tag", out extra) && extra.Type == NbtTagType.Compound
                && extra.TryGet(key, out value) ? value : null;
        }

        /// <summary>The book's "tag" compound, added when missing.</summary>
        static NbtTag EnsureExtra(Item item)
        {
            if (!item.tag.Contains("tag")) item.tag["tag"] = NbtTag.CreateCompound();
            return item.tag["tag"];
        }

        /// <summary>
        /// Signs or unsigns a book. The id keeps its stored type, and the pages are re-encoded
        /// when the era stores the two kinds of book differently. Signing writes the given
        /// title and author; unsigning removes them (the caller keeps the text).
        /// </summary>
        /// <returns>False, with nothing changed, when unsigning would lose page formatting or
        /// the book's data has a shape that cannot take the change.</returns>
        public static bool SetSigned(Item item, bool signed, string title, string author)
        {
            ItemKind from = item.Kind;
            ItemKind to = signed ? ItemKind.WrittenBook : ItemKind.WritableBook;
            // Every shape is checked before the id changes: never leave a book half signed.
            if (HasDamagedExtra(item)) return false;
            NbtTag pages = Child(item, "pages");
            if (signed && pages != null && pages.Type != NbtTagType.List) return false;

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
            NbtTag tag = EnsureExtra(item);
            if (signed)
            {
                // The game treats a signed book without pages as broken.
                if (!tag.Contains("pages"))
                    tag.Add("pages", NbtTag.CreateList(NbtTagType.String));
                if (tag["pages"].Count == 0)
                {
                    tag["pages"].ListType = NbtTagType.String;
                    tag["pages"].Add((object)item.Adapter.EncodePage(to, ""));
                }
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
