using System;
using System.IO;
using INVedit.Formats;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;
using Xunit.Abstractions;

namespace INVedit.Tests
{
    /// <summary>Format era detection: DataVersion bands, id types, key signals and markers.
    /// </summary>
    public class EraDetectorTests
    {
        readonly ITestOutputHelper output;

        /// <summary>Keeps the test output for the skip notice.</summary>
        /// <param name="output">Supplied by xUnit.</param>
        public EraDetectorTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Runs detection on a tree.</summary>
        static EraResult Detect(NbtTag root, NbtFileKind kind)
        {
            return EraDetector.Detect(new NbtDocument(root), kind);
        }

        /// <summary>A player compound holding only the given item list.</summary>
        static NbtTag Bare(params NbtTag[] items)
        {
            return NbtTag.CreateCompound("Inventory", NbtSamples.ItemList(items));
        }

        /// <summary>An item with the given id value; a namespaced one also gets the Short
        /// Damage that 1.8 to 1.12 writes.</summary>
        static NbtTag WithId(object id)
        {
            NbtTag item = NbtTag.CreateCompound("id", id);
            string text = id as string;
            if (text != null && text.Contains(":"))
                item.Add("Damage", (short)0);
            return item;
        }

        /// <summary>The DataVersion bands, at each edge.</summary>
        [Theory]
        [InlineData(99, EraStatus.RefusedUnknown, FormatEra.Unknown)]
        [InlineData(100, EraStatus.Editable, FormatEra.B)]
        [InlineData(1343, EraStatus.Editable, FormatEra.B)]
        [InlineData(1344, EraStatus.RefusedUnknown, FormatEra.Unknown)]
        [InlineData(1518, EraStatus.RefusedUnknown, FormatEra.Unknown)]
        [InlineData(1519, EraStatus.RefusedEra, FormatEra.C)]
        [InlineData(3836, EraStatus.RefusedEra, FormatEra.C)]
        [InlineData(3837, EraStatus.RefusedEra, FormatEra.D)]
        [InlineData(4324, EraStatus.RefusedEra, FormatEra.D)]
        [InlineData(4325, EraStatus.RefusedEra, FormatEra.E)]
        [InlineData(5141, EraStatus.RefusedEra, FormatEra.E)]
        [InlineData(5142, EraStatus.RefusedTooNew, FormatEra.Unknown)]
        public void DataVersion_Bands(int version, EraStatus status, FormatEra era)
        {
            NbtTag player = NbtTag.CreateCompound("DataVersion", version);
            EraResult result = Detect(player, NbtFileKind.PlayerDat);
            Assert.Equal(status, result.Status);
            Assert.Equal(era, result.Era);
            Assert.Equal(version, result.DataVersion);
            Assert.Equal(status == EraStatus.Editable, result.IsEditable);
        }

        /// <summary>Without DataVersion, the same bare player is decided by its items.</summary>
        [Fact]
        public void NoDataVersion_NumericIds_IsA()
        {
            EraResult result = Detect(Bare(WithId((short)1)), NbtFileKind.PlayerDat);
            Assert.Equal(FormatEra.A, result.Era);
            Assert.True(result.IsEditable);
            Assert.Null(result.DataVersion);
        }

        /// <summary>Namespaced ids without DataVersion are 1.8.</summary>
        [Fact]
        public void NoDataVersion_NamespacedIds_IsB()
        {
            EraResult result = Detect(Bare(WithId("minecraft:stone")), NbtFileKind.PlayerDat);
            Assert.Equal(FormatEra.B, result.Era);
            Assert.True(result.IsEditable);
        }

        /// <summary>Each synthetic sample is classified, as a level.dat and as a player file.
        /// </summary>
        [Theory]
        [InlineData(FormatEra.A, EraStatus.Editable)]
        [InlineData(FormatEra.B, EraStatus.Editable)]
        [InlineData(FormatEra.C, EraStatus.RefusedEra)]
        [InlineData(FormatEra.D, EraStatus.RefusedEra)]
        [InlineData(FormatEra.E, EraStatus.RefusedEra)]
        public void Samples_AreClassified(FormatEra era, EraStatus status)
        {
            EraResult level = Detect(NbtSamples.Level(era), NbtFileKind.LevelDat);
            EraResult player = Detect(NbtSamples.Player(era), NbtFileKind.PlayerDat);
            foreach (EraResult result in new[] { level, player })
            {
                Assert.Equal(era, result.Era);
                Assert.Equal(status, result.Status);
            }
        }

