using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Minecraft.NBT;

namespace INVedit.Formats
{
    /// <summary>
    /// What eras A and B share: the "tag" compound, the numbers, and the conversion rules
    /// between any two adapters.
    /// </summary>
    internal abstract class EraAdapterBase : IEraAdapter
    {
        /// <summary>Catalog id of the book and quill.</summary>
        const string WritableBookId = "386";
        /// <summary>Catalog id of the signed book.</summary>
        const string WrittenBookId = "387";
        /// <summary>Catalog id of the heads.</summary>
        const string HeadId = "397";
        /// <summary>Catalog id of the filled map, whose damage is the map number.</summary>
        const string MapId = "358";
        /// <summary>Catalog id of potions, whose data moved into tags in 1.9.</summary>
        const string PotionId = "373";
        /// <summary>Catalog id of spawn eggs, whose data moved into tags in 1.9.</summary>
        const string SpawnEggId = "383";
        /// <summary>Damage value of the dragon head, new in 1.9.</summary>
        const short DragonHead = 5;
        /// <summary>Catalog id of the bed, whose damage is its color from 1.12 on.</summary>
        protected const string BedId = "355";
        /// <summary>DataVersion of the 1.12 snapshot that gave beds their color.</summary>
        protected const long ColoredBeds = 1125;
        /// <summary>Damage value of a red bed from 1.12 on; before, every bed is red.</summary>
        protected const short RedBed = 14;
        /// <summary>The offhand slot, -106, as a byte.</summary>
        public const byte OffhandSlot = 150;

        /// <summary>Catalog ids of the leather armor.</summary>
        static readonly string[] LeatherIds = { "298", "299", "300", "301" };

        /// <summary>Item tags that older versions do not have. MinRank is the oldest version
        /// (see <see cref="Rank"/>) that has the feature.</summary>
        static readonly (string Key, long MinRank, string Text)[] Features =
        {
            ("HideFlags", 1, "hidden tooltip flags (HideFlags)"),
            ("CanDestroy", 1, "a CanDestroy block list"),
            ("CanPlaceOn", 1, "a CanPlaceOn block list"),
            ("generation", 1, "a book copy generation"),
            ("BlockEntityTag", 1, "stored block data (BlockEntityTag)"),
            ("EntityTag", DataVersionPolicy.FirstB, "stored entity data (EntityTag)"),
            ("Potion", DataVersionPolicy.FirstB, "a potion type (Potion)"),
            ("CustomPotionColor", 819, "a custom potion color")
        };

        /// <inheritdoc/>
        public abstract FormatEra Era { get; }

        /// <inheritdoc/>
        public virtual long? DataVersion { get { return null; } }

        /// <inheritdoc/>
        public virtual bool IsVersionKnown { get { return true; } }

        /// <inheritdoc/>
        public abstract string VersionName { get; }

        /// <inheritdoc/>
        public virtual bool HasOffhand { get { return false; } }

        /// <inheritdoc/>
        public virtual IDictionary<string, Data.Enchantment> Enchantments
        {
            get { return new Dictionary<string, Data.Enchantment>(Data.enchantments); }
        }

        /// <summary>The adapter suggested by one stack alone: a text id that is not a number
        /// means era B, of an unknown version; anything else era A.</summary>
        public static IEraAdapter Infer(NbtTag stack)
        {
            NbtTag id;
            if (stack.TryGet("id", out id) && id.Type == NbtTagType.String
                && !IsDigits((string)id))
                return EraBAdapter.UnknownVersion;
            return EraAAdapter.Instance;
        }

        /// <summary>The adapter a player compound points to: its DataVersion, else the keys
        /// that only 1.7 (AttackTime) or 1.8 and later (XpSeed, HurtByTimestamp) write.
        /// </summary>
        /// <returns>Null when there is no such sign (a .inv file), so the items must decide.
        /// </returns>
        public static IEraAdapter ForPlayer(NbtTag player)
        {
            NbtTag tag;
            long version;
            if (player == null || player.Type != NbtTagType.Compound) return null;
            if (player.TryGet("DataVersion", out tag)
                && NbtNumbers.TryReadLong(tag, out version)
                && version >= DataVersionPolicy.FirstB)
                return EraBAdapter.For(version);
            if (player.Contains("AttackTime")) return EraAAdapter.Instance;
            if (player.Contains("XpSeed") || player.Contains("HurtByTimestamp"))
                return EraBAdapter.For(null);
            return null;
        }

