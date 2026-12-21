namespace INVedit.Formats
{
    /// <summary>What the editor may do with a file of a detected format.</summary>
    public enum EraStatus
    {
        /// <summary>The era can be opened and saved.</summary>
        Editable,

        /// <summary>A known era that this build does not edit.</summary>
        RefusedEra,

        /// <summary>Newer than the newest known DataVersion.</summary>
        RefusedTooNew,

        /// <summary>The format cannot be told, so it is refused rather than guessed.</summary>
        RefusedUnknown,

        /// <summary>Parts of the file disagree about the format.</summary>
        RefusedMismatched,

        /// <summary>A .inv file with nothing in it that depends on an era.</summary>
        Undetermined
    }

    /// <summary>The outcome of format detection. Instances never change.</summary>
    public sealed class EraResult
    {
        /// <summary>What may be done with the file.</summary>
        public EraStatus Status { get; }

        /// <summary>The era, or <see cref="FormatEra.Unknown"/> when there is none to name.
        /// </summary>
        public FormatEra Era { get; }

        /// <summary>The DataVersion the decision was based on, or null when the file has none
        /// (or has disagreeing ones).</summary>
        public long? DataVersion { get; }

        /// <summary>A short explanation for logs and messages. It holds only format facts,
        /// never text from the file.</summary>
        public string Reason { get; }

        /// <summary>True only when the file may be opened and saved.</summary>
        public bool IsEditable
        {
            get { return Status == EraStatus.Editable; }
        }

        /// <summary>Creates a result.</summary>
        /// <param name="status">What may be done with the file.</param>
        /// <param name="era">The era.</param>
        /// <param name="dataVersion">The DataVersion, if the file has one.</param>
        /// <param name="reason">Why this was decided.</param>
        internal EraResult(EraStatus status, FormatEra era, long? dataVersion, string reason)
        {
            Status = status;
            Era = era;
            DataVersion = dataVersion;
            Reason = reason;
        }

        /// <summary>A result for a known era: editable for A and B, refused for C to E.
        /// </summary>
        /// <param name="era">A known era.</param>
        /// <param name="dataVersion">The DataVersion, if the file has one.</param>
        /// <param name="reason">Why this era was chosen.</param>
        /// <returns>The result.</returns>
        internal static EraResult ForEra(FormatEra era, long? dataVersion, string reason)
        {
            EraStatus status = DataVersionPolicy.IsEditable(era)
                ? EraStatus.Editable : EraStatus.RefusedEra;
            return new EraResult(status, era, dataVersion, reason);
        }
    }

    /// <summary>
    /// Maps a DataVersion to an era and decides which eras this build edits. Pure logic.
    /// </summary>
    public static class DataVersionPolicy
    {
        /// <summary>The lowest DataVersion of era B; anything lower is unknown.</summary>
        public const int FirstB = 100;

        /// <summary>The DataVersion of 1.12.2, the last of era B.</summary>
        public const int LastB = 1343;

        /// <summary>The DataVersion of 1.13, the first of era C. The values between
        /// <see cref="LastB"/> and this are 1.13 snapshots with mixed formats.</summary>
        public const int FirstC = 1519;

        /// <summary>The first DataVersion of era D.</summary>
        public const int FirstD = 3837;

        /// <summary>The first DataVersion of era E.</summary>
        public const int FirstE = 4325;

        /// <summary>The DataVersion of 26.4.1, the newest known.</summary>
        public const int Newest = 5141;

        /// <summary>Tells whether this build edits the era.</summary>
        /// <param name="era">The era.</param>
        /// <returns>True for A and B.</returns>
        public static bool IsEditable(FormatEra era)
        {
            return era == FormatEra.A || era == FormatEra.B;
        }

        /// <summary>Decides the era of a file from its DataVersion.</summary>
        /// <param name="dataVersion">The value of the DataVersion tag.</param>
        /// <returns>The era, or a refusal as too new or unknown. Never era A, because 1.7
        /// files have no DataVersion.</returns>
        public static EraResult Classify(long dataVersion)
        {
            if (dataVersion > Newest)
                return new EraResult(EraStatus.RefusedTooNew, FormatEra.Unknown, dataVersion,
                    "DataVersion " + dataVersion + " is newer than " + Newest + ".");
            string reason = "DataVersion " + dataVersion + ".";
            if (dataVersion >= FirstE)
                return EraResult.ForEra(FormatEra.E, dataVersion, reason);
            if (dataVersion >= FirstD)
                return EraResult.ForEra(FormatEra.D, dataVersion, reason);
            if (dataVersion >= FirstC)
                return EraResult.ForEra(FormatEra.C, dataVersion, reason);
            if (dataVersion >= FirstB && dataVersion <= LastB)
                return EraResult.ForEra(FormatEra.B, dataVersion, reason);
            return new EraResult(EraStatus.RefusedUnknown, FormatEra.Unknown, dataVersion,
                "DataVersion " + dataVersion + " belongs to no supported release.");
        }
    }
}