        /// <summary>The level and player DataVersion must agree.</summary>
        [Fact]
        public void LevelAndPlayerDataVersion_Differ_IsMismatched()
        {
            NbtTag level = NbtSamples.Level(FormatEra.B);
            level["Data"]["Player"]["DataVersion"].Value = 1139;
            EraResult result = Detect(level, NbtFileKind.LevelDat);
            Assert.Equal(EraStatus.RefusedMismatched, result.Status);
            Assert.False(result.IsEditable);
        }

        /// <summary>A DataVersion that is not a number is refused, not ignored.</summary>
        [Fact]
        public void DataVersion_AsText_IsUnknown()
        {
            NbtTag player = NbtTag.CreateCompound("DataVersion", "1343");
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(player, NbtFileKind.PlayerDat).Status);
        }

        /// <summary>Numeric and text ids in one file, also split over the two lists.</summary>
        [Fact]
        public void MixedIdTypes_AreMismatched()
        {
            NbtTag one = Bare(WithId((short)1), WithId("minecraft:stone"));
            Assert.Equal(EraStatus.RefusedMismatched,
                Detect(one, NbtFileKind.PlayerDat).Status);

            NbtTag two = Bare(WithId((short)1));
            two.Add("EnderItems", NbtSamples.ItemList(WithId("minecraft:stone")));
            Assert.Equal(EraStatus.RefusedMismatched,
                Detect(two, NbtFileKind.PlayerDat).Status);
        }

        /// <summary>Digit-only text ids (the 1.1.0 bug) neither decide nor contradict.
        /// </summary>
        [Fact]
        public void DigitOnlyIds_GiveNoEvidence()
        {
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(Bare(WithId("276")), NbtFileKind.PlayerDat).Status);
            Assert.Equal(FormatEra.A,
                Detect(Bare(WithId("276"), WithId((short)1)), NbtFileKind.PlayerDat).Era);
            Assert.Equal(FormatEra.B,
                Detect(Bare(WithId("276"), WithId("minecraft:stone")),
                    NbtFileKind.PlayerDat).Era);