        /// <inheritdoc/>
        public abstract string CatalogId(NbtTag stack);

        /// <inheritdoc/>
        public ItemKind KindOf(NbtTag stack)
        {
            string id = CatalogId(stack);
            if (id == WritableBookId) return ItemKind.WritableBook;
            if (id == WrittenBookId) return ItemKind.WrittenBook;
            if (id == HeadId) return ItemKind.PlayerHead;
            return LeatherIds.Contains(id) ? ItemKind.LeatherArmor : ItemKind.Other;
        }

        /// <inheritdoc/>
        public void SetKind(NbtTag stack, ItemKind kind)
        {
            if (kind != ItemKind.WritableBook && kind != ItemKind.WrittenBook)
                throw new ArgumentException("Only the two book kinds can be set.",
                    nameof(kind));
            SetId(stack, kind == ItemKind.WrittenBook ? WrittenBookId : WritableBookId);
        }

        /// <inheritdoc/>
        public virtual void SetId(NbtTag stack, string value)
        {
            // Keep the type the file used: a numeric 1.7 id must stay a TAG_Short.
            NbtTag id = stack["id"];
            short s; int i; byte b;
            if (id.Type == NbtTagType.Short && short.TryParse(value, out s)) id.Value = s;
            else if (id.Type == NbtTagType.Int && int.TryParse(value, out i)) id.Value = i;
            else if (id.Type == NbtTagType.Byte && byte.TryParse(value, out b)) id.Value = b;
            else id.Value = value;
        }

        /// <inheritdoc/>
        public abstract bool FixId(NbtTag stack);

        /// <inheritdoc/>
        public abstract bool TryCreate(string id, byte count, byte slot, short damage,
            out NbtTag stack, out string problem);

        /// <summary>A new compound with the canonical types of eras A and B.</summary>
        protected static NbtTag NewStack(object id, byte count, byte slot, short damage)
        {
            return NbtTag.CreateCompound(
                "id", id, "Count", count, "Slot", slot, "Damage", damage);
        }

        /// <summary>Whether the item keeps its type in the damage value only before 1.9.
        /// </summary>
        protected static bool NeedsTagsFrom19(string catalogId)
        {
            return catalogId == PotionId || catalogId == SpawnEggId;
        }

        /// <summary>True for a non-empty text of ASCII digits only.</summary>
        protected static bool IsDigits(string text)
        {
            return text.Length > 0 && text.All(c => c >= '0' && c <= '9');
        }

        /// <summary>The number of a numeric id tag or digit text, or null.</summary>
        protected static string NumericId(NbtTag stack)
        {
            NbtTag id;
            if (!stack.TryGet("id", out id)) return null;
            long number;
            if (NbtNumbers.TryReadLong(id, out number))
                return number.ToString(CultureInfo.InvariantCulture);
            short parsed;
            if (id.Type == NbtTagType.String && short.TryParse((string)id, NumberStyles.None,
                    CultureInfo.InvariantCulture, out parsed))
                return parsed.ToString(CultureInfo.InvariantCulture);
            return null;
        }

        /// <summary>Adds the "minecraft:" namespace to a bare name.</summary>
        protected static string Namespaced(string name)
        {
            return name.IndexOf(':') < 0 ? "minecraft:" + name : name;
        }

        // ---- numbers ------------------------------------------------------------------

        /// <inheritdoc/>
        public byte ReadCount(NbtTag stack)
        {
            return (byte)Math.Max(0, Math.Min(255, Number(stack, "Count")));
        }

        /// <inheritdoc/>
        public void WriteCount(NbtTag stack, byte count)
        {
            if (stack.Contains("Count")) Store(stack, "Count", count);
            else stack.Add("Count", count);
        }

        /// <inheritdoc/>
        public byte ReadSlot(NbtTag stack)
        {
            return (byte)Math.Max(0, Math.Min(255, Number(stack, "Slot")));
        }

        /// <inheritdoc/>
        public void WriteSlot(NbtTag stack, byte slot)
        {
            if (stack.Contains("Slot")) Store(stack, "Slot", slot);
            else stack.Add("Slot", slot);
        }

