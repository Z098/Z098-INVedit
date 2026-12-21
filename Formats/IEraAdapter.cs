using System.Collections.Generic;
using Minecraft.NBT;

namespace INVedit.Formats
{
    /// <summary>
    /// Every place where the editable eras store an item differently, or where the code would
    /// otherwise need to know a tag name or an item id. A "stack" is one item compound. Reading
    /// never changes a stack; writing keeps the stored tag types, the key order and all keys
    /// that the write is not about.
    /// </summary>
    /// <remarks>A "catalog id" is the numeric id, as text, under which items.txt lists an
    /// item. It is the same in every era.</remarks>
    internal interface IEraAdapter
    {
        /// <summary>The format era.</summary>
        FormatEra Era { get; }

        /// <summary>The DataVersion of the file, or null for era A and for 1.8.</summary>
        long? DataVersion { get; }

        /// <summary>False when only the era is known, not which of its versions: items of a
        /// .inv file without a marker, for example.</summary>
        bool IsVersionKnown { get; }

        /// <summary>The Minecraft version, as used in messages.</summary>
        string VersionName { get; }

        /// <summary>True when the version has the offhand slot.</summary>
        bool HasOffhand { get; }

        /// <summary>The enchantments of this version, by numeric id.</summary>
        IDictionary<string, Data.Enchantment> Enchantments { get; }

        /// <summary>The catalog id of a stack, or null when its id names no catalog item.
        /// </summary>
        string CatalogId(NbtTag stack);

        /// <summary>What special item the stack is.</summary>
        ItemKind KindOf(NbtTag stack);

        /// <summary>Turns a book into a writable or written book.</summary>
        void SetKind(NbtTag stack, ItemKind kind);

        /// <summary>Changes the id, given as a catalog id or a name.</summary>
        void SetId(NbtTag stack, string id);

        /// <summary>Repairs an id that is a number stored as text (written by INVedit 1.1.0),
        /// in the way this era stores ids.</summary>
        /// <returns>True when the stack was changed.</returns>
        bool FixId(NbtTag stack);

        /// <summary>Builds a new stack.</summary>
        /// <param name="id">A catalog id, or a namespaced name.</param>
        /// <param name="count">Stack size.</param>
        /// <param name="slot">Slot byte.</param>
        /// <param name="damage">Damage or variant value.</param>
        /// <param name="stack">The new compound, or null when refused.</param>
        /// <param name="problem">Why it was refused, or null.</param>
        /// <returns>False when this version cannot have the item.</returns>
        bool TryCreate(string id, byte count, byte slot, short damage,
            out NbtTag stack, out string problem);

        /// <summary>Converts a copy of a stack from another adapter's format to this one.
        /// </summary>
        /// <param name="source">The adapter of the stack.</param>
        /// <param name="stack">The stack; it is not changed.</param>
        /// <param name="slot">The slot the copy is meant for.</param>
        /// <param name="converted">The converted copy, or null when refused.</param>
        /// <param name="problem">What is missing in this version, or null.</param>
        /// <returns>False when anything on the stack would be lost.</returns>
        bool TryImport(IEraAdapter source, NbtTag stack, byte slot,
            out NbtTag converted, out string problem);

        /// <summary>The stack size; 0 when the tag is missing.</summary>
        byte ReadCount(NbtTag stack);

        /// <summary>Sets the stack size.</summary>
        void WriteCount(NbtTag stack, byte count);

        /// <summary>The slot byte; 0 when the tag is missing.</summary>
        byte ReadSlot(NbtTag stack);

        /// <summary>Sets the slot byte.</summary>
        void WriteSlot(NbtTag stack, byte slot);

        /// <summary>The damage value; 0 when the tag is missing.</summary>
        short ReadDamage(NbtTag stack);

        /// <summary>Sets the damage value. A missing tag is only added for a value other
        /// than 0.</summary>
        void WriteDamage(NbtTag stack, short damage);

        /// <summary>The enchantments on the stack as (id, level), in file order.</summary>
        IList<KeyValuePair<string, int>> ReadEnchantments(NbtTag stack);

        /// <summary>Adds, changes or (level 0) removes an enchantment.</summary>
        /// <returns>The stored enchantment compound, or null when there is none.</returns>
        NbtTag WriteEnchantment(NbtTag stack, string id, short level);

        /// <summary>The custom name, or null.</summary>
        string ReadName(NbtTag stack);

        /// <summary>Sets the custom name; null or "" removes it.</summary>
        void WriteName(NbtTag stack, string name);

        /// <summary>The lore lines; empty when there are none.</summary>
        string[] ReadLore(NbtTag stack);

        /// <summary>Sets the lore; null or no lines removes it.</summary>
        void WriteLore(NbtTag stack, string[] lines);

        /// <summary>The leather color as 0xRRGGBB, or null.</summary>
        int? ReadColor(NbtTag stack);

        /// <summary>Sets the leather color; null removes it.</summary>
        void WriteColor(NbtTag stack, int? color);

        /// <summary>The head owner's name, from either stored form, or null.</summary>
        string ReadSkullOwner(NbtTag stack);

        /// <summary>Whether the head owner is stored as a profile compound.</summary>
        bool HasSkullProfile(NbtTag stack);

        /// <summary>Sets the head owner as a name; null or "" removes it.</summary>
        void WriteSkullOwner(NbtTag stack, string owner);

        /// <summary>Turns a stored book page into the text to show.</summary>
        /// <returns>False when the page has formatting that plain text cannot hold.</returns>
        bool TryDecodePage(ItemKind kind, string stored, out string text);

        /// <summary>Turns typed text into the form in which a page is stored.</summary>
        string EncodePage(ItemKind kind, string text);
    }
}
