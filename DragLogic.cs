using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>
    /// An entry of the item list while it is listed or dragged. It names a catalog item only;
    /// the adapter of the tab it is dropped on builds the stack.
    /// </summary>
    internal sealed class CatalogDrag
    {
        /// <summary>Count of an item that items.txt does not list.</summary>
        const byte DefaultCount = 64;

        /// <summary>The catalog id (or a name).</summary>
        public string CatalogId { get; }

        /// <summary>Damage or variant value.</summary>
        public short Damage { get; }

        /// <summary>Count of a newly placed stack.</summary>
        public byte Preferred { get; }

        /// <summary>An item that items.txt does not list. A named one starts as a single
        /// item, since its stack size is not known.</summary>
        /// <param name="catalogId">The id the user typed.</param>
        public CatalogDrag(string catalogId)
            : this(catalogId, 0, catalogId.IndexOf(':') < 0 ? DefaultCount : (byte)1) { }

        /// <summary>An items.txt entry.</summary>
        /// <param name="entry">The entry.</param>
        public CatalogDrag(Data.Item entry) : this(entry.id, entry.damage, entry.preferred) { }

        /// <summary>Sets all values.</summary>
        CatalogDrag(string catalogId, short damage, byte preferred)
        {
            CatalogId = catalogId;
            Damage = damage;
            Preferred = preferred;
        }
    }

    /// <summary>What a slot can make of dragged data, and the texts a slot shows. No window is
    /// needed.</summary>
    internal static class DragLogic
    {
        /// <summary>Longest label drawn on the icon of an unknown item.</summary>
        const int LabelLength = 7;

        /// <summary>The dragged <see cref="Item"/> or <see cref="CatalogDrag"/>, or null.
        /// </summary>
        public static object Payload(IDataObject data)
        {
            if (data.GetDataPresent(typeof(Item))) return data.GetData(typeof(Item));
            return data.GetDataPresent(typeof(CatalogDrag))
                ? data.GetData(typeof(CatalogDrag)) : null;
        }

        /// <summary>Whether two adapters store items the same way.</summary>
        public static bool SameVersion(IEraAdapter a, IEraAdapter b)
        {
            return a.Era == b.Era && a.DataVersion == b.DataVersion
                && a.IsVersionKnown == b.IsVersionKnown;
        }

        /// <summary>Whether two stacks are the same item (id, damage and all other data), so
        /// that they may be merged.</summary>
        public static bool SameItem(Item a, Item b)
        {
            return a.ID == b.ID && a.Damage == b.Damage
                && NbtCompare.AreEqual(ExtraData(a), ExtraData(b));
        }

        /// <summary>Whether an Alt drag may add a part of the dragged stack to a slot's stack:
        /// only onto the same item (see <see cref="SameItem"/>) that has room.
        /// </summary>
        public static bool CanSplitOnto(Item target, Item dragged)
        {
            return target.Count < target.Stack && SameItem(target, dragged);
        }

        /// <summary>The stack without the values that may differ between parts of one stack
        /// (Damage is compared apart, as a missing tag reads as 0).</summary>
        static NbtTag ExtraData(Item item)
        {
            NbtTag copy = item.tag.Clone(), value;
            foreach (string key in new[] { "id", "Count", "Slot", "Damage" })
                if (copy.TryGet(key, out value)) value.Remove();
            return copy;
        }

        /// <summary>
        /// The stack that dragged data becomes in a slot: a list entry is built by the slot's
        /// adapter, an item of another version is converted. An item of the slot's own version
        /// is returned as it is.
        /// </summary>
        /// <param name="payload">An <see cref="Item"/> or a <see cref="CatalogDrag"/>.</param>
        /// <param name="target">The adapter of the tab that receives it.</param>
        /// <param name="slot">The receiving slot.</param>
        /// <param name="item">The stack, or null.</param>
        /// <param name="problem">Why it was refused, or null.</param>
        /// <returns>False when the version cannot have the item.</returns>
        public static bool TryPrepare(object payload, IEraAdapter target, byte slot,
            out Item item, out string problem)
        {
            // A slot of an older version can show an offhand item its file holds; nothing
            // may be added to it.
            if (slot == EraAdapterBase.OffhandSlot && !target.HasOffhand)
            {
                item = null;
                problem = target.VersionName + " has no offhand slot.";
                return false;
            }
            var listed = payload as CatalogDrag;
            if (listed != null)
                return Item.TryCreate(target, listed.CatalogId, listed.Preferred, slot,
                    listed.Damage, out item, out problem);
            var dragged = (Item)payload;
            if (!SameVersion(dragged.Adapter, target))
                return dragged.TryConvert(target, slot, out item, out problem);
            item = dragged;
            problem = null;
            return true;
        }

        /// <summary>The items.txt entries of a registry name, with or without its namespace;
        /// empty when the text is no name of a listed item.</summary>
        public static List<Data.Item> EntriesByName(string text)
        {
            string id;
            Dictionary<string, Data.Item> variants;
            string name = text.IndexOf(':') < 0 ? "minecraft:" + text : text;
            return Data.legacyIds.TryGetId(name, out id)
                && Data.items.TryGetValue(id, out variants)
                ? variants.Values.ToList() : new List<Data.Item>();
        }

        /// <summary>The short label of an item without an icon: its id without the namespace,
        /// cut to fit the slot.</summary>
        public static string ShortLabel(string id)
        {
            string name = id.Substring(id.IndexOf(':') + 1);
            return name.Length <= LabelLength ? name : name.Substring(0, LabelLength);
        }

        /// <summary>A slot's tooltip: the item's name and full id; "" for an empty slot.
        /// </summary>
        public static string ToolTipText(Item item)
        {
            if (item == null) return "";
            return item.Known ? item.Name + "\n" + item.ID : item.Name;
        }
    }
}