        /// <inheritdoc/>
        public short ReadDamage(NbtTag stack)
        {
            return (short)Math.Max(short.MinValue,
                Math.Min(short.MaxValue, Number(stack, "Damage")));
        }

        /// <inheritdoc/>
        public void WriteDamage(NbtTag stack, short damage)
        {
            if (stack.Contains("Damage")) Store(stack, "Damage", damage);
            else if (damage != 0) stack.Add("Damage", damage);
        }

        /// <summary>An integer tag of a compound, or 0.</summary>
        static long Number(NbtTag compound, string key)
        {
            NbtTag tag;
            long value;
            return compound.TryGet(key, out tag) && NbtNumbers.TryReadLong(tag, out value)
                ? value : 0;
        }

        /// <summary>Stores a number in an existing tag, keeping its type.</summary>
        static void Store(NbtTag compound, string key, long value)
        {
            NbtNumbers.SetNumberKeepType(compound[key], value);
        }

        // ---- the "tag" compound -------------------------------------------------------

        /// <summary>A child of a compound if it exists with the wanted type, else null.
        /// </summary>
        static NbtTag Child(NbtTag compound, string key, NbtTagType type)
        {
            NbtTag child;
            return compound != null && compound.TryGet(key, out child) && child.Type == type
                ? child : null;
        }

        /// <summary>The stack's "tag" compound, or null.</summary>
        static NbtTag Extra(NbtTag stack)
        {
            return Child(stack, "tag", NbtTagType.Compound);
        }

        /// <summary>The "tag.display" compound, or null.</summary>
        static NbtTag Display(NbtTag stack)
        {
            return Child(Extra(stack), "display", NbtTagType.Compound);
        }

        /// <summary>Gets a child compound, adding it when missing.</summary>
        static NbtTag Ensure(NbtTag compound, string key)
        {
            if (!compound.Contains(key)) compound.Add(key, NbtTag.CreateCompound());
            return compound[key];
        }

        /// <summary>Removes "tag.display.key" or "tag.key", then whichever of "display" and
        /// "tag" the removal left empty.</summary>
        static void RemoveAndTidy(NbtTag stack, string key, bool inDisplay)
        {
            NbtTag extra = Extra(stack);
            NbtTag parent = inDisplay ? Display(stack) : extra;
            if (parent == null || !parent.Contains(key)) return;
            parent[key].Remove();
            if (inDisplay && parent.Count == 0) parent.Remove();
            if (extra.Count == 0) extra.Remove();
        }

        /// <summary>Sets or adds a value in tag.display.</summary>
        static void SetDisplay(NbtTag stack, string key, object value)
        {
            NbtTag display = Ensure(Ensure(stack, "tag"), "display");
            if (display.Contains(key)) display[key].Value = value;
            else display.Add(key, value);
        }

        /// <inheritdoc/>
        public IList<KeyValuePair<string, int>> ReadEnchantments(NbtTag stack)
        {
            return ReadList(Extra(stack), "ench");
        }

        /// <summary>The (id, level) entries of an enchantment list.</summary>
        static IList<KeyValuePair<string, int>> ReadList(NbtTag extra, string key)
        {
            var result = new List<KeyValuePair<string, int>>();
            NbtTag list = Child(extra, key, NbtTagType.List);
            if (list == null) return result;
            foreach (NbtTag entry in list)
            {
                NbtTag id;
                if (entry.Type != NbtTagType.Compound || !entry.TryGet("id", out id)) continue;
                result.Add(new KeyValuePair<string, int>(
                    EnchantLogic.IdText(id), (int)Number(entry, "lvl")));
            }
            return result;
        }

