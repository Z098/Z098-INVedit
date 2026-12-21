using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit.Saves
{
    /// <summary>What <see cref="WorldFile.Open"/> found.</summary>
    internal enum OpenStatus
    {
        /// <summary>The player's items can be edited.</summary>
        Opened,

        /// <summary>A level.dat without a player: the user picks one of the player files and
        /// opens that instead.</summary>
        NeedsPlayer,

        /// <summary>The file must not be edited; see <see cref="WorldFile.Message"/>.</summary>
        Refused
    }

    /// <summary>
    /// The state of a file when it was read or written: its length, last write time and
    /// SHA-256. A save compares it with the file on disk, so that changes made by the game in
    /// the meantime are not overwritten.
    /// </summary>
    internal sealed class FileBaseline
    {
        /// <summary>The length in bytes.</summary>
        readonly long length;

        /// <summary>The last write time, UTC.</summary>
        readonly DateTime lastWrite;

        /// <summary>The SHA-256 of the contents.</summary>
        readonly byte[] hash;

        /// <summary>Records a file's state.</summary>
        /// <param name="contents">The bytes that were read or written.</param>
        /// <param name="lastWriteUtc">The file's last write time.</param>
        public FileBaseline(byte[] contents, DateTime lastWriteUtc)
        {
            length = contents.LongLength;
            lastWrite = lastWriteUtc;
            hash = Hash(contents);
        }

        /// <summary>Tells whether the file is still as recorded.</summary>
        /// <param name="contents">The file's bytes now.</param>
        /// <param name="lastWriteUtc">The file's last write time now.</param>
        /// <returns>True when nothing differs.</returns>
        public bool Matches(byte[] contents, DateTime lastWriteUtc)
        {
            return contents.LongLength == length && lastWriteUtc == lastWrite
                && Hash(contents).SequenceEqual(hash);
        }

        /// <summary>The SHA-256 of some bytes.</summary>
        static byte[] Hash(byte[] contents)
        {
            using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(contents);
        }
    }

    /// <summary>
    /// One opened inventory file: the parsed tree, the player compound that holds the items,
    /// the detected format and the baseline for a later save. Opening never changes the file.
    /// </summary>
    internal sealed class WorldFile
    {
        /// <summary>The full path of the file.</summary>
        public string Path { get; private set; }

        /// <summary>Where the player data is in the file.</summary>
        public NbtFileKind Kind { get; private set; }

        /// <summary>Whether the file can be edited.</summary>
        public OpenStatus Status { get; private set; }

        /// <summary>Why the file was not opened, for the user; null when it was.</summary>
        public string Message { get; private set; }

        /// <summary>The format detection result.</summary>
        public EraResult Detection { get; private set; }

        /// <summary>The parsed file.</summary>
        public NbtDocument Document { get; private set; }

        /// <summary>The compound holding Inventory (the root of a player or .inv file); null
        /// unless <see cref="Status"/> is <see cref="OpenStatus.Opened"/>.</summary>
        public NbtTag Player { get; private set; }

        /// <summary>The player files to choose from, when <see cref="Status"/> is
        /// <see cref="OpenStatus.NeedsPlayer"/>.</summary>
        public IList<string> PlayerFiles { get; private set; } = new string[0];

        /// <summary>The state of the file as read.</summary>
        public FileBaseline Baseline { get; private set; }

        /// <summary>The era, or Unknown for a .inv file that does not show one (an empty one
        /// without a marker).</summary>
        public FormatEra Era { get { return Detection.Era; } }

        /// <summary>The root key of a .inv file that names a version without a DataVersion.
        /// </summary>
        public const string InvVersionKey = "INVeditVersion";

        /// <summary>The value of <see cref="InvVersionKey"/> for Minecraft 1.8.</summary>
        public const string Version18 = "1.8";

        /// <summary>
        /// How this file's items are stored. An Unknown era (an empty .inv without a marker)
        /// is taken as 1.7, the format INVedit 1.1.0 wrote. A world without DataVersion is
        /// 1.8; a .inv without one is 1.8 only when it says so, else the version is unknown.
        /// </summary>
        public IEraAdapter Adapter
        {
            get
            {
                if (Era != FormatEra.B) return EraAAdapter.Instance;
                long? version = Detection.DataVersion;
                if (Kind != NbtFileKind.Inv || version != null) return EraBAdapter.For(version);
                NbtTag tag;
                return Document.Root.TryGet(InvVersionKey, out tag)
                    && tag.Type == NbtTagType.String && (string)tag == Version18
                    ? EraBAdapter.For(null) : EraBAdapter.UnknownVersion;
            }
        }

        /// <summary>Instances come from <see cref="Open"/> and <see cref="FromBytes"/>.
        /// </summary>
        WorldFile()
        {
        }

        /// <summary>Reads a file and decides whether it can be edited.</summary>
        /// <param name="path">A .dat or .inv file.</param>
        /// <returns>The opened, refused or player-less file.</returns>
        /// <exception cref="IOException">The file cannot be read.</exception>
        /// <exception cref="UnauthorizedAccessException">Access is denied.</exception>
        /// <exception cref="NbtFormatException">The file is not valid NBT.</exception>
        public static WorldFile Open(string path)
        {
            string full = System.IO.Path.GetFullPath(path);
            // Time first: a change during the read then shows up as a changed file.
            DateTime time = File.GetLastWriteTimeUtc(full);
            WorldFile file = FromBytes(full, File.ReadAllBytes(full), time);
            Logger.Info("Opened a file: " + file.Status + ", " + file.Detection.Status
                + ", era " + file.Era + ", " + file.Detection.Reason);
            // The messages are fixed texts with versions, never a path or file contents.
            if (file.Status == OpenStatus.Refused)
                Logger.Warn("Refused to open a file: " + file.Message);
            return file;
        }

        /// <summary>Like <see cref="Open"/>, for bytes already read from a file.</summary>
        /// <param name="path">The full path the bytes belong to.</param>
        /// <param name="contents">The file contents.</param>
        /// <param name="lastWriteUtc">The file's last write time.</param>
        /// <returns>The file.</returns>
        internal static WorldFile FromBytes(string path, byte[] contents, DateTime lastWriteUtc)
        {
            NbtDocument document = NbtDocument.Parse(contents);
            var file = new WorldFile
            {
                Path = path,
                Kind = KindOf(path, document.Root),
                Document = document,
                Baseline = new FileBaseline(contents, lastWriteUtc)
            };
            // A level.dat without a player is checked first: detection may refuse it for
            // lack of signs although the player files can be edited.
            if (file.Kind == NbtFileKind.LevelDat && IsPlayerless(document.Root))
                file.ChoosePlayer();
            else
                file.Detect();
            return file;
        }

        /// <summary>A .inv by its name; a level.dat by its Data compound or name; anything
        /// else is a player file.</summary>
        static NbtFileKind KindOf(string path, NbtTag root)
        {
            if (SaveLogic.IsInvFile(path))
                return NbtFileKind.Inv;
            string name = System.IO.Path.GetFileName(path);
            return root.Contains("Data")
                || string.Equals(name, "level.dat", StringComparison.OrdinalIgnoreCase)
                ? NbtFileKind.LevelDat : NbtFileKind.PlayerDat;
        }

        /// <summary>Whether a level.dat has a Data compound with no Player in it.</summary>
        static bool IsPlayerless(NbtTag root)
        {
            NbtTag data;
            return root.TryGet("Data", out data) && data.Type == NbtTagType.Compound
                && !data.Contains("Player");
        }

        /// <summary>Handles a file that has its player, or is damaged.</summary>
        void Detect()
        {
            Detection = EraDetector.Detect(Document, Kind);
            if (!Detection.IsEditable && Detection.Status != EraStatus.Undetermined)
            {
                Refuse(RefusalText(Detection));
                return;
            }
            NbtTag player = Document.Root;
            if (Kind == NbtFileKind.LevelDat)
                player = player["Data"]["Player"];
            NbtTag list;
            // Detection does not require the list; without it there is nothing to edit.
            if (!player.TryGet("Inventory", out list) || list.Type != NbtTagType.List)
            {
                Refuse("This file has no inventory list.");
                return;
            }
            Player = player;
            Status = OpenStatus.Opened;
        }

        /// <summary>Handles a level.dat without a player: refused when its DataVersion names a
        /// format that is not edited, otherwise the player files are listed.</summary>
        void ChoosePlayer()
        {
            NbtTag tag;
            if (Document.Root["Data"].TryGet("DataVersion", out tag))
            {
                long version;
                Detection = NbtNumbers.TryReadLong(tag, out version)
                    ? DataVersionPolicy.Classify(version)
                    : EraDetector.Detect(Document, Kind);
                if (!Detection.IsEditable)
                {
                    Refuse(RefusalText(Detection) + (Detection.Era == FormatEra.E
                        ? " This world keeps its players in the players/data folder, which "
                            + "this version cannot edit either."
                        : ""));
                    return;
                }
            }
            else
                Detection = EraDetector.Detect(Document, Kind);

            PlayerFiles = FindPlayerFiles(System.IO.Path.GetDirectoryName(Path));
            if (PlayerFiles.Count == 0)
            {
                Refuse("This world has no player in level.dat and no player files.");
                return;
            }
            Status = OpenStatus.NeedsPlayer;
            Message = "This world has no player in level.dat. Choose a player file.";
        }

        /// <summary>The .dat files of a world's playerdata and (before 1.7.6) players folders.
        /// </summary>
        static IList<string> FindPlayerFiles(string world)
        {
            var found = new List<string>();
            foreach (string name in new[] { "playerdata", "players" })
            {
                string folder = System.IO.Path.Combine(world, name);
                if (!Directory.Exists(folder)) continue;
                // The extension test drops names such as x.dat_old, which "*.dat" matches.
                found.AddRange(Directory.GetFiles(folder, "*.dat")
                    .Where(SaveLogic.IsDatFile)
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
            }
            return found;
        }

        /// <summary>Marks the file as not editable.</summary>
        void Refuse(string message)
        {
            Status = OpenStatus.Refused;
            Message = message;
        }

        /// <summary>The message for a file whose format is not edited.</summary>
        static string RefusalText(EraResult result)
        {
            switch (result.Status)
            {
                case EraStatus.RefusedEra:
                    return "This file is from " + result.Era.DisplayName()
                        + ", which this version cannot edit.";
                case EraStatus.RefusedTooNew:
                    return "This file is from a newer Minecraft version than INVedit knows.";
                default:
                    return "The format of this file cannot be told for certain, so it is not "
                        + "opened. " + result.Reason;
            }
        }
    }
}
