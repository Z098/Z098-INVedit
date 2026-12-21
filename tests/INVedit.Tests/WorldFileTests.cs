using System;
using System.IO;
using INVedit.Formats;
using INVedit.Saves;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>A private temp folder for synthetic save files, removed after each test.
    /// </summary>
    public abstract class SaveFolderTest : IDisposable
    {
        /// <summary>The folder, which stands for a world folder.</summary>
        protected string Folder { get; } = Path.Combine(
            Path.GetTempPath(), "invedit-save-" + Guid.NewGuid().ToString("N"));

        /// <summary>Creates the folder.</summary>
        protected SaveFolderTest()
        {
            Directory.CreateDirectory(Folder);
        }

        /// <summary>Removes the folder.</summary>
        public void Dispose()
        {
            try { Directory.Delete(Folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>A path in the folder, creating its parent folder.</summary>
        protected string At(string name)
        {
            string path = Path.Combine(Folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return path;
        }

        /// <summary>Writes a tree to a file in the folder.</summary>
        /// <returns>The path.</returns>
        protected string Put(string name, NbtTag root, string rootName = "",
            NbtCompression compression = NbtCompression.GZip)
        {
            string path = At(name);
            new NbtDocument(root, rootName, compression).Save(path);
            return path;
        }
    }

    /// <summary>Opening files: what is editable, refused or needs a player file.</summary>
    [Collection("GlobalState")]
    public class WorldFileTests : SaveFolderTest
    {
        /// <summary>A level.dat with its player removed.</summary>
        static NbtTag Playerless(FormatEra era)
        {
            NbtTag data = NbtTag.CreateCompound();
            if (era != FormatEra.A)
                data.Add("BorderSize", 60000000.0);
            int? version = NbtSamples.DataVersionOf(era);
            if (version.HasValue)
                data.Add("DataVersion", version.Value);
            return NbtTag.CreateCompound("Data", data);
        }

        [Theory]
        [InlineData(FormatEra.A)]
        [InlineData(FormatEra.B)]
        public void Level_IsOpenedAtItsPlayer(FormatEra era)
        {
            WorldFile file = WorldFile.Open(Put("level.dat", NbtSamples.Level(era)));

            Assert.Equal(OpenStatus.Opened, file.Status);
            Assert.Equal(era, file.Era);
            Assert.Equal(NbtFileKind.LevelDat, file.Kind);
            Assert.True(file.Player.Contains("Inventory"));
        }

        [Theory]
        [InlineData(FormatEra.C)]
        [InlineData(FormatEra.D)]
        public void NewerEra_IsRefused(FormatEra era)
        {
            WorldFile file = WorldFile.Open(Put("level.dat", NbtSamples.Level(era)));

            Assert.Equal(OpenStatus.Refused, file.Status);
            Assert.Null(file.Player);
        }

        [Theory]
        [InlineData(5142)]
        [InlineData(1400)]
        public void TooNewAndUnknown_AreRefused(int version)
        {
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["DataVersion"] = NbtTag.Create(version);

            Assert.Equal(OpenStatus.Refused, WorldFile.Open(Put("p.dat", player)).Status);
        }

        [Fact]
        public void MismatchedDataVersions_AreRefused()
        {
            NbtTag level = NbtSamples.Level(FormatEra.B);
            level["Data"]["Player"]["DataVersion"] = NbtTag.Create(1139);

            Assert.Equal(OpenStatus.Refused, WorldFile.Open(Put("level.dat", level)).Status);
        }

        [Fact]
        public void FileWithoutInventory_IsRefused()
        {
            NbtTag root = NbtTag.CreateCompound(EraDetector.InvMarkerKey, "A");

            Assert.Equal(OpenStatus.Refused, WorldFile.Open(Put("x.inv", root)).Status);
        }

        [Fact]
        public void EmptyInvWithoutMarker_OpensWithNoEra()
        {
            WorldFile file = WorldFile.Open(Put("x.inv", NbtSamples.Inv(null)));

            Assert.Equal(OpenStatus.Opened, file.Status);
            Assert.Equal(FormatEra.Unknown, file.Era);
        }

        [Theory]
        [InlineData(FormatEra.A)]
        [InlineData(FormatEra.B)]
        public void PlayerlessLevel_ListsThePlayerFiles(FormatEra era)
        {
            // A 1.7 level.dat like this shows no sign of its era at all.
            string level = Put("level.dat", Playerless(era));
            string one = Put(@"playerdata\one.dat", NbtSamples.Player(era));
            string two = Put(@"players\two.dat", NbtSamples.Player(era));
            Put(@"playerdata\old.dat_old", NbtSamples.Player(era));

            WorldFile file = WorldFile.Open(level);

            Assert.Equal(OpenStatus.NeedsPlayer, file.Status);
            Assert.Null(file.Player);
            Assert.Equal(new[] { one, two }, file.PlayerFiles);
            Assert.Equal(era, WorldFile.Open(one).Era);
        }

        [Fact]
        public void PlayerlessLevel_WithoutPlayerFiles_IsRefused()
        {
            string level = Put("level.dat", Playerless(FormatEra.B));

            Assert.Equal(OpenStatus.Refused, WorldFile.Open(level).Status);
        }

        [Fact]
        public void NewestLevel_IsRefusedAndPointsToPlayersData()
        {
            string level = Put("level.dat", NbtSamples.Level(FormatEra.E));
            Put(@"players\data\one.dat", NbtSamples.Player(FormatEra.E));

            WorldFile file = WorldFile.Open(level);

            Assert.Equal(OpenStatus.Refused, file.Status);
            Assert.Contains("players/data", file.Message);
        }
    }
}