        /// <inheritdoc/>
        public NbtTag WriteEnchantment(NbtTag stack, string id, short level)
        {
            // Data of another shape than expected is left as it is.
            NbtTag current;
            if (stack.TryGet("tag", out current))
            {
                if (current.Type != NbtTagType.Compound) return null;
                if (current.TryGet("ench", out current)
                    && (current.Type != NbtTagType.List
                        || (current.Count > 0 && current.ListType != NbtTagType.Compound)))
                    return null;
            }
            NbtTag list = Child(Extra(stack), "ench", NbtTagType.List);
            NbtTag found = null;
            if (list != null)
                foreach (NbtTag entry in list)
                {
                    NbtTag entryId;
                    if (entry.Type == NbtTagType.Compound && entry.TryGet("id", out entryId)
                        && EnchantLogic.IdText(entryId) == id) { found = entry; break; }
                }

            if (level == 0)
            {
                if (found == null) return null;
                found.Remove();
                if (list.Count == 0) RemoveAndTidy(stack, "ench", false);
                return null;
            }
            if (found != null)
            {
                if (!found.Contains("lvl")) found.Add("lvl", level);
                // A Byte level cannot hold every value; only then does the type change.
                else if (found["lvl"].Type == NbtTagType.Byte && (level < 0 || level > 255))
                    found["lvl"] = NbtTag.Create(level);
                else Store(found, "lvl", level);
                return found;
            }
            NbtTag extra = Ensure(stack, "tag");
            if (!extra.Contains("ench"))
                extra.Add("ench", NbtTag.CreateList(NbtTagType.Compound));
            // 1.7 writes an empty "ench" as a list of Byte, which takes no compound.
            else if (extra["ench"].Count == 0)
                extra["ench"].ListType = NbtTagType.Compound;
            short numeric;
            object stored = short.TryParse(id, out numeric) ? (object)numeric : id;
            return extra["ench"].Add((object)NbtTag.CreateCompound("id", stored, "lvl", level));
        }

        /// <inheritdoc/>
        public string ReadName(NbtTag stack)
        {
            NbtTag name = Child(Display(stack), "Name", NbtTagType.String);
            return name == null ? null : (string)name;
        }

        /// <inheritdoc/>
        public void WriteName(NbtTag stack, string name)
        {
            if (string.IsNullOrEmpty(name)) RemoveAndTidy(stack, "Name", true);
            else SetDisplay(stack, "Name", name);
        }

        /// <inheritdoc/>
        public string[] ReadLore(NbtTag stack)
        {
            NbtTag lore = Child(Display(stack), "Lore", NbtTagType.List);
            return lore == null ? new string[0] : lore.Select(t => (string)t).ToArray();
        }

        /// <inheritdoc/>
        public void WriteLore(NbtTag stack, string[] lines)
        {
            if (lines == null || lines.Length == 0)
            {
                RemoveAndTidy(stack, "Lore", true);
                return;
            }
            NbtTag display = Ensure(Ensure(stack, "tag"), "display");
            NbtTag lore = NbtTag.CreateList(NbtTagType.String);
            foreach (string line in lines) lore.Add((object)line);
            // The indexer replaces an existing list in place, keeping the key order.
            display["Lore"] = lore;
        }

        /// <inheritdoc/>
        public int? ReadColor(NbtTag stack)
        {
            NbtTag display = Display(stack);
            return display != null && display.Contains("color")
                ? (int?)Number(display, "color") : null;
        }

        /// <inheritdoc/>
        public void WriteColor(NbtTag stack, int? color)
        {
            NbtTag display = Display(stack);
            if (color == null) RemoveAndTidy(stack, "color", true);
            // A Byte or Short tag cannot hold a color; only then does the type change.
            else if (Child(display, "color", NbtTagType.Int) != null
                || Child(display, "color", NbtTagType.Long) != null)
                Store(display, "color", color.Value);
            else Ensure(Ensure(stack, "tag"), "display")["color"] = NbtTag.Create(color.Value);
        }

        /// <inheritdoc/>
        public string ReadSkullOwner(NbtTag stack)
        {
            NbtTag extra = Extra(stack), owner;
            if (extra == null || !extra.TryGet("SkullOwner", out owner)) return null;
            if (owner.Type == NbtTagType.Compound)
                owner = Child(owner, "Name", NbtTagType.String);
            return owner == null || owner.Type != NbtTagType.String ? null : (string)owner;
        }

        /// <inheritdoc/>
        public bool HasSkullProfile(NbtTag stack)
        {
            return Child(Extra(stack), "SkullOwner", NbtTagType.Compound) != null;
        }

        /// <inheritdoc/>
        public void WriteSkullOwner(NbtTag stack, string owner)
        {
            if (string.IsNullOrEmpty(owner))
            {
                RemoveAndTidy(stack, "SkullOwner", false);
                return;
            }
            // Unchanged text must not replace a resolved profile compound with a bare name.
            if (owner == ReadSkullOwner(stack)) return;
            Ensure(stack, "tag")["SkullOwner"] = NbtTag.Create(owner);
        }

