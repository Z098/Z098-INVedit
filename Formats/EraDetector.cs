using System;
using System.Globalization;
using Minecraft.NBT;

namespace INVedit.Formats
{
    /// <summary>The kind of file being detected; it decides where the player data is.</summary>
    public enum NbtFileKind
    {
        /// <summary>A world's level.dat: the player is in Data.Player, if there at all.</summary>
        LevelDat,

        /// <summary>A player .dat file: the root is the player.</summary>
        PlayerDat,

        /// <summary>A standalone .inv inventory file.</summary>
        Inv
    }

    /// <summary>
    /// Tells which format era a loaded file is in. Pure logic: it reads the tree and changes
    /// nothing. When the file does not show its era clearly it is refused, because saving in the
    /// wrong format loses items.
    /// </summary>
    public static class EraDetector
    {
        /// <summary>The String key in the root of a .inv file that names its era ("A" or "B").
        /// </summary>
        public const string InvMarkerKey = "INVeditEra";

        /// <summary>The reason given for a marker that names no era.</summary>
        const string BadMarker = "The .inv era marker is not recognized.";

        /// <summary>What the items of a file say about its era.</summary>
        sealed class IdEvidence
        {
            /// <summary>A TAG_Short id was seen (1.7).</summary>
            public bool Numeric;

            /// <summary>A namespaced String id was seen (1.8 and later).</summary>
            public bool Named;

            /// <summary>A digit-only String id was seen (written by INVedit 1.1.0).</summary>
            public bool Digits;

            /// <summary>A namespaced item lacks the Short Damage that 1.8 to 1.12 writes.
            /// </summary>
            public bool NamedWithoutDamage;
        }

        /// <summary>Detects the era of a document.</summary>
        /// <param name="document">The loaded file.</param>
        /// <param name="kind">What kind of file it is.</param>
        /// <returns>The era and what may be done with it.</returns>
        /// <exception cref="ArgumentNullException">The document is null.</exception>
        public static EraResult Detect(NbtDocument document, NbtFileKind kind)
        {
            if (document == null)
                throw new ArgumentNullException(nameof(document));

            NbtTag root = document.Root;
            NbtTag data = null;
            NbtTag player = root;
            if (kind == NbtFileKind.LevelDat)
            {
                if (!root.TryGet("Data", out data) || data.Type != NbtTagType.Compound)
                    return Unknown("No Data compound in level.dat.");
                // Servers and 26.4.1 worlds have no Data.Player; a wrong type is damage.
                if (!data.TryGet("Player", out player))
                    player = null;
                else if (player.Type != NbtTagType.Compound)
                    return Unknown("Data.Player is not a compound.");
            }

            NbtTag first = Find(data ?? root, "DataVersion");
            NbtTag second = data != null && player != null ? Find(player, "DataVersion") : null;
            NbtTag marker = kind == NbtFileKind.Inv ? Find(root, InvMarkerKey) : null;
            var ids = new IdEvidence();

            // Rule 1: a DataVersion decides the era.
            if (first != null || second != null)
                return CheckVersioned(FromDataVersion(first, second), marker, player, ids);

            string fault = player == null ? null : ReadItems(player, ids);
            if (fault != null)
                return Unknown(fault);
            // 1.13 to 1.20.4 items have namespaced ids too, but no top-level Damage.
            if (ids.NamedWithoutDamage)
                return Unknown("A text item id has no Short Damage.");
            if (ids.Numeric && ids.Named)
                return Mismatched("Numeric and text item ids are mixed.");
            // 1.1.0 could put a 1.7 item into a newer file, so the ids alone are not trusted.
            if (ids.Numeric && HasNewerKeys(data, player))
                return Mismatched("Numeric item ids in a file with keys added in 1.8.");
            if (ids.Named && HasOlderKey(player))
                return Mismatched("Text item ids in a file with a key used only up to 1.7.");

            if (marker != null)
                return FromMarker(marker, ids);

            // Rule 2: the id type separates 1.7 from 1.8 and later.
            if (ids.Numeric)
                return EraResult.ForEra(FormatEra.A, null, "Numeric item ids.");
            if (ids.Named)
                return EraResult.ForEra(FormatEra.B, null, "Text item ids.");

            if (kind == NbtFileKind.Inv)
            {
                // Only the 1.1.0 item list, a 1.7 catalog, writes a .inv like this; saving it
                // as A turns the ids into Shorts. A .dat is left to its keys, because 1.1.0
                // could damage a 1.8 file the same way.
                if (ids.Digits)
                    return EraResult.ForEra(FormatEra.A, null, "Digit-only text ids in a .inv.");
                return new EraResult(EraStatus.Undetermined, FormatEra.Unknown, null,
                    "No marker and no item that shows the era.");
            }

            return FromSignals(data, player);
        }

