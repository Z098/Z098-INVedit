using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>
    /// One item stack of any editable era: a private copy of its NBT compound plus the adapter
    /// that knows how the era stores it. Reading changes nothing, and writing keeps unknown
    /// keys, the key order and the stored tag types.
    /// </summary>
    public class Item
    {
        /// <summary>The item's NBT compound.</summary>
        public NbtTag tag;

        /// <summary>How this item's era stores things.</summary>
        internal IEraAdapter Adapter { get; }

        /// <summary>The format era of the compound.</summary>
        public FormatEra Era { get { return Adapter.Era; } }

        /// <summary>The number under which items.txt lists the item, or null when the id names
        /// no listed item (a 1.8 to 1.12 addition, for example).</summary>
        public string CatalogId { get { return Adapter.CatalogId(tag); } }

        /// <summary>What special item this is.</summary>
        public ItemKind Kind { get { return Adapter.KindOf(tag); } }

        /// <summary>The item id as text, whatever NBT type the file stores it in.</summary>
        public String ID
        {
            get { return (String)tag["id"]; }
            set { Adapter.SetId(tag, value); }
        }

        /// <summary>Stack size.</summary>
        public byte Count
        {
            get { return Adapter.ReadCount(tag); }
            set { Adapter.WriteCount(tag, value); }
        }

        /// <summary>Slot byte.</summary>
        public byte Slot
        {
            get { return Adapter.ReadSlot(tag); }
            set { Adapter.WriteSlot(tag, value); }
        }

        /// <summary>Damage or variant value.</summary>
        public short Damage
        {
            get { return Adapter.ReadDamage(tag); }
            set { Adapter.WriteDamage(tag, value); }
        }

        /// <summary>Custom name, or null. Setting null or "" removes it.</summary>
        public string CustomName
        {
            get { return Adapter.ReadName(tag); }
            set { Adapter.WriteName(tag, value); }
        }

        /// <summary>Lore lines. Setting no lines removes them.</summary>
        public string[] Lore
        {
            get { return Adapter.ReadLore(tag); }
            set { Adapter.WriteLore(tag, value); }
        }

        /// <summary>Leather color as 0xRRGGBB, or null.</summary>
        public int? Color
        {
            get { return Adapter.ReadColor(tag); }
            set { Adapter.WriteColor(tag, value); }
        }

        /// <summary>Head owner's name, or null.</summary>
        public string SkullOwner
        {
            get { return Adapter.ReadSkullOwner(tag); }
            set { Adapter.WriteSkullOwner(tag, value); }
        }

        /// <summary>True when the head holds a resolved player profile (a compound) rather
        /// than a plain name.</summary>
        public bool HasSkullProfile
        {
            get { return Adapter.HasSkullProfile(tag); }
        }

        /// <summary>Enchantments as (id, level).</summary>
        public IList<KeyValuePair<string, int>> Enchantments
        {
            get { return Adapter.ReadEnchantments(tag); }
        }

        /// <summary>The items.txt entry for this id and damage, or null.</summary>
        Data.Item Entry
        {
            get
            {
                string id = CatalogId;
                Dictionary<string, Data.Item> variants;
                if (id == null || !Data.items.TryGetValue(id, out variants)) return null;
                Data.Item entry;
                if (variants.TryGetValue(Damage.ToString(CultureInfo.InvariantCulture),
                        out entry) || variants.TryGetValue("0", out entry))
                    return entry;
                return variants.Values.First();
            }
        }

        /// <summary>True when items.txt lists the item.</summary>
        public bool Known { get { return Entry != null; } }

        /// <summary>True when the item has several variants told apart by damage.</summary>
        public bool Alternative
        {
            get { return Known && Data.items[CatalogId].Count > 1; }
        }

        /// <summary>Catalog name, or "Unknown item" with the id.</summary>
        public string Name
        {
            get { return Entry?.name ?? "Unknown item " + ID; }
        }

        /// <summary>Largest stack size.</summary>
        public byte Stack { get { return Entry?.stack ?? 64; } }

        /// <summary>Count given to a newly placed stack.</summary>
        public byte Preferred { get { return Entry?.preferred ?? 64; } }

        /// <summary>Durability; 0 for items without it.</summary>
        public short MaxDamage { get { return Entry?.maxDamage ?? 0; } }

        /// <summary>Icon.</summary>
        public Image Image
        {
            get
            {
                Data.Item entry = Entry;
                return entry == null ? Data.unknown : Data.list.Images[entry.imageIndex];
            }
        }

        /// <summary>True when some enchantment applies to the item.</summary>
        public bool Enchantable
        {
            get { return EnchantLogic.Applicable(this).Count > 0; }
        }

        /// <summary>True when the stack has an enchantment list.</summary>
        public bool Enchanted
        {
            get { return tag.Contains("tag") && tag["tag"].Contains("ench"); }
        }

        /// <summary>Wraps a copy of an item compound whose file era is not known; the id tells
        /// it (see <see cref="EraAdapterBase.Infer"/>).</summary>
        public Item(NbtTag tag)
        {
            this.tag = tag.Clone();
            Adapter = EraAdapterBase.Infer(this.tag);
        }

        /// <summary>Wraps a copy of an item compound of a known era.</summary>
        internal Item(NbtTag tag, IEraAdapter adapter)
        {
            this.tag = tag.Clone();
            Adapter = adapter;
        }

        /// <summary>
        /// Creates an entry for the item list, in era A form: a numeric id is stored as
        /// TAG_Short, any other as TAG_String. Use <see cref="TryCreate"/> for a given era.
        /// </summary>
        public Item(string id, byte count = 1, byte slot = 0, short damage = 0)
        {
            // Minecraft 1.7 reads the id as a short; a TAG_String "276" is lost in game.
            short numeric;
            object stored = id;
            if (short.TryParse(id, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
                    out numeric))
                stored = numeric;
            tag = NbtTag.CreateCompound(
                "id", stored, "Count", count, "Slot", slot, "Damage", damage);
            Adapter = EraAdapterBase.Infer(tag);
        }

        /// <summary>A copy of the same era.</summary>
        public Item Clone() { return new Item(tag, Adapter); }

        /// <summary>Creates a new item in an era's own form.</summary>
        /// <param name="adapter">The era of the target file.</param>
        /// <param name="id">A catalog id or a namespaced name.</param>
        /// <param name="count">Stack size.</param>
        /// <param name="slot">Slot byte.</param>
        /// <param name="damage">Damage or variant value.</param>
        /// <param name="item">The new item, or null.</param>
        /// <param name="problem">Why it was refused, or null.</param>
        /// <returns>False when the version cannot have the item.</returns>
        internal static bool TryCreate(IEraAdapter adapter, string id, byte count, byte slot,
            short damage, out Item item, out string problem)
        {
            NbtTag stack;
            item = adapter.TryCreate(id, count, slot, damage, out stack, out problem)
                ? new Item(stack, adapter) : null;
            return item != null;
        }

        /// <summary>Converts a copy of this item for another version.</summary>
        /// <param name="target">The era of the target file.</param>
        /// <param name="slot">The target slot.</param>
        /// <param name="item">The converted copy, or null.</param>
        /// <param name="problem">What the target version lacks, or null.</param>
        /// <returns>False when anything would be lost; this item is never changed.</returns>
        internal bool TryConvert(IEraAdapter target, byte slot, out Item item,
            out string problem)
        {
            NbtTag stack;
            item = target.TryImport(Adapter, tag, slot, out stack, out problem)
                ? new Item(stack, target) : null;
            return item != null;
        }

        /// <summary>
        /// The era A repair of a digit-only TAG_String id (written by INVedit 1.1.0): it
        /// becomes a TAG_Short. Never call it for another era.
        /// </summary>
        /// <returns>True when the id was converted.</returns>
        internal static bool FixStringId(NbtTag item)
        {
            return EraAAdapter.Instance.FixId(item);
        }
    }
}
