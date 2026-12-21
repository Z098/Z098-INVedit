using System;
using System.IO;
using System.Linq;
using INVedit.Formats;
using INVedit.Model;
using INVedit.Saves;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>Saving: the target changes completely or not at all.</summary>
    [Collection("GlobalState")]
    public class SafeWriterTests : SaveFolderTest
    {
        /// <summary>The first main slot.</summary>
        static readonly SlotKey First = SlotKey.All.First();

        /// <summary>The offhand slot.</summary>
        static readonly SlotKey Offhand =
            SlotKey.All.First(k => k.Group == SlotGroup.Offhand);

        /// <summary>Opens a level.dat of an era and changes its first stack's count.</summary>
        WorldFile Edited(FormatEra era, out PlayerInventory items)
        {
            WorldFile file = WorldFile.Open(Put("level.dat", NbtSamples.Level(era)));
            items = PlayerInventory.Load(file.Player);
            items[First].Count = 5;
            return file;
        }

        /// <summary>Asserts that a save stopped and left the target and folder alone.
        /// </summary>
        void AssertUntouched(SaveResult result, SaveStatus status, string target,
            byte[] before)
        {
            Assert.Equal(status, result.Status);
            Assert.NotNull(result.Message);
            Assert.Null(result.File);
            Assert.Equal(before, File.ReadAllBytes(target));
            Assert.Empty(Directory.GetFiles(Folder, "*" + SafeWriter.TempSuffix,
                SearchOption.AllDirectories));
        }

        /// <summary>The count of the first stack in a saved level.dat.</summary>
        static int SavedCount(string path)
        {
            return PlayerInventory.Load(WorldFile.Open(path).Player)[First].Count;
        }

        [Theory]
        [InlineData(FormatEra.A)]
        [InlineData(FormatEra.B)]
        public void Save_BacksUpThenReplaces(FormatEra era)
        {
            PlayerInventory items;
            WorldFile file = Edited(era, out items);
            byte[] before = File.ReadAllBytes(file.Path);
            int backups = -1;
            var writer = new SafeWriter
            {
                BeforeReplace = t => backups = Directory.GetFiles(Folder, "*.backup").Length
            };

            SaveResult result = writer.Save(file.Path, items, era, file);

            Assert.Equal(SaveStatus.Saved, result.Status);
            Assert.Equal(1, backups);
            Assert.Equal(before, File.ReadAllBytes(result.BackupPath));
            Assert.Equal(5, SavedCount(file.Path));
            Assert.Empty(Directory.GetFiles(Folder, "*" + SafeWriter.TempSuffix));
        }

        [Fact]
        public void SecondSave_UsesTheNewBaseline()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.B, out items);
            var writer = new SafeWriter();

            SaveResult first = writer.Save(file.Path, items, FormatEra.B, file);
            items.Accept(first.File.Player);
            items[First].Count = 7;
            SaveResult second = writer.Save(file.Path, items, FormatEra.B, first.File);

            Assert.Equal(SaveStatus.Saved, second.Status);
            Assert.Equal(7, SavedCount(file.Path));
        }

        [Fact]
        public void RootNameAndCompression_AreKept()
        {
            string path = Put("p.dat", NbtSamples.Player(FormatEra.B), "Root",
                NbtCompression.ZLib);
            WorldFile file = WorldFile.Open(path);
            PlayerInventory items = PlayerInventory.Load(file.Player);
            items[First].Count = 5;

            new SafeWriter().Save(path, items, FormatEra.B, file);

            NbtDocument saved = NbtDocument.Load(path);
            Assert.Equal("Root", saved.RootName);
            Assert.Equal(NbtCompression.ZLib, saved.Compression);
        }

        [Fact]
        public void LockedWorld_IsRefused()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.B, out items);
            byte[] before = File.ReadAllBytes(file.Path);
            File.WriteAllText(At("session.lock"), "x");

            using (new FileStream(At("session.lock"), FileMode.Open, FileAccess.ReadWrite,
                FileShare.ReadWrite))
            {
                SaveResult result = new SafeWriter().Save(
                    file.Path, items, FormatEra.B, file);
                AssertUntouched(result, SaveStatus.RefusedLocked, file.Path, before);
            }
            Assert.Empty(Directory.GetFiles(Folder, "*.backup"));
        }

        [Fact]
        public void ChangedSinceOpening_IsRefused()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.B, out items);
            Put("level.dat", NbtSamples.Level(FormatEra.B, true));
            byte[] before = File.ReadAllBytes(file.Path);

            SaveResult result = new SafeWriter().Save(file.Path, items, FormatEra.B, file);

            AssertUntouched(result, SaveStatus.RefusedChanged, file.Path, before);
        }

        [Fact]
        public void ChangedDuringTheSave_IsRefused()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.B, out items);
            byte[] other = { 1, 2, 3 };
            var writer = new SafeWriter { BeforeReplace = t => File.WriteAllBytes(t, other) };

            SaveResult result = writer.Save(file.Path, items, FormatEra.B, file);

            AssertUntouched(result, SaveStatus.RefusedChanged, file.Path, other);
        }

        [Fact]
        public void VerifyFailure_LeavesTheOriginalAndNoTempFile()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.A, out items);
            byte[] before = File.ReadAllBytes(file.Path);
            var writer = new SafeWriter
            {
                TempWritten = temp => File.WriteAllBytes(temp, new byte[] { 0 })
            };

            SaveResult result = writer.Save(file.Path, items, FormatEra.A, file);

            AssertUntouched(result, SaveStatus.Failed, file.Path, before);
            Assert.Contains(result.BackupPath, result.Message);
        }

        [Fact]
        public void ReplaceFailure_LeavesTheOriginalAndNoTempFile()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.A, out items);
            byte[] before = File.ReadAllBytes(file.Path);
            FileStream held = null;
            // Without delete sharing the target can be read but not replaced.
            var writer = new SafeWriter
            {
                BeforeReplace = t => held = new FileStream(
                    t, FileMode.Open, FileAccess.Read, FileShare.Read)
            };
            SaveResult result;
            try { result = writer.Save(file.Path, items, FormatEra.A, file); }
            finally { held?.Dispose(); }

            AssertUntouched(result, SaveStatus.Failed, file.Path, before);
        }

        [Theory]
        [InlineData(FormatEra.A)]
        [InlineData(FormatEra.C)]
        [InlineData(FormatEra.D)]
        [InlineData(FormatEra.E)]
        public void TargetOfAnotherEra_IsNotWritten(FormatEra targetEra)
        {
            PlayerInventory items;
            Edited(FormatEra.B, out items);
            string target = Put(@"other\level.dat", NbtSamples.Level(targetEra));
            byte[] before = File.ReadAllBytes(target);

            SaveResult result = new SafeWriter().Save(target, items, FormatEra.B);

            Assert.NotEqual(SaveStatus.Saved, result.Status);
            AssertUntouched(result, result.Status, target, before);
        }

        [Theory]
        [InlineData(5142, 5142)]
        [InlineData(1400, 1400)]
        [InlineData(1343, 1139)]
        public void TooNewUnknownAndMismatchedTargets_AreRefused(int data, int player)
        {
            PlayerInventory items;
            Edited(FormatEra.B, out items);
            NbtTag level = NbtSamples.Level(FormatEra.B);
            level["Data"]["DataVersion"] = NbtTag.Create(data);
            level["Data"]["Player"]["DataVersion"] = NbtTag.Create(player);
            string target = Put(@"other\level.dat", level);
            byte[] before = File.ReadAllBytes(target);

            SaveResult result = new SafeWriter().Save(target, items, FormatEra.B);

            AssertUntouched(result, SaveStatus.RefusedTarget, target, before);
        }

        [Fact]
        public void ItemOfAnotherEra_IsNotWritten()
        {
            PlayerInventory items;
            WorldFile file = Edited(FormatEra.B, out items);
            byte[] before = File.ReadAllBytes(file.Path);
            items[First] = new Item("276");

            SaveResult result = new SafeWriter().Save(file.Path, items, FormatEra.B, file);

            AssertUntouched(result, SaveStatus.RefusedFormat, file.Path, before);
        }

        [Fact]
        public void Offhand_NeedsATargetWithDataVersion()
        {
            PlayerInventory items;
            Edited(FormatEra.B, out items);
            items[Offhand] = items[First];
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["DataVersion"].Remove();
            string target = Put("old.dat", player);
            byte[] before = File.ReadAllBytes(target);

            SaveResult result = new SafeWriter().Save(target, items, FormatEra.B);

            AssertUntouched(result, SaveStatus.RefusedFormat, target, before);
        }

        [Fact]
        public void Offhand_IsSavedToALevelWithDataVersionInDataOnly()
        {
            NbtTag level = NbtSamples.Level(FormatEra.B);
            level["Data"]["Player"]["DataVersion"].Remove();
            WorldFile file = WorldFile.Open(Put("level.dat", level));
            PlayerInventory items = PlayerInventory.Load(file.Player);
            items[Offhand] = items[First];

            SaveResult result = new SafeWriter().Save(file.Path, items, FormatEra.B, file);

            Assert.Equal(SaveStatus.Saved, result.Status);
            Assert.NotNull(PlayerInventory.Load(WorldFile.Open(file.Path).Player)[Offhand]);
        }

        [Fact]
        public void NewInv_GetsTheItemsAndTheEraMarker()
        {
            PlayerInventory items;
            Edited(FormatEra.B, out items);

            SaveResult result = new SafeWriter().Save(At("kit.inv"), items, FormatEra.B);

            Assert.Equal(SaveStatus.Saved, result.Status);
            Assert.Null(result.BackupPath);
            WorldFile saved = WorldFile.Open(At("kit.inv"));
            Assert.Equal(FormatEra.B, saved.Era);
            Assert.True(saved.Document.Root.Contains(EraDetector.InvMarkerKey));
            Assert.Equal(5, SavedCount(At("kit.inv")));
        }

        [Fact]
        public void MissingDat_IsNotCreated()
        {
            PlayerInventory items;
            Edited(FormatEra.A, out items);

            SaveResult result = new SafeWriter().Save(At("new.dat"), items, FormatEra.A);

            Assert.Equal(SaveStatus.RefusedTarget, result.Status);
            Assert.False(File.Exists(At("new.dat")));
        }
    }
}