        /// <summary>Rule 1: classifies by DataVersion; two that disagree are refused.</summary>
        /// <param name="first">Data.DataVersion, or the root's in a player or .inv file.
        /// </param>
        /// <param name="second">Data.Player.DataVersion in a level.dat; may be null.</param>
        /// <returns>The result.</returns>
        static EraResult FromDataVersion(NbtTag first, NbtTag second)
        {
            long a = 0, b = 0;
            if (first != null && !NbtNumbers.TryReadLong(first, out a)
                || second != null && !NbtNumbers.TryReadLong(second, out b))
                return Unknown("DataVersion is not a whole number.");
            if (first != null && second != null && a != b)
                return Mismatched("The level and player DataVersion differ.");
            return DataVersionPolicy.Classify(first != null ? a : b);
        }

        /// <summary>
        /// Refuses a DataVersion result that the .inv marker or, for an era that would be
        /// saved, the items contradict.
        /// </summary>
        /// <param name="result">What the DataVersion says.</param>
        /// <param name="marker">The .inv marker; null when there is none.</param>
        /// <param name="player">The player compound; null when level.dat has none.</param>
        /// <param name="ids">Receives what the items say.</param>
        /// <returns>The result, or a refusal.</returns>
        static EraResult CheckVersioned(EraResult result, NbtTag marker, NbtTag player,
            IdEvidence ids)
        {
            // A refusal that names no era stands as it is.
            if (result.Era == FormatEra.Unknown)
                return result;
            if (marker != null)
            {
                FormatEra marked = MarkerEra(marker);
                if (marked == FormatEra.Unknown)
                    return Unknown(BadMarker, result.DataVersion);
                if (marked != result.Era)
                    return Mismatched("The .inv era marker and DataVersion disagree.",
                        result.DataVersion);
            }
            if (!result.IsEditable || player == null)
                return result;
            string fault = ReadItems(player, ids);
            if (fault != null)
                return Unknown(fault, result.DataVersion);
            // Digit-only text ids stay allowed: 1.1.0 wrote them into files of any era.
            if (ids.Numeric)
                return Mismatched("Numeric item ids in a file with a DataVersion.",
                    result.DataVersion);
            return result;
        }

        /// <summary>Uses the era marker of a .inv file, unless its items contradict it.
        /// </summary>
        /// <param name="marker">The marker tag.</param>
        /// <param name="ids">What the items say.</param>
        /// <returns>The result.</returns>
        static EraResult FromMarker(NbtTag marker, IdEvidence ids)
        {
            FormatEra era = MarkerEra(marker);
            if (era == FormatEra.Unknown)
                return Unknown(BadMarker);
            // Numeric ids only exist in A, text ids only from B on.
            if (ids.Numeric && era != FormatEra.A || ids.Named && era == FormatEra.A)
                return Mismatched("The .inv era marker and the item ids disagree.");
            return EraResult.ForEra(era, null, "The .inv era marker.");
        }

        /// <summary>The era a marker tag names.</summary>
        /// <param name="marker">The marker tag.</param>
        /// <returns>The era, or Unknown when the tag is not a String "A" to "E".</returns>
        static FormatEra MarkerEra(NbtTag marker)
        {
            switch (marker.Type == NbtTagType.String ? (string)marker.Value : null)
            {
                case "A": return FormatEra.A;
                case "B": return FormatEra.B;
                case "C": return FormatEra.C;
                case "D": return FormatEra.D;
                case "E": return FormatEra.E;
                default: return FormatEra.Unknown;
            }
        }

        /// <summary>
        /// Rule 3, for a .dat without DataVersion or telling items: keys that the game added in
        /// 1.8, and the player key it dropped then.
        /// </summary>
        /// <param name="data">The Data compound of a level.dat, else null.</param>
        /// <param name="player">The player compound; null when level.dat has none.</param>
        /// <returns>The result.</returns>
        static EraResult FromSignals(NbtTag data, NbtTag player)
        {
            bool newer = HasNewerKeys(data, player);
            bool older = HasOlderKey(player);

            if (newer && older)
                return Mismatched("Keys of both 1.7 and 1.8 are present.");
            if (newer)
                return EraResult.ForEra(FormatEra.B, null, "Keys added in 1.8.");
            if (older)
                return EraResult.ForEra(FormatEra.A, null, "Key used only up to 1.7.");
            return Unknown("No DataVersion, item or key shows the era.");
        }