        /// <inheritdoc/>
        public virtual bool TryDecodePage(ItemKind kind, string stored, out string text)
        {
            text = stored;
            return true;
        }

        /// <inheritdoc/>
        public virtual string EncodePage(ItemKind kind, string text)
        {
            return text;
        }

        // ---- conversion ----------------------------------------------------------------

        /// <summary>Orders versions: 0 for 1.7, 1 for 1.8, else the DataVersion.</summary>
        static long Rank(IEraAdapter adapter)
        {
            if (adapter.Era == FormatEra.A) return 0;
            return adapter.DataVersion ?? 1;
        }

        /// <summary>Writes the id of a catalog item in this era's form, replacing the tag in
        /// place.</summary>
        /// <returns>False when this era has no item for the catalog id.</returns>
        protected abstract bool TryWriteCatalogId(NbtTag stack, string catalogId);

        /// <inheritdoc/>
        public bool TryImport(IEraAdapter source, NbtTag stack, byte slot,
            out NbtTag converted, out string problem)
        {
            converted = null;
            NbtTag copy = stack.Clone();
            problem = Convert(source, copy, slot);
            if (problem != null) return false;
            WriteSlot(copy, slot);
            converted = copy;
            return true;
        }

        /// <summary>Changes a private copy into this format.</summary>
        /// <returns>Null, or the message that names what this version lacks.</returns>
        string Convert(IEraAdapter source, NbtTag stack, byte slot)
        {
            if (slot == OffhandSlot && !HasOffhand)
                return VersionName + " has no offhand slot.";
            // Between two places of unknown version there is nothing to compare.
            if (source.Era == Era && !source.IsVersionKnown && !IsVersionKnown) return null;

            string id = source.CatalogId(stack);
            // An unknown source may be the newest of its era, so it is checked as that.
            long sourceRank = source.IsVersionKnown ? Rank(source) : DataVersionPolicy.LastB;
            if (id == BedId)
            {
                string bed = ConvertBed(source, stack, sourceRank);
                if (bed != null) return bed;
            }

            bool newer = source.Era == Era && Rank(this) >= sourceRank;
            // From 1.9 on, a later DataVersion reads an older one's items as they are.
            if (newer && source.DataVersion.HasValue == DataVersion.HasValue) return null;

            bool listed = id != null && Data.items.ContainsKey(id);
            NbtTag stored;
            string name = listed ? Data.items[id].Values.First().name
                : "Item '" + (stack.TryGet("id", out stored) ? (string)stored : "?") + "'";
            string missing = " does not exist in " + VersionName + ".";

            // A newer version of the same era has every item of the older one; otherwise
            // only listed items are known to exist on both sides.
            if (!newer && !listed)
                return name + " cannot be converted: it is not in INVedit's item list, so "
                    + "INVedit cannot tell whether " + VersionName + " has it.";
            if (NeedsTagsFrom19(id))
            {
                // Without a version, the item itself shows which form it has.
                NbtTag data = Extra(stack);
                bool fromTags = source.IsVersionKnown ? source.DataVersion.HasValue
                    : data != null && (data.Contains("Potion") || data.Contains("EntityTag"));
                if (fromTags != DataVersion.HasValue)
                    return name + " cannot be converted: 1.9 and later store its type "
                        + "differently, so it does not carry over to " + VersionName + ".";
            }

            short damage = ReadDamage(stack);
            // items.txt holds the 1.7 variants. 1.8 to 1.12 share theirs, but for the dragon
            // head, which is new in 1.9.
            bool lostVariant = Era == FormatEra.A
                ? source.Era != Era && !HasVariant(id, damage)
                : id == HeadId && damage == DragonHead && !HasOffhand;
            if (lostVariant)
                return "The variant of " + name + " with damage " + damage + missing;

            NbtTag extra = Extra(stack);
            IDictionary<string, Data.Enchantment> available = Enchantments;
            foreach (string list in new[] { "ench", "StoredEnchantments" })
                foreach (KeyValuePair<string, int> entry in ReadList(extra, list))
                    if (!available.ContainsKey(entry.Key))
                        return "The enchantment " + EnchantmentName(entry.Key) + " on "
                            + name + missing;

            string feature = MissingFeature(source, extra, sourceRank);
            if (feature != null)
                return name + " has " + feature + ", which" + missing;

            if (source.Era == Era) return null;
            if (!TryWriteCatalogId(stack, id)) return name + missing;
            return ConvertPages(source, stack, name);
        }