            NbtTag keyed = Bare(WithId("276"));
            keyed.Add("AttackTime", (short)0);
            Assert.Equal(FormatEra.A, Detect(keyed, NbtFileKind.PlayerDat).Era);
        }

        /// <summary>A markerless .inv holding only digit ids is 1.7.</summary>
        [Fact]
        public void Inv_OnlyDigitIds_IsA()
        {
            NbtTag inv = NbtSamples.Inv(null, WithId("276"), WithId("1"));
            EraResult result = Detect(inv, NbtFileKind.Inv);
            Assert.Equal(FormatEra.A, result.Era);
            Assert.True(result.IsEditable);
            Assert.Null(result.DataVersion);

            NbtTag ender = NbtSamples.Inv(null);
            ender.Add("EnderItems", NbtSamples.ItemList(WithId("276")));
            Assert.Equal(FormatEra.A, Detect(ender, NbtFileKind.Inv).Era);
        }

        /// <summary>The digit rule leaves markers, DataVersion and newer shapes in charge.
        /// </summary>
        [Fact]
        public void Inv_DigitIds_DoNotOverrideOtherEvidence()
        {
            Assert.Equal(FormatEra.B,
                Detect(NbtSamples.Inv("B", WithId("276")), NbtFileKind.Inv).Era);

            NbtTag versioned = NbtSamples.Inv(null, WithId("276"));
            versioned.Add("DataVersion", 1343);
            Assert.Equal(FormatEra.B, Detect(versioned, NbtFileKind.Inv).Era);

            NbtTag item = WithId("276");
            item.Add("count", 1);
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(NbtSamples.Inv(null, item), NbtFileKind.Inv).Status);
        }

        /// <summary>Digit text that Item.FixStringId cannot convert is refused.</summary>
        [Theory]
        [InlineData("99999999")]
        [InlineData("32768")]
        [InlineData("-5")]
        public void DigitIds_OutOfShortRange_AreUnknown(string id)
        {
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(NbtSamples.Inv(null, WithId(id)), NbtFileKind.Inv).Status);
        }

        /// <summary>Item keys of 1.20.5 and later are refused, with or without DataVersion.
        /// </summary>
        [Theory]
        [InlineData("count")]
        [InlineData("components")]
        public void NewerItemKeys_AreUnknown(string key)
        {
            NbtTag item = WithId("minecraft:stone");
            item.Add(key, 1);
            NbtTag inv = NbtSamples.Inv(null, item);
            Assert.Equal(EraStatus.RefusedUnknown, Detect(inv, NbtFileKind.Inv).Status);
            inv.Add("DataVersion", 1343);
            Assert.Equal(EraStatus.RefusedUnknown, Detect(inv, NbtFileKind.Inv).Status);
        }

        /// <summary>Without DataVersion a text id needs a Short Damage (1.13 items have none).
        /// </summary>
        [Fact]
        public void NamedItem_WithoutShortDamage_IsUnknown()
        {
            NbtTag none = NbtTag.CreateCompound("id", "minecraft:stone");
            NbtTag wrong = NbtTag.CreateCompound("id", "minecraft:stone", "Damage", 0);
            foreach (NbtTag item in new[] { none, wrong })
                Assert.Equal(EraStatus.RefusedUnknown,
                    Detect(NbtSamples.Inv(null, item), NbtFileKind.Inv).Status);
        }

        /// <summary>Ids that contradict the 1.7 or 1.8 keys are refused.</summary>
        [Theory]
        [InlineData((short)1, "XpSeed")]
        [InlineData((short)1, "HurtByTimestamp")]
        [InlineData("minecraft:stone", "AttackTime")]
        public void IdsAgainstPlayerKeys_AreMismatched(object id, string key)
        {
            NbtTag player = Bare(WithId(id));
            player.Add(key, 0);
            Assert.Equal(EraStatus.RefusedMismatched,
                Detect(player, NbtFileKind.PlayerDat).Status);
        }

        /// <summary>Numeric ids in a level.dat with world border keys are refused.</summary>
        [Fact]
        public void NumericIds_WithBorderKeys_AreMismatched()
        {
            NbtTag data = NbtTag.CreateCompound(
                "BorderSize", 1.0, "Player", Bare(WithId((short)1)));
            NbtTag level = NbtTag.CreateCompound("Data", data);
            Assert.Equal(EraStatus.RefusedMismatched,
                Detect(level, NbtFileKind.LevelDat).Status);
        }

        /// <summary>A B DataVersion does not excuse items that B cannot hold.</summary>
        [Theory]
        [InlineData((short)1, EraStatus.RefusedMismatched)]
        [InlineData(1, EraStatus.RefusedUnknown)]
        [InlineData("stone", EraStatus.RefusedUnknown)]
        [InlineData("99999999", EraStatus.RefusedUnknown)]
        [InlineData("276", EraStatus.Editable)]
        public void DataVersionB_ChecksItems(object id, EraStatus status)
        {
            NbtTag player = Bare(WithId(id));
            player.Add("DataVersion", 1343);
            EraResult result = Detect(player, NbtFileKind.PlayerDat);
            Assert.Equal(status, result.Status);
            Assert.Equal(1343, result.DataVersion);
        }

        /// <summary>Malformed lists and items are refused, with or without DataVersion.
        /// </summary>
        [Theory]
        [InlineData("Inventory")]
        [InlineData("EnderItems")]
        public void MalformedItemLists_AreUnknown(string key)
        {
            NbtTag[] bad =
            {
                NbtTag.Create("x"),
                NbtTag.CreateList(NbtTagType.Int, 1),
                NbtSamples.ItemList(NbtTag.CreateCompound("Count", (byte)1))
            };
            foreach (NbtTag value in bad)
            {
                NbtTag player = NbtTag.CreateCompound("AttackTime", (short)0);
                player.Add(key, value);
                Assert.Equal(EraStatus.RefusedUnknown,
                    Detect(player, NbtFileKind.PlayerDat).Status);
                player.Add("DataVersion", 1343);
                Assert.Equal(EraStatus.RefusedUnknown,
                    Detect(player, NbtFileKind.PlayerDat).Status);
            }
        }

        /// <summary>Data and Data.Player of the wrong type are refused.</summary>
        [Fact]
        public void Level_WrongCompoundTypes_AreUnknown()
        {
            NbtTag noData = NbtTag.CreateCompound("Data", 1);
            NbtTag noPlayer = NbtTag.CreateCompound(
                "Data", NbtTag.CreateCompound("Player", 1, "DataVersion", 1343));
            foreach (NbtTag level in new[] { noData, noPlayer })
                Assert.Equal(EraStatus.RefusedUnknown,
                    Detect(level, NbtFileKind.LevelDat).Status);
        }

        /// <summary>A level.dat without a player is still classified by its DataVersion.
        /// </summary>
        [Fact]
        public void Level_DataVersion_WithoutPlayer()
        {
            NbtTag level = NbtTag.CreateCompound(
                "Data", NbtTag.CreateCompound("DataVersion", 1343));
            EraResult result = Detect(level, NbtFileKind.LevelDat);
            Assert.Equal(FormatEra.B, result.Era);
            Assert.True(result.IsEditable);
        }

        /// <summary>A marker that is not a String is refused.</summary>
        [Fact]
        public void Inv_MarkerNotText_IsUnknown()
        {
            NbtTag inv = NbtSamples.Inv(null);
            inv.Add(EraDetector.InvMarkerKey, 1);
            Assert.Equal(EraStatus.RefusedUnknown, Detect(inv, NbtFileKind.Inv).Status);
        }

        /// <summary>A .inv marker must agree with a .inv DataVersion.</summary>
        [Theory]
        [InlineData("A", EraStatus.RefusedMismatched)]
        [InlineData("B", EraStatus.Editable)]
        [InlineData("C", EraStatus.RefusedMismatched)]
        [InlineData("Z", EraStatus.RefusedUnknown)]
        public void Inv_MarkerAgainstDataVersion(string marker, EraStatus status)
        {
            NbtTag inv = NbtSamples.Inv(marker);
            inv.Add("DataVersion", 1343);
            Assert.Equal(status, Detect(inv, NbtFileKind.Inv).Status);
        }

        /// <summary>Ids of a type or form that no editable era writes are refused.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData("stone")]
        [InlineData("")]
        public void StrangeIds_AreUnknown(object id)
        {
            NbtTag player = Bare(WithId(id));
            player.Add("AttackTime", (short)0);
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(player, NbtFileKind.PlayerDat).Status);
        }

        /// <summary>An Inventory that is not a list of compounds is refused.</summary>
        [Fact]
        public void MalformedInventory_IsUnknown()
        {
            NbtTag player = NbtTag.CreateCompound("Inventory", 1, "AttackTime", (short)0);
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(player, NbtFileKind.PlayerDat).Status);
        }

        /// <summary>With empty inventories each player key decides on its own.</summary>
        [Theory]
        [InlineData("XpSeed", FormatEra.B)]
        [InlineData("HurtByTimestamp", FormatEra.B)]
        [InlineData("AttackTime", FormatEra.A)]
        public void EmptyInventory_PlayerKey_Decides(string key, FormatEra era)
        {
            NbtTag player = Bare();
            player.Add(key, 0);
            EraResult result = Detect(player, NbtFileKind.PlayerDat);
            Assert.Equal(era, result.Era);
            Assert.True(result.IsEditable);
        }

        /// <summary>The world border keys of level.dat mean 1.8, with or without a player.
        /// </summary>
        [Fact]
        public void BorderKeys_AreB()
        {
            NbtTag data = NbtTag.CreateCompound("BorderSize", 1.0);
            NbtTag level = NbtTag.CreateCompound("Data", data);
            Assert.Equal(FormatEra.B, Detect(level, NbtFileKind.LevelDat).Era);
        }

        /// <summary>Contradicting keys, or none at all, are refused.</summary>
        [Fact]
        public void EmptyInventory_ConflictingOrNoSignals_IsRefused()
        {
            NbtTag both = Bare();
            both.Add("AttackTime", (short)0);
            both.Add("XpSeed", 0);
            Assert.Equal(EraStatus.RefusedMismatched,
                Detect(both, NbtFileKind.PlayerDat).Status);
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(Bare(), NbtFileKind.PlayerDat).Status);
            NbtTag level = NbtTag.CreateCompound("Data", NbtTag.CreateCompound());
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(level, NbtFileKind.LevelDat).Status);
            Assert.Equal(EraStatus.RefusedUnknown,
                Detect(NbtTag.CreateCompound(), NbtFileKind.LevelDat).Status);
        }

        /// <summary>An empty .inv without a marker is undetermined, not refused.</summary>
        [Fact]
        public void EmptyInv_IsUndetermined()
        {
            EraResult result = Detect(NbtSamples.Inv(null), NbtFileKind.Inv);
            Assert.Equal(EraStatus.Undetermined, result.Status);
            Assert.Equal(FormatEra.Unknown, result.Era);
            Assert.False(result.IsEditable);
        }

        /// <summary>A .inv without a marker is decided by its ids.</summary>
        [Fact]
        public void Inv_WithoutMarker_UsesIds()
        {
            NbtTag a = NbtSamples.Inv(null, NbtSamples.Item(FormatEra.A));
            NbtTag b = NbtSamples.Inv(null, NbtSamples.Item(FormatEra.B));
            Assert.Equal(FormatEra.A, Detect(a, NbtFileKind.Inv).Era);
            Assert.Equal(FormatEra.B, Detect(b, NbtFileKind.Inv).Era);
        }

        /// <summary>The marker decides an empty .inv.</summary>
        [Theory]
        [InlineData("A", FormatEra.A, EraStatus.Editable)]
        [InlineData("B", FormatEra.B, EraStatus.Editable)]
        [InlineData("C", FormatEra.C, EraStatus.RefusedEra)]
        [InlineData("Z", FormatEra.Unknown, EraStatus.RefusedUnknown)]
        public void Inv_Marker_Decides(string marker, FormatEra era, EraStatus status)
        {
            EraResult result = Detect(NbtSamples.Inv(marker), NbtFileKind.Inv);
            Assert.Equal(era, result.Era);
            Assert.Equal(status, result.Status);
        }

        /// <summary>A marker that the ids contradict is refused.</summary>
        [Theory]
        [InlineData("A", FormatEra.B)]
        [InlineData("B", FormatEra.A)]
        public void Inv_MarkerAgainstIds_IsMismatched(string marker, FormatEra itemEra)
        {
            NbtTag inv = NbtSamples.Inv(marker, NbtSamples.Item(itemEra));
            Assert.Equal(EraStatus.RefusedMismatched, Detect(inv, NbtFileKind.Inv).Status);
        }

        /// <summary>The marker means nothing outside .inv files.</summary>
        [Fact]
        public void Marker_IsIgnoredInDatFiles()
        {
            NbtTag player = NbtSamples.Inv("B", NbtSamples.Item(FormatEra.A));
            Assert.Equal(FormatEra.A, Detect(player, NbtFileKind.PlayerDat).Era);
        }

        /// <summary>
        /// The real worlds, when present: level.dat and the player file of each. Messages name
        /// only the world folder, never the player file, whose name is a UUID.
        /// </summary>
        [Theory]
        [InlineData("1_7_10", FormatEra.A, null)]
        [InlineData("1_8_9", FormatEra.B, null)]
        [InlineData("1_12_2", FormatEra.B, 1343)]
        [InlineData("1_20_4", FormatEra.C, 3700)]
        [InlineData("1_21_4", FormatEra.D, 4189)]
        [InlineData("26_4_1", FormatEra.E, 5141)]
        public void PrivateFixtures_HaveTheExpectedEra(string world, FormatEra era, int? version)
        {
            string root = FixtureScanner.PrivateWorldsDir();
            string folder = root == null ? null : Path.Combine(root, world);
            if (folder == null || !Directory.Exists(folder))
            {
                output.WriteLine("NOTICE: private fixtures for " + world
                    + " not found; this real-world test was skipped.");
                return;
            }

            int players = 0;
            foreach (string file in FixtureScanner.WorldDatFiles(folder))
            {
                bool isLevel = string.Equals(Path.GetFileName(file), "level.dat",
                    StringComparison.OrdinalIgnoreCase);
                if (!isLevel)
                    players++;
                NbtFileKind kind = isLevel ? NbtFileKind.LevelDat : NbtFileKind.PlayerDat;
                EraResult result = EraDetector.Detect(NbtDocument.Load(file), kind);

                string label = world + " " + kind + ": " + result.Status + " " + result.Era
                    + " (" + result.Reason + ")";
                Assert.True(result.Era == era, label);
                Assert.True(result.IsEditable == DataVersionPolicy.IsEditable(era), label);
                Assert.True(result.DataVersion == version, label);
            }
            Assert.True(File.Exists(Path.Combine(folder, "level.dat")), world + ": level.dat");
            Assert.True(players > 0, world + ": no player file");
        }
    }
}
