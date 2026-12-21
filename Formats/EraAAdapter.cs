using System.Globalization;
using Minecraft.NBT;

namespace INVedit.Formats
{
    /// <summary>Minecraft 1.7 and older: TAG_Short numeric ids and plain book pages.</summary>
    internal sealed class EraAAdapter : EraAdapterBase
    {
        /// <summary>The only instance; the adapter has no state.</summary>
        public static readonly EraAAdapter Instance = new EraAAdapter();

        /// <summary>Use <see cref="Instance"/>.</summary>
        EraAAdapter() { }

        /// <inheritdoc/>
        public override FormatEra Era { get { return FormatEra.A; } }

        /// <inheritdoc/>
        public override string VersionName { get { return "Minecraft 1.7"; } }

        /// <inheritdoc/>
        public override string CatalogId(NbtTag stack)
        {
            return NumericId(stack);
        }

        /// <summary>Turns a digit-only TAG_String id (written by INVedit 1.1.0) into a
        /// TAG_Short. Minecraft 1.7 reads the id as a short, so the text form is lost in
        /// game.</summary>
        public override bool FixId(NbtTag stack)
        {
            NbtTag id;
            if (!stack.TryGet("id", out id) || id.Type != NbtTagType.String) return false;
            short numeric;
            // NumberStyles.None accepts digits only: no sign, spaces or separators.
            if (!short.TryParse((string)id, NumberStyles.None, CultureInfo.InvariantCulture,
                    out numeric))
                return false;
            id.Value = numeric;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryCreate(string id, byte count, byte slot, short damage,
            out NbtTag stack, out string problem)
        {
            stack = null;
            problem = null;
            short numeric;
            string mapped;
            if (!short.TryParse(id, NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out numeric)
                && !(Data.legacyIds.TryGetId(Namespaced(id), out mapped)
                    && short.TryParse(mapped, out numeric)))
            {
                problem = "'" + id + "' does not exist in " + VersionName + ".";
                return false;
            }
            stack = NewStack(numeric, count, slot, damage);
            return true;
        }

        /// <inheritdoc/>
        protected override bool TryWriteCatalogId(NbtTag stack, string catalogId)
        {
            short numeric;
            if (!short.TryParse(catalogId, out numeric)) return false;
            stack["id"] = NbtTag.Create(numeric);
            return true;
        }
    }
}
