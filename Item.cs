using System;
using System.Drawing;
using System.Globalization;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>One inventory item: a wrapper around its NBT compound.</summary>
    public class Item
    {
        Data.Item item
        {
            get
            {
                if (Data.items.ContainsKey(ID))
                {
                    if (Data.items[ID].ContainsKey(Damage + ""))
                        return Data.items[ID][Damage + ""];
                    else return Data.items[ID][0 + ""];
                }
                else return null;
            }
        }

        /// <summary>The item's NBT compound.</summary>
        public NbtTag tag;
        /// <summary>The item id as text, whatever NBT type the file stores it in.</summary>
        public String ID
        {
            get { return (String)tag["id"]; }
            set
            {
                // Keep the type the file used (a numeric 1.7 id must stay a TAG_Short, not become a string).
                NbtTag id = tag["id"];
                short s; int i; byte b;
                if (id.Type == NbtTagType.Short && short.TryParse(value, out s)) id.Value = s;
                else if (id.Type == NbtTagType.Int && int.TryParse(value, out i)) id.Value = i;
                else if (id.Type == NbtTagType.Byte && byte.TryParse(value, out b)) id.Value = b;
                else id.Value = value;
            }
        }
        public byte Count
        {
            get { return (byte)tag["Count"]; }
            set { tag["Count"].Value = value; }
        }
        public byte Slot
        {
            get { return (byte)tag["Slot"]; }
            set { tag["Slot"].Value = value; }
        }
        public short Damage
        {
            get { return (short)tag["Damage"]; }
            set { tag["Damage"].Value = value; }
        }

        public bool Known { get { return (item != null); } }
        public bool Alternative
        {
            get
            {
                if (!Known) return false;
                return (Data.items[ID].Count > 1);
            }
        }
        public string Name
        {
            get
            {
                if (!Known) return "Unknown item " + ID;
                return item.name;
            }
        }
        public byte Stack
        {
            get
            {
                if (!Known) return 64;
                return item.stack;
            }
        }
        public byte Preferred
        {
            get
            {
                if (!Known) return 64;
                return item.preferred;
            }
        }
        public short MaxDamage
        {
            get
            {
                if (!Known) return 0;
                return item.maxDamage;
            }
        }
        public Image Image
        {
            get
            {
                if (!Known) return Data.unknown;
                return Data.list.Images[item.imageIndex];
            }
        }
        public bool Enchantable
        {
            get
            {
                return Data.enchantable.Contains(ID);
            }
        }
        public bool Enchanted
        {
            get
            {
                return tag.Contains("tag") && tag["tag"].Contains("ench");
            }
        }

        /// <summary>Wraps a copy of an existing item compound, keeping its tag types.</summary>
        public Item(NbtTag tag) { this.tag = tag.Clone(); }

        /// <summary>
        /// Creates a new item. A numeric id is stored as TAG_Short, any other as TAG_String.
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
                "id", stored,
                "Count", count,
                "Slot", slot,
                "Damage", damage);
        }

        /// <summary>
        /// Turns a digit-only TAG_String id (written by INVedit 1.1.0) into a TAG_Short.
        /// Other ids, such as "minecraft:stone", are left alone.
        /// </summary>
        /// <returns>True when the id was converted.</returns>
        internal static bool FixStringId(NbtTag item)
        {
            NbtTag id;
            if (!item.TryGet("id", out id) || id.Type != NbtTagType.String) return false;
            short numeric;
            // NumberStyles.None accepts digits only: no sign, spaces or separators.
            if (!short.TryParse((string)id, NumberStyles.None, CultureInfo.InvariantCulture,
                    out numeric))
                return false;
            id.Value = numeric;
            return true;
        }
    }
}