        /// <summary>The name of an enchantment of any era, or its number.</summary>
        static string EnchantmentName(string id)
        {
            Data.Enchantment found;
            if (Data.enchantments.TryGetValue(id, out found)
                || Data.legacyIds.eraBEnchantments.TryGetValue(id, out found))
                return found.name;
            return id;
        }

        /// <summary>Whether an older version has this damage value of a catalog item.
        /// </summary>
        static bool HasVariant(string id, short damage)
        {
            if (damage == 0 || id == MapId || id == PotionId) return true;
            Dictionary<string, Data.Item> variants = Data.items[id];
            return variants.ContainsKey(damage.ToString(CultureInfo.InvariantCulture))
                || variants.Values.Any(v => v.maxDamage > 0);
        }

        /// <summary>Keeps a bed's color across 1.12: before it, every bed is red and has
        /// Damage 0; from it on, Damage is the color and 0 is white.</summary>
        /// <returns>Null, or why the color cannot be kept.</returns>
        string ConvertBed(IEraAdapter source, NbtTag stack, long sourceRank)
        {
            short damage = ReadDamage(stack);
            if (!source.IsVersionKnown && damage == 0)
                return "The bed cannot be converted: its version is unknown, and Damage 0 is "
                    + "a red bed before 1.12 but a white one from 1.12.";
            bool from = sourceRank >= ColoredBeds, to = Rank(this) >= ColoredBeds;
            if (from == to) return null;
            if (damage != (to ? 0 : RedBed))
                return "The bed color (damage " + damage + ") does not exist in "
                    + VersionName + ".";
            WriteDamage(stack, 0);
            if (to) WriteDamage(stack, RedBed);
            return null;
        }

        /// <summary>Describes the first tag feature that would be lost, or null.</summary>
        string MissingFeature(IEraAdapter source, NbtTag extra, long sourceRank)
        {
            if (extra == null) return null;
            // Block and entity data hold ids of their own, which are not converted.
            if (source.Era != Era)
                foreach (string key in new[] { "BlockEntityTag", "EntityTag" })
                    if (extra.Contains(key)) return "stored data (" + key + ")";
            long rank = Rank(this);
            if (rank >= sourceRank) return null;

            foreach (var feature in Features)
            {
                NbtTag value;
                if (rank >= feature.MinRank || !extra.TryGet(feature.Key, out value)) continue;
                long number;
                // A flag or generation of 0 means the same as none.
                if (NbtNumbers.TryReadLong(value, out number) && number == 0) continue;
                return feature.Text;
            }
            NbtTag display = Child(extra, "display", NbtTagType.Compound);
            if (display != null)
            {
                if (rank < 1139 && display.Contains("LocName")) return "a translated name";
                if (rank < 819 && display.Contains("MapColor")) return "a map color";
            }
            NbtTag modifiers = Child(extra, "AttributeModifiers", NbtTagType.List);
            if (rank < DataVersionPolicy.FirstB && modifiers != null && modifiers.Any(
                    m => m.Type == NbtTagType.Compound && m.Contains("Slot")))
                return "attribute modifiers limited to a slot";
            return null;
        }

        /// <summary>Re-encodes the pages of a written book for this era.</summary>
        /// <returns>Null, or why a page cannot be converted.</returns>
        string ConvertPages(IEraAdapter source, NbtTag stack, string name)
        {
            if (KindOf(stack) != ItemKind.WrittenBook) return null;
            NbtTag pages = Child(Extra(stack), "pages", NbtTagType.List);
            if (pages == null) return null;
            for (int i = 0; i < pages.Count; i++)
            {
                if (pages[i].Type != NbtTagType.String) continue;
                string text;
                if (!source.TryDecodePage(ItemKind.WrittenBook, (string)pages[i], out text))
                    return name + " has formatted text on page " + (i + 1) + ", which "
                        + VersionName + " books cannot keep.";
                pages[i].Value = EncodePage(ItemKind.WrittenBook, text);
            }
            return null;
        }
    }
}
