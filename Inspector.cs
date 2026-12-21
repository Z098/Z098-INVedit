using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using INVedit.Formats;
using INVedit.Saves;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>
    /// The <c>--inspect</c> report: how INVedit sees a file. It only reads, and it is meant to
    /// be shared, so it holds numbers, item ids and known key names only: no text values,
    /// names, UUIDs, coordinates, seeds, file names or folders. Anything else found in the
    /// file, including an unfamiliar key name or item id, is shown as a placeholder.
    /// </summary>
    internal static class Inspector
    {
        /// <summary>Exit code: the file was read and can be edited, or has player files.
        /// </summary>
        public const int Editable = 0;

        /// <summary>Exit code: the file could not be read, or --log names it.</summary>
        public const int Unreadable = 1;

        /// <summary>Exit code: the file was read but would not be opened.</summary>
        public const int NotEditable = 2;

        /// <summary>Shown instead of a key name that is not one of Minecraft's.</summary>
        const string OtherKey = "<other>";

        /// <summary>Key names of the game that may be printed. Others could be user data.
        /// </summary>
        static readonly HashSet<string> KnownKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "Count", "count", "Slot", "Damage", "tag", "components", "ench",
            "Enchantments", "StoredEnchantments", "display", "Name", "Lore", "color",
            "SkullOwner", "title", "author", "pages", "resolved", "generation", "RepairCost",
            "Unbreakable", "HideFlags", "AttributeModifiers", "CanDestroy", "CanPlaceOn",
            "BlockEntityTag", "BlockStateTag", "EntityTag", "CustomPotionEffects",
            "CustomPotionColor", "Potion", "Fireworks", "Explosion", "map",
            "map_scale_direction", "Decorations", "ChargedProjectiles", "Charged", "Items",
            "CustomModelData", "Trim", "head", "chest", "legs", "feet", "offhand", "mainhand",
            "body", "saddle"
        };

        /// <summary>A vanilla item id.</summary>
        static readonly Regex VanillaId = new Regex(@"\Aminecraft:[a-z0-9_]{1,64}\z");

        /// <summary>A component key of 1.20.5 or later.</summary>
        static readonly Regex VanillaComponent = new Regex(@"\Aminecraft:[a-z0-9_/]{1,64}\z");

        /// <summary>Reads a file and describes it. Never throws and never writes to it.
        /// </summary>
        /// <param name="path">The file.</param>
        /// <param name="report">The report text.</param>
        /// <returns><see cref="Editable"/>, <see cref="Unreadable"/> or
        /// <see cref="NotEditable"/>.</returns>
        public static int Inspect(string path, out string report)
        {
            var text = new StringBuilder();
            text.AppendLine("INVedit inspect report");
            text.AppendLine("App version: " + VersionInfo.InformationalVersion);
            int code;
            try
            {
                string full = Path.GetFullPath(path);
                DateTime time = File.GetLastWriteTimeUtc(full);
                WorldFile file = WorldFile.FromBytes(full, File.ReadAllBytes(full), time);
                Describe(file, text);
                code = file.Status == OpenStatus.Refused ? NotEditable : Editable;
            }
            catch (Exception ex)
            {
                // Only the type: the message can quote the path or the file's contents.
                text.AppendLine("Could not read the file: " + ex.GetType().Name);
                code = Unreadable;
            }
            report = text.ToString();
            return code;
        }

        /// <summary>Writes the detection result, its signals and the items.</summary>
        static void Describe(WorldFile file, StringBuilder text)
        {
            EraResult detection = file.Detection;
            text.AppendLine("File kind: " + file.Kind);
            text.AppendLine("Compression: " + file.Document.Compression);
            text.AppendLine("Open result: " + file.Status);
            text.AppendLine("Detection: " + detection.Status + ", era " + detection.Era);
            text.AppendLine("Reason: " + detection.Reason);
            text.AppendLine("DataVersion: "
                + (detection.DataVersion?.ToString() ?? "none"));
            if (file.Status == OpenStatus.NeedsPlayer)
                text.AppendLine("Player files: " + file.PlayerFiles.Count);

            NbtTag root = file.Document.Root;
            NbtTag data = null, player = root;
            if (file.Kind == NbtFileKind.LevelDat)
            {
                data = Child(root, "Data", NbtTagType.Compound);
                player = data == null ? null : Child(data, "Player", NbtTagType.Compound);
                text.AppendLine("Data compound: " + (data != null));
                text.AppendLine("Data.Player: " + (player != null));
                if (data != null)
                {
                    text.AppendLine("Data.DataVersion: " + Number(data, "DataVersion"));
                    text.AppendLine("Border keys: " + data.Any(tag =>
                        tag.Name.StartsWith("Border", StringComparison.Ordinal)));
                }
            }
            if (file.Kind == NbtFileKind.Inv)
                text.AppendLine(".inv era marker: " + Marker(root));
            if (player == null) return;

            text.AppendLine("Player DataVersion: " + Number(player, "DataVersion"));
            foreach (string key in new[] { "XpSeed", "HurtByTimestamp", "AttackTime" })
                text.AppendLine(key + " key: " + player.Contains(key));
            foreach (string name in new[] { "Inventory", "EnderItems" })
                DescribeList(player, name, text);
            NbtTag equipment = Child(player, "equipment", NbtTagType.Compound);
            if (equipment != null)
            {
                text.AppendLine("equipment:");
                foreach (NbtTag item in equipment)
                    text.AppendLine("  " + KeyName(item.Name) + " " + DescribeItem(item));
            }
        }

        /// <summary>Writes one line per entry of an item list.</summary>
        static void DescribeList(NbtTag player, string name, StringBuilder text)
        {
            NbtTag list;
            if (!player.TryGet(name, out list))
                text.AppendLine(name + ": absent");
            else if (list.Type != NbtTagType.List)
                text.AppendLine(name + ": not a list");
            else
            {
                text.AppendLine(name + ": " + list.Count + " entries");
                foreach (NbtTag item in list)
                    text.AppendLine("  " + DescribeItem(item));
            }
        }

        /// <summary>One item: slot, id and its form, count, damage and key names.</summary>
        static string DescribeItem(NbtTag item)
        {
            if (item.Type != NbtTagType.Compound) return "not a compound";
            var line = new StringBuilder();
            line.Append("Slot=").Append(Number(item, "Slot"));
            line.Append(" id=").Append(Id(item));
            line.Append(item.Contains("count")
                ? " count=" + Number(item, "count") : " Count=" + Number(item, "Count"));
            line.Append(" Damage=").Append(Number(item, "Damage"));
            line.Append(" keys=[").Append(Keys(item)).Append(']');
            NbtTag tag = Child(item, "tag", NbtTagType.Compound);
            if (tag != null) line.Append(" tag=[").Append(Keys(tag)).Append(']');
            NbtTag components = Child(item, "components", NbtTagType.Compound);
            if (components != null)
                line.Append(" components=[").Append(string.Join(",", components.Select(c =>
                    VanillaComponent.IsMatch(c.Name) ? c.Name : OtherKey))).Append(']');
            return line.ToString();
        }

        /// <summary>The item id with its NBT type; a text that is not a vanilla or numeric id
        /// is withheld.</summary>
        static string Id(NbtTag item)
        {
            NbtTag id;
            if (!item.TryGet("id", out id)) return "absent";
            long number;
            if (NbtNumbers.TryReadLong(id, out number)) return number + " (" + id.Type + ")";
            if (id.Type != NbtTagType.String) return "(" + id.Type + ")";
            string value = (string)id.Value;
            short digits;
            if (VanillaId.IsMatch(value)) return value + " (String)";
            if (short.TryParse(value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out digits))
                return digits + " (String)";
            return "<custom> (String)";
        }

        /// <summary>The key names of a compound, unfamiliar ones withheld.</summary>
        static string Keys(NbtTag compound)
        {
            return string.Join(",", compound.Select(tag => KeyName(tag.Name)));
        }

        /// <summary>A key name if it is one of the game's.</summary>
        static string KeyName(string name)
        {
            return KnownKeys.Contains(name) ? name : OtherKey;
        }

        /// <summary>An integer tag's value; "absent" or "not a number" otherwise.</summary>
        static string Number(NbtTag compound, string key)
        {
            NbtTag tag;
            if (!compound.TryGet(key, out tag)) return "absent";
            long number;
            return NbtNumbers.TryReadLong(tag, out number) ? number.ToString() : "not a number";
        }

        /// <summary>The .inv era marker, only when it is one of the known letters.</summary>
        static string Marker(NbtTag root)
        {
            NbtTag tag;
            if (!root.TryGet(EraDetector.InvMarkerKey, out tag)) return "absent";
            string value = tag.Type == NbtTagType.String ? (string)tag.Value : null;
            return new[] { "A", "B", "C", "D", "E" }.Contains(value) ? value : "not recognized";
        }

        /// <summary>The child of a compound with a given type, or null.</summary>
        static NbtTag Child(NbtTag compound, string key, NbtTagType type)
        {
            NbtTag tag;
            return compound.TryGet(key, out tag) && tag.Type == type ? tag : null;
        }
    }
}