        /// <summary>Tells whether the file holds a key the game added in 1.8.</summary>
        /// <param name="data">The Data compound of a level.dat, else null.</param>
        /// <param name="player">The player compound; may be null.</param>
        /// <returns>True for XpSeed, HurtByTimestamp or a Border key.</returns>
        static bool HasNewerKeys(NbtTag data, NbtTag player)
        {
            if (player != null
                && (player.Contains("XpSeed") || player.Contains("HurtByTimestamp")))
                return true;
            if (data != null)
                foreach (NbtTag tag in data)
                    if (tag.Name.StartsWith("Border", StringComparison.Ordinal))
                        return true;
            return false;
        }

        /// <summary>Tells whether the player holds a key the game dropped in 1.8.</summary>
        /// <param name="player">The player compound; may be null.</param>
        /// <returns>True for AttackTime.</returns>
        static bool HasOlderKey(NbtTag player)
        {
            return player != null && player.Contains("AttackTime");
        }

        /// <summary>Collects what the items of Inventory and EnderItems say. A missing list
        /// says nothing.</summary>
        /// <param name="player">The compound holding the lists.</param>
        /// <param name="ids">The evidence to add to.</param>
        /// <returns>Null, or why the items fit no era this build edits.</returns>
        static string ReadItems(NbtTag player, IdEvidence ids)
        {
            return ReadList(player, "Inventory", ids) ?? ReadList(player, "EnderItems", ids);
        }

        /// <summary>Collects what the items of one list say.</summary>
        /// <param name="player">The compound holding the list.</param>
        /// <param name="key">The list's key.</param>
        /// <param name="ids">The evidence to add to.</param>
        /// <returns>Null, or the fault found.</returns>
        static string ReadList(NbtTag player, string key, IdEvidence ids)
        {
            const string shape = "An item list has an unexpected shape.";
            NbtTag list = Find(player, key);
            if (list == null)
                return null;
            if (list.Type != NbtTagType.List)
                return shape;
            foreach (NbtTag item in list)
            {
                if (item.Type != NbtTagType.Compound)
                    return shape;
                string fault = ReadItem(item, ids);
                if (fault != null)
                    return fault;
            }
            return null;
        }

        /// <summary>Collects what one item says.</summary>
        /// <param name="item">The item compound.</param>
        /// <param name="ids">The evidence to add to.</param>
        /// <returns>Null, or the fault found.</returns>
        static string ReadItem(NbtTag item, IdEvidence ids)
        {
            const string form = "An item id is of no known form.";
            if (item.Contains("count") || item.Contains("components"))
                return "An item has the shape of 1.20.5 or later.";
            NbtTag id = Find(item, "id");
            if (id == null)
                return "An item has no id.";
            if (id.Type == NbtTagType.Short)
            {
                ids.Numeric = true;
                return null;
            }
            if (id.Type != NbtTagType.String)
                return form;

            string text = (string)id.Value;
            int colon = text.IndexOf(':');
            if (colon > 0 && colon < text.Length - 1)
            {
                ids.Named = true;
                NbtTag damage = Find(item, "Damage");
                if (damage == null || damage.Type != NbtTagType.Short)
                    ids.NamedWithoutDamage = true;
                return null;
            }
            // INVedit 1.1.0 wrote ids such as "276". The test is that of Item.FixStringId, so
            // every id accepted here can be repaired.
            short number;
            if (!short.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture,
                    out number))
                return form;
            ids.Digits = true;
            return null;
        }

        /// <summary>The child of a compound, or null when it is absent.</summary>
        /// <param name="compound">The compound to look in.</param>
        /// <param name="key">The key.</param>
        /// <returns>The tag or null.</returns>
        static NbtTag Find(NbtTag compound, string key)
        {
            NbtTag tag;
            return compound.TryGet(key, out tag) ? tag : null;
        }

        /// <summary>A refusal because the era cannot be told.</summary>
        /// <param name="reason">Why.</param>
        /// <param name="dataVersion">The file's DataVersion, if it has one.</param>
        /// <returns>The result.</returns>
        static EraResult Unknown(string reason, long? dataVersion = null)
        {
            return new EraResult(EraStatus.RefusedUnknown, FormatEra.Unknown, dataVersion,
                reason);
        }

        /// <summary>A refusal because parts of the file disagree.</summary>
        /// <param name="reason">Why.</param>
        /// <param name="dataVersion">The file's DataVersion, if it has one.</param>
        /// <returns>The result.</returns>
        static EraResult Mismatched(string reason, long? dataVersion = null)
        {
            return new EraResult(EraStatus.RefusedMismatched, FormatEra.Unknown, dataVersion,
                reason);
        }
    }
}
