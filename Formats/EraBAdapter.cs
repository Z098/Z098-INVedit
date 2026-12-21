using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Minecraft.NBT;

namespace INVedit.Formats
{
    /// <summary>
    /// Minecraft 1.8 to 1.12: namespaced String ids, a top-level Damage and JSON written-book
    /// pages. 1.8 files have no DataVersion; 1.9 and later do, and have the offhand slot.
    /// </summary>
    internal sealed class EraBAdapter : EraAdapterBase
    {
        /// <summary>DataVersion of 1.11, which added the two curses.</summary>
        const long Version111 = 819;
        /// <summary>DataVersion of 1.11.1, which added Sweeping Edge.</summary>
        const long Version1111 = 921;

        /// <summary>A registry name with its namespace.</summary>
        static readonly Regex NamePattern = new Regex("^[a-z0-9_.-]+:[a-z0-9_./-]+$");

        /// <summary>The DataVersion, or null for 1.8.</summary>
        readonly long? dataVersion;

        /// <summary>False for <see cref="UnknownVersion"/>.</summary>
        readonly bool known;

        /// <summary>For items that only show that they are of this era. As a target it
        /// allows no more than 1.8 does.</summary>
        public static readonly EraBAdapter UnknownVersion = new EraBAdapter(null, false);

        /// <summary>Use <see cref="For"/>.</summary>
        EraBAdapter(long? dataVersion, bool known)
        {
            this.dataVersion = dataVersion;
            this.known = known;
        }

        /// <summary>The adapter for a file of this era.</summary>
        /// <param name="dataVersion">The file's DataVersion, or null for 1.8.</param>
        public static EraBAdapter For(long? dataVersion)
        {
            return new EraBAdapter(dataVersion, true);
        }

        /// <inheritdoc/>
        public override FormatEra Era { get { return FormatEra.B; } }

        /// <inheritdoc/>
        public override long? DataVersion { get { return dataVersion; } }

        /// <inheritdoc/>
        public override bool IsVersionKnown { get { return known; } }

        /// <inheritdoc/>
        public override string VersionName
        {
            get
            {
                if (!known) return "Minecraft 1.8 to 1.12";
                return dataVersion == null ? "Minecraft 1.8"
                    : "Minecraft 1.9 to 1.12 (DataVersion " + dataVersion + ")";
            }
        }

        /// <inheritdoc/>
        public override bool HasOffhand { get { return dataVersion != null; } }

        /// <inheritdoc/>
        public override IDictionary<string, Data.Enchantment> Enchantments
        {
            get
            {
                IDictionary<string, Data.Enchantment> result = base.Enchantments;
                foreach (var pair in Data.legacyIds.eraBEnchantments)
                    if (Has(pair.Key)) result[pair.Key] = pair.Value;
                return result;
            }
        }

        /// <summary>Whether this version has one of the enchantments added after 1.7.
        /// </summary>
        bool Has(string enchantment)
        {
            switch (enchantment)
            {
                case "8": return true;                                 // Depth Strider, 1.8
                case "10":
                case "71": return dataVersion >= Version111;           // the two curses
                case "22": return dataVersion >= Version1111;          // Sweeping Edge
                default: return dataVersion != null;                   // added in 1.9
            }
        }

        /// <inheritdoc/>
        public override string CatalogId(NbtTag stack)
        {
            string number = NumericId(stack);
            if (number != null) return number;
            NbtTag id;
            string mapped;
            return stack.TryGet("id", out id) && id.Type == NbtTagType.String
                && Data.legacyIds.TryGetId(Namespaced((string)id), out mapped)
                ? mapped : null;
        }

        /// <summary>A number given for a text id becomes the item's name; this era never
        /// turns a text id into a number.</summary>
        public override void SetId(NbtTag stack, string value)
        {
            string name;
            if (stack["id"].Type == NbtTagType.String && IsDigits(value)
                && Data.legacyIds.TryGetName(value, out name))
                stack["id"].Value = name;
            else base.SetId(stack, value);
        }

        /// <summary>Turns a digit-only text id into the item's namespaced name.</summary>
        public override bool FixId(NbtTag stack)
        {
            NbtTag id;
            string name;
            if (!stack.TryGet("id", out id) || id.Type != NbtTagType.String
                || !IsDigits((string)id)
                || !Data.legacyIds.TryGetName(NumericId(stack) ?? "", out name))
                return false;
            id.Value = name;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryCreate(string id, byte count, byte slot, short damage,
            out NbtTag stack, out string problem)
        {
            stack = null;
            string name, catalogId;
            if (IsDigits(id))
            {
                catalogId = id;
                if (!Data.legacyIds.TryGetName(id, out name))
                {
                    problem = "Item " + id + " does not exist in " + VersionName + ".";
                    return false;
                }
            }
            else
            {
                name = Namespaced(id);
                // A name that only belongs to a block without an item is no item either. A
                // name the map does not know is allowed: 1.8 to 1.12 added items.
                if (!NamePattern.IsMatch(name)
                    || (!Data.legacyIds.TryGetId(name, out catalogId)
                        && Data.legacyIds.Entries.Any(e => e.name == name)))
                {
                    problem = "'" + id + "' is not an item of " + VersionName + ".";
                    return false;
                }
            }
            if (dataVersion != null && NeedsTagsFrom19(catalogId))
            {
                problem = name + " cannot be created for " + VersionName
                    + ": it needs extra data there.";
                return false;
            }
            problem = null;
            // Damage 0 would be a white bed from 1.12 on; the listed bed is the red one.
            if (catalogId == BedId && damage == 0 && dataVersion >= ColoredBeds)
                damage = RedBed;
            stack = NewStack(name, count, slot, damage);
            return true;
        }

        /// <inheritdoc/>
        protected override bool TryWriteCatalogId(NbtTag stack, string catalogId)
        {
            string name;
            if (!Data.legacyIds.TryGetName(catalogId, out name)) return false;
            stack["id"] = NbtTag.Create(name);
            return true;
        }

        /// <summary>Written-book pages are JSON text; writable books are plain.</summary>
        public override bool TryDecodePage(ItemKind kind, string stored, out string text)
        {
            if (kind == ItemKind.WrittenBook) return BookText.TryDecode(stored, out text);
            text = stored;
            return true;
        }

        /// <inheritdoc/>
        public override string EncodePage(ItemKind kind, string text)
        {
            return kind == ItemKind.WrittenBook ? BookText.Encode(text) : text;
        }
    }
}
