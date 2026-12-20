using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace INVedit
{
    /// <summary>
    /// Backups made before a world file is overwritten. Each save makes a NEW copy named
    /// &lt;file&gt;.&lt;yyyyMMdd-HHmmss&gt;.backup (a "-2", "-3" suffix is added when that name is
    /// taken, e.g. two saves in the same second). Older backups are never deleted except by
    /// pruning to the newest <see cref="Keep"/> backups of the same file. If the new backup cannot
    /// be made, <see cref="Create"/> throws so the caller can abort the save before writing.
    /// </summary>
    public static class BackupLogic
    {
        /// <summary>How many backups of one file are kept; older ones are pruned.</summary>
        public const int Keep = 10;

        /// <summary>Matches the stamp and optional counter ending a backup file name.</summary>
        const string StampPattern = @"\.([0-9]{8}-[0-9]{6})(?:-([0-9]+))?\.backup$";

        /// <summary>One existing backup file, parsed from its name.</summary>
        class Entry
        {
            public string Path;
            public string Stamp;
            public int Counter;
        }

        /// <summary>
        /// Copies <paramref name="file"/> to a new timestamped backup, then prunes old backups.
        /// </summary>
        /// <param name="file">The existing world file (for example level.dat).</param>
        /// <param name="now">The time used for the name; null means now (a test hook).</param>
        /// <param name="keep">How many backups to keep after this one is made.</param>
        /// <returns>The full path of the new backup.</returns>
        /// <exception cref="ArgumentException">No file name was given.</exception>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        /// <exception cref="IOException">The file is locked, or no name was free.</exception>
        /// <exception cref="UnauthorizedAccessException">The folder is not writable.</exception>
        /// <remarks>A failed copy leaves no partial backup; the source is only read.</remarks>
        public static string Create(string file, DateTime? now = null, int keep = Keep)
        {
            if (string.IsNullOrEmpty(file))
                throw new ArgumentException("No file to back up.", "file");
            if (!File.Exists(file))
                throw new FileNotFoundException("The file to back up does not exist.", file);
            string stamp = (now ?? DateTime.Now)
                .ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string created = null;
            // Open the source first: a locked or unreadable source fails here, before any
            // backup file exists.
            using (FileStream src = new FileStream(file, FileMode.Open, FileAccess.Read,
                                                   FileShare.Read))
            {
                // Start after the highest counter already used in this second, so a pruned low
                // counter is never reused out of order (it would be pruned first, wrongly).
                for (int n = HighestCounter(file, stamp) + 1; n < 1000 && created == null; n++)
                {
                    string backup = file + "." + stamp + (n == 1 ? "" : "-" + n) + ".backup";
                    if (File.Exists(backup) || Directory.Exists(backup)) continue;
                    FileStream dst;
                    try
                    {
                        dst = new FileStream(backup, FileMode.CreateNew, FileAccess.Write,
                                             FileShare.None);
                    }
                    catch (IOException)
                    {
                        // The name was taken between the check and the create: try the next
                        // one. Any other cause (long path, full disk) is fatal.
                        if (File.Exists(backup)) continue;
                        throw;
                    }
                    try
                    {
                        using (dst) { src.Position = 0; src.CopyTo(dst); }
                        created = backup;
                    }
                    catch
                    {
                        TryDelete(backup);   // never leave a partial backup behind
                        throw;
                    }
                }
            }
            if (created == null)
                throw new IOException("Could not find a free backup name for "
                                      + Path.GetFileName(file) + ".");
            Prune(file, keep);
            return created;
        }

        /// <summary>
        /// Finds the highest counter (1 stands for the plain name) among existing backups of
        /// <paramref name="file"/> made in the given second.
        /// </summary>
        /// <returns>The highest counter, or 0 when there is none.</returns>
        static int HighestCounter(string file, string stamp)
        {
            int best = 0;
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(file));
                string name = Path.GetFileName(file);
                Regex re = new Regex("^" + Regex.Escape(name) + StampPattern,
                                     RegexOptions.IgnoreCase);
                foreach (string p in Directory.GetFiles(dir, name + ".*.backup"))
                {
                    Match m = re.Match(Path.GetFileName(p));
                    if (!m.Success || m.Groups[1].Value != stamp) continue;
                    int c = m.Groups[2].Success
                        ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                    if (c > best) best = c;
                }
            }
            catch (Exception) { }   // a failure here only means the plain name is tried first
            return best;
        }

        /// <summary>
        /// Deletes all but the newest <paramref name="keep"/> backups of <paramref name="file"/>.
        /// Only files named exactly like this class creates them are touched. Never throws:
        /// failures are only logged.
        /// </summary>
        /// <param name="file">The world file whose backups are pruned.</param>
        /// <param name="keep">How many of the newest backups to keep.</param>
        public static void Prune(string file, int keep = Keep)
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(file));
                if (dir == null || !Directory.Exists(dir)) return;
                string name = Path.GetFileName(file);
                Regex re = new Regex("^" + Regex.Escape(name) + StampPattern,
                                     RegexOptions.IgnoreCase);
                List<Entry> mine = new List<Entry>();
                foreach (string p in Directory.GetFiles(dir, name + ".*.backup"))
                {
                    Match m = re.Match(Path.GetFileName(p));
                    if (!m.Success) continue;
                    int n = m.Groups[2].Success
                        ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                    mine.Add(new Entry { Path = p, Stamp = m.Groups[1].Value, Counter = n });
                }
                // Newest first; the counter is compared as a number ("-10" is newer than "-9").
                mine.Sort(delegate (Entry a, Entry b)
                {
                    int c = string.CompareOrdinal(b.Stamp, a.Stamp);
                    return c != 0 ? c : b.Counter.CompareTo(a.Counter);
                });
                for (int i = Math.Max(0, keep); i < mine.Count; i++)
                {
                    try { File.Delete(mine[i].Path); }
                    catch (Exception ex)
                    {
                        Logger.Write("WARN", "Could not delete old backup "
                            + Path.GetFileName(mine[i].Path), ex);
                    }
                }
            }
            catch (Exception ex) { Logger.Write("WARN", "Could not prune old backups", ex); }
        }

        /// <summary>Deletes a file, ignoring any failure.</summary>
        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
