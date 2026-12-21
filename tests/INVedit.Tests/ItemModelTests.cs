using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using INVedit.Formats;
using Minecraft.NBT;
using Xunit;
using Xunit.Abstractions;

namespace INVedit.Tests
{
    /// <summary>The version-neutral item stack, the era adapters and cross-era conversion.
    /// </summary>
    [Collection("GlobalState")]
    public class ItemModelTests
    {
        /// <summary>Test output, for the skip notice.</summary>
        readonly ITestOutputHelper output;

        /// <summary>Loads the item tables.</summary>
        public ItemModelTests(ITestOutputHelper output)
        {
            this.output = output;
            TestData.Ensure();
        }

        /// <summary>The adapters of the editable versions, by a short key.</summary>
        static IEraAdapter Adapter(string key)
        {
            switch (key)
            {
                case "A": return EraAAdapter.Instance;
                case "B8": return EraBAdapter.For(null);
                case "B12": return EraBAdapter.For(1343);
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        /// <summary>A stack as the version stores it.</summary>
        static Item Stack(string era, string catalogId, short damage = 0, byte slot = 0,
            params object[] extra)
        {
            object id;
            if (era == "A") id = short.Parse(catalogId);
            else
            {
                string name;
                if (catalogId.StartsWith("minecraft:")) name = catalogId;
                else Assert.True(Data.legacyIds.TryGetName(catalogId, out name));
                id = name;
            }
            NbtTag tag = NbtTag.CreateCompound(
                "id", id, "Count", (byte)1, "Slot", slot, "Damage", damage);
            if (extra.Length > 0) tag.Add("tag", NbtTag.CreateCompound(extra));
            return new Item(tag, Adapter(era));
        }

        /// <summary>An enchantment list with the given id and level.</summary>
        static NbtTag Ench(object id, object level)
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
            list.Add((object)NbtTag.CreateCompound("id", id, "lvl", level));
            return list;
        }

        /// <summary>A page list.</summary>
        static NbtTag Pages(params string[] pages)
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.String);
            foreach (string page in pages) list.Add((object)page);
            return list;
        }

        /// <summary>Asserts that two trees are identical.</summary>
        static void AssertSame(NbtTag expected, NbtTag actual)
        {
            Assert.Null(NbtCompare.FirstDifference(expected, actual));
        }

        /// <summary>Converts and asserts success.</summary>
        static Item Convert(Item item, string era, byte slot = 0)
        {
            Item result;
            string problem;
            Assert.True(item.TryConvert(Adapter(era), slot, out result, out problem), problem);
            return result;
        }

        /// <summary>Converts, asserts a refusal that names the part, and that the source is
        /// untouched.</summary>
        static void AssertRefused(Item item, string era, string named, byte slot = 0)
        {
            NbtTag before = new Item(item.tag).tag;
            Item result;
            string problem;
            Assert.False(item.TryConvert(Adapter(era), slot, out result, out problem));
            Assert.Null(result);
            Assert.Contains(named, problem);
            AssertSame(before, item.tag);
        }

        // ---- reading and writing --------------------------------------------------------

        /// <summary>Every stack of the A and B test worlds reads, and reading changes
        /// nothing.</summary>
        [Fact]
        public void FixtureStacks_ReadCorrectly_AndStayUnchanged()
        {
            string dir = FixtureScanner.PrivateWorldsDir();
            if (dir == null)
            {
                output.WriteLine("NOTICE: private fixtures not found; test skipped.");
                return;
            }
            foreach (string file in FixtureScanner.WorldDatFiles(dir))
            {
                NbtDocument document = NbtDocument.Load(file);
                bool level = Path.GetFileName(file) == "level.dat";
                EraResult result = EraDetector.Detect(
                    document, level ? NbtFileKind.LevelDat : NbtFileKind.PlayerDat);
                if (!result.IsEditable) continue;
                NbtTag player = level ? document.Root["Data"]["Player"] : document.Root;
                IEraAdapter adapter = result.Era == FormatEra.A
                    ? (IEraAdapter)EraAAdapter.Instance
                    : EraBAdapter.For(result.DataVersion);
                foreach (string key in new[] { "Inventory", "EnderItems" })
                {
                    if (!player.Contains(key)) continue;
                    foreach (NbtTag stack in player[key])
                    {
                        var item = new Item(stack, adapter);
                        // Only items added after 1.7 (the 1.12.2 shield) have no catalog id.
                        if (item.CatalogId == null) Assert.StartsWith("minecraft:", item.ID);
                        else Assert.True(item.Known, "Unknown item " + item.ID);
                        Assert.True(item.Count > 0);
                        Assert.Equal((byte)stack["Slot"], item.Slot);
                        Assert.Equal((short)stack["Damage"], item.Damage);
                        Assert.All(item.Enchantments, e => Assert.True(e.Value > 0));
                        Assert.NotNull(item.Lore);
                        var unused = new object[]
                        {
                            item.Name, item.CustomName, item.Color, item.SkullOwner, item.Kind,
                            item.Enchanted, item.Enchantable
                        };
                        AssertSame(stack, item.tag);
                    }
                }
            }
        }

        /// <summary>Int enchantment ids and levels, as commands write them, are read.</summary>
        [Theory]
        [InlineData("A")]
        [InlineData("B12")]
        public void IntEnchantments_AreRead_AndKeepTheirType(string era)
        {
            Item item = Stack(era, "276", 0, 0, "ench", Ench(16, 3));
            Assert.Equal(new KeyValuePair<string, int>("16", 3), item.Enchantments.Single());
            EnchantLogic.SetLevel(item, Data.enchantments["16"], 5);
            Assert.Equal(NbtTagType.Int, item.tag["tag"]["ench"][0]["id"].Type);
            Assert.Equal(NbtTagType.Int, item.tag["tag"]["ench"][0]["lvl"].Type);
            Assert.Equal(5, (int)item.tag["tag"]["ench"][0]["lvl"]);
        }

        /// <summary>Setters keep tag types, unknown keys and the key order.</summary>
        [Fact]
        public void Setters_KeepTypes_UnknownKeys_AndOrder()
        {
            NbtTag source = NbtTag.CreateCompound(
                "Odd", "first", "id", (short)298, "Count", 3, "Slot", (byte)2,
                "Damage", 4, "tag", NbtTag.CreateCompound(
                    "Custom", 1L,
                    "display", NbtTag.CreateCompound("Name", "a", "color", 5, "Other", 2)));
            var item = new Item(source, EraAAdapter.Instance);
            item.Count = 7;
            item.Damage = 9;
            item.CustomName = "b";
            item.Color = 0x123456;
            item.Lore = new[] { "line" };

            NbtTag lore = NbtTag.CreateList(NbtTagType.String);
            lore.Add((object)"line");
            AssertSame(NbtTag.CreateCompound(
                "Odd", "first", "id", (short)298, "Count", 7, "Slot", (byte)2,
                "Damage", 9, "tag", NbtTag.CreateCompound(
                    "Custom", 1L,
                    "display", NbtTag.CreateCompound(
                        "Name", "b", "color", 0x123456, "Other", 2, "Lore", lore))),
                item.tag);
        }

        /// <summary>Removing the only data also removes the containers it needed.</summary>
        [Fact]
        public void ClearingData_RemovesEmptyContainers_Only()
        {
            Item item = Stack("A", "276");
            NbtTag before = item.Clone().tag;
            item.CustomName = "x";
            item.CustomName = "";
            item.Lore = new string[0];
            item.Color = null;
            item.SkullOwner = null;
            AssertSame(before, item.tag);
        }

        /// <summary>A resolved head profile reads as its name and is not replaced by the same
        /// text.</summary>
        [Fact]
        public void CompoundSkullOwner_ReadsAsName()
        {
            Item head = Stack("A", "397", 3, 0,
                "SkullOwner", NbtTag.CreateCompound("Name", "someone", "Id", "x"));
            NbtTag before = head.Clone().tag;
            Assert.Equal("someone", head.SkullOwner);
            head.SkullOwner = "someone";
            AssertSame(before, head.tag);
        }

        /// <summary>A 1.8 to 1.12 stack without Damage reads 0 and does not get the key.
        /// </summary>
        [Fact]
        public void MissingDamage_ReadsZero_AndIsNotAdded()
        {
            var item = new Item(NbtTag.CreateCompound(
                "id", "minecraft:stone", "Count", (byte)1, "Slot", (byte)0), Adapter("B12"));
            Assert.Equal(0, item.Damage);
            item.Damage = 0;
            Assert.False(item.tag.Contains("Damage"));
            item.Damage = 2;
            Assert.Equal(NbtTagType.Short, item.tag["Damage"].Type);
        }

        // ---- creating ---------------------------------------------------------------------

        /// <summary>Catalog creation writes a Short id in 1.7 and a name in 1.8 and later.
        /// </summary>
        [Theory]
        [InlineData("A", NbtTagType.Short, "276")]
        [InlineData("B8", NbtTagType.String, "minecraft:diamond_sword")]
        [InlineData("B12", NbtTagType.String, "minecraft:diamond_sword")]
        public void TryCreate_WritesTheErasIdAndTypes(string era, NbtTagType type, string id)
        {
            Item item;
            string problem;
            Assert.True(Item.TryCreate(
                Adapter(era), "276", 1, 4, 0, out item, out problem), problem);
            Assert.Equal(type, item.tag["id"].Type);
            Assert.Equal(id, item.ID);
            Assert.Equal(NbtTagType.Byte, item.tag["Count"].Type);
            Assert.Equal(NbtTagType.Byte, item.tag["Slot"].Type);
            Assert.Equal(NbtTagType.Short, item.tag["Damage"].Type);
            Assert.Equal("276", item.CatalogId);
            Assert.True(item.Known);
        }

        /// <summary>Items that this version cannot have are refused.</summary>
        [Theory]
        [InlineData("B8", "8")]
        [InlineData("B8", "9999")]
        [InlineData("B8", "minecraft:water")]
        [InlineData("B12", "373")]
        [InlineData("B12", "383")]
        [InlineData("B12", "minecraft:potion")]
        [InlineData("B12", "not an id")]
        [InlineData("A", "minecraft:shield")]
        public void TryCreate_Refuses(string era, string id)
        {
            Item item;
            string problem;
            Assert.False(Item.TryCreate(Adapter(era), id, 1, 0, 0, out item, out problem));
            Assert.Null(item);
            Assert.False(string.IsNullOrEmpty(problem));
        }

        /// <summary>Potions and eggs are plain damage values up to 1.8, and a typed name that
        /// the map does not know is allowed in 1.8 to 1.12.</summary>
        [Theory]
        [InlineData("A", "373")]
        [InlineData("B8", "383")]
        [InlineData("B12", "minecraft:shield")]
        [InlineData("B12", "shield")]
        public void TryCreate_Allows(string era, string id)
        {
            Item item;
            string problem;
            Assert.True(Item.TryCreate(Adapter(era), id, 1, 0, 0, out item, out problem),
                problem);
        }

        /// <summary>The repair of digit-only text ids is a Short in 1.7 and a name later.
        /// </summary>
        [Theory]
        [InlineData("A", NbtTagType.Short, "276")]
        [InlineData("B8", NbtTagType.String, "minecraft:diamond_sword")]
        [InlineData("B12", NbtTagType.String, "minecraft:diamond_sword")]
        public void FixId_FollowsTheEra(string era, NbtTagType type, string expected)
        {
            NbtTag stack = NbtTag.CreateCompound("id", "276");
            Assert.True(Adapter(era).FixId(stack));
            Assert.Equal(type, stack["id"].Type);
            Assert.Equal(expected, (string)stack["id"]);
            Assert.False(Adapter(era).FixId(stack));
        }

        /// <summary>Saving into a file with a DataVersion never turns a text id into a number.
        /// </summary>
        [Fact]
        public void InventorySave_DoesNotMakeShortIdsOutsideEraA()
        {
            var slot = new ItemSlot(0)
            {
                Item = new Item(NbtTag.CreateCompound(
                    "id", "276", "Count", (byte)1, "Slot", (byte)0))
            };
            NbtTag player = NbtTag.CreateCompound("DataVersion", 1343);
            var slots = new Dictionary<byte, ItemSlot> { { 0, slot } };
            Assert.Equal(0, InventoryHarness.Save(player, slots));
            Assert.Equal(NbtTagType.String, player["Inventory"][0]["id"].Type);
        }

        // ---- conversion -------------------------------------------------------------------

        /// <summary>Every ordered pair of editable versions.</summary>
        public static IEnumerable<object[]> Pairs()
        {
            string[] eras = { "A", "B8", "B12" };
            return from a in eras from b in eras where a != b select new object[] { a, b };
        }

        /// <summary>Count, damage, enchantments and unknown keys survive there and back.
        /// </summary>
        [Theory]
        [MemberData(nameof(Pairs))]
        public void Convert_ThereAndBack_IsIdentical(string from, string to)
        {
            Item item = Stack(from, "276", 40, 3,
                "ench", Ench((short)16, (short)4), "Custom", "kept");
            item.tag.Add("Odd", 7);
            Item there = Convert(item, to, 5);
            Assert.Equal(Adapter(to).Era, there.Era);
            Assert.Equal(to == "A" ? NbtTagType.Short : NbtTagType.String,
                there.tag["id"].Type);
            Assert.Equal("276", there.CatalogId);
            Assert.Equal(1, there.Count);
            Assert.Equal(40, there.Damage);
            Assert.Equal(5, there.Slot);
            Assert.Equal(item.Enchantments, there.Enchantments);
            Assert.Equal("kept", (string)there.tag["tag"]["Custom"]);
            AssertSame(item.tag, Convert(there, from, 3).tag);
        }

        /// <summary>A written book's pages are plain in 1.7 and JSON later.</summary>
        [Theory]
        [InlineData("B8")]
        [InlineData("B12")]
        public void Convert_Book_ReencodesPages(string era)
        {
            Item book = Stack("A", "387", 0, 0,
                "pages", Pages("say \"hi\"\n\\o/", "\"quoted\""), "title", "t");
            Item there = Convert(book, era);
            Assert.Equal("\"say \\\"hi\\\"\\n\\\\o/\"", (string)there.tag["tag"]["pages"][0]);
            AssertSame(book.tag, Convert(there, "A").tag);
        }

        /// <summary>Text-only JSON converts; anything formatted is refused.</summary>
        [Fact]
        public void Convert_Book_RefusesFormatting()
        {
            Item plain = Stack("B12", "387", 0, 0,
                "pages", Pages("{\"text\":\"a\",\"extra\":[\"b\",{\"text\":\"c\"}]}"));
            Assert.Equal("abc", (string)Convert(plain, "A").tag["tag"]["pages"][0]);
            Item red = Stack("B12", "387", 0, 0,
                "pages", Pages("ok", "{\"text\":\"a\",\"color\":\"red\"}"));
            AssertRefused(red, "A", "page 2");
            Assert.Equal((string)red.tag["tag"]["pages"][1],
                (string)Convert(red, "B8").tag["tag"]["pages"][1]);
        }

        /// <summary>Items, variants and enchantments the target lacks are named.</summary>
        [Fact]
        public void Convert_RefusesWhatTheTargetLacks()
        {
            Item shield = Stack("B12", "minecraft:shield");
            AssertRefused(shield, "A", "minecraft:shield");
            AssertRefused(shield, "B8", "minecraft:shield");
            AssertRefused(Stack("A", "8"), "B12", "Water");
            AssertRefused(Stack("B8", "1", 1), "A", "damage 1");
            Convert(Stack("B12", "1", 1), "B8");
            AssertRefused(Stack("B12", "397", 5), "B8", "damage 5");

            Item mending = Stack("B12", "276", 0, 0, "ench", Ench((short)70, (short)1));
            AssertRefused(mending, "A", "Mending");
            AssertRefused(mending, "B8", "Mending");
            Item strider = Stack("B12", "313", 0, 0, "ench", Ench((short)8, (short)1));
            Convert(strider, "B8");
            AssertRefused(strider, "A", "Depth Strider");
            Item stored = Stack("B12", "403", 0, 0,
                "StoredEnchantments", Ench((short)70, (short)1));
            AssertRefused(stored, "A", "Mending");

            AssertRefused(Stack("B12", "276", 0, 0, "HideFlags", 1), "A", "HideFlags");
            Convert(Stack("B12", "276", 0, 0, "HideFlags", 0), "A");
        }

        /// <summary>Potions cannot cross the 1.9 boundary, in either direction.</summary>
        [Theory]
        [InlineData("A", "B12")]
        [InlineData("B8", "B12")]
        [InlineData("B12", "A")]
        [InlineData("B12", "B8")]
        public void Convert_RefusesPotionsAcross19(string from, string to)
        {
            AssertRefused(Stack(from, "373", 8193), to, "1.9");
        }

        /// <summary>Only 1.9 and later have the offhand.</summary>
        [Fact]
        public void Convert_OffhandNeedsAnOffhandSlot()
        {
            Item sword = Stack("B12", "276", 0, 150);
            AssertRefused(sword, "A", "offhand", 150);
            AssertRefused(sword, "B8", "offhand", 150);
            Assert.Equal(150, Convert(sword, "B12", 150).Slot);
            Assert.Equal(0, Convert(sword, "A", 0).Slot);
        }

        /// <summary>A bed stays red across 1.12; other colors cannot go back.</summary>
        [Fact]
        public void Convert_Bed_KeepsItsColorAcross112()
        {
            foreach (string era in new[] { "A", "B8" })
            {
                Item old = Stack(era, "355");
                Item there = Convert(old, "B12");
                Assert.Equal(14, there.Damage);
                AssertSame(old.tag, Convert(there, era).tag);
            }
            // Both from 1.9 on, on either side of 1.12.
            var before = new Item(Stack("B12", "355").tag, EraBAdapter.For(922));
            Assert.Equal(14, Convert(before, "B12").Damage);
            Item result;
            string problem;
            Assert.True(Stack("B12", "355", 14).TryConvert(
                EraBAdapter.For(922), 0, out result, out problem), problem);
            Assert.Equal(0, result.Damage);

            AssertRefused(Stack("B12", "355", 0), "A", "bed color");
            AssertRefused(Stack("B12", "355", 11), "B8", "bed color");
            Assert.Equal(11, Convert(Stack("B12", "355", 11), "B12").Damage);
        }

        /// <summary>A new bed in a 1.12 file is the red one.</summary>
        [Theory]
        [InlineData("A", 0)]
        [InlineData("B8", 0)]
        [InlineData("B12", 14)]
        public void TryCreate_Bed_IsRed(string era, int damage)
        {
            Item item;
            string problem;
            Assert.True(Item.TryCreate(Adapter(era), "355", 1, 0, 0, out item, out problem),
                problem);
            Assert.Equal(damage, item.Damage);
        }

        /// <summary>Items without a known version, as from a .inv file, convert by what they
        /// hold rather than as 1.8 items.</summary>
        [Fact]
        public void Convert_UnknownVersion_GoesByTheStack()
        {
            var potion = new Item(NbtTag.CreateCompound(
                "id", "minecraft:potion", "Count", (byte)1, "Slot", (byte)0,
                "Damage", (short)0,
                "tag", NbtTag.CreateCompound("Potion", "minecraft:healing")));
            Assert.Equal(FormatEra.B, potion.Era);
            Convert(potion, "B12");
            AssertRefused(potion, "B8", "1.9");
            var old = new Item(NbtTag.CreateCompound(
                "id", "minecraft:potion", "Count", (byte)1, "Slot", (byte)0,
                "Damage", (short)8193));
            Convert(old, "B8");
            AssertRefused(old, "B12", "1.9");
            var bed = new Item(NbtTag.CreateCompound(
                "id", "minecraft:bed", "Count", (byte)1, "Slot", (byte)0));
            AssertRefused(bed, "B12", "version is unknown");
            AssertRefused(bed, "A", "version is unknown");
        }

        /// <summary>An unlisted item is not said to be missing when that is not known.
        /// </summary>
        [Fact]
        public void Convert_UnlistedItem_SaysItCannotTell()
        {
            Item shield = Stack("B12", "minecraft:shield");
            Item result;
            string problem;
            Assert.False(shield.TryConvert(
                EraBAdapter.For(922), 0, out result, out problem));
            Assert.Contains("cannot tell", problem);
            Assert.DoesNotContain("does not exist", problem);
        }

        /// <summary>Lenient component forms are decoded or refused; bracketed words are plain
        /// text.</summary>
        [Theory]
        [InlineData("{text:\"a\",color:red}", null)]
        [InlineData("{text:a}", null)]
        [InlineData("[{translate:x}]", null)]
        [InlineData("['a',]", null)]
        [InlineData("{'text':'a','bold':true}", null)]
        [InlineData("{'text':'a'}", "a")]
        [InlineData("'a'", "a")]
        [InlineData("[note]", "[note]")]
        [InlineData("{x} marks it", "{x} marks it")]
        [InlineData("'tis the season", "'tis the season")]
        public void Convert_Book_LenientPages(string stored, string expected)
        {
            Item book = Stack("B12", "387", 0, 0, "pages", Pages(stored));
            if (expected == null)
            {
                AssertRefused(book, "A", "page 1");
                Assert.False(BookLogic.SetSigned(book, false, "", ""));
            }
            else
                Assert.Equal(expected, (string)Convert(book, "A").tag["tag"]["pages"][0]);
        }

        /// <summary>A level that a Byte tag cannot hold widens the tag instead of throwing.
        /// </summary>
        [Fact]
        public void SetLevel_OutsideAByte_StoresAShort()
        {
            Item item = Stack("A", "276", 0, 0, "ench", Ench((short)16, (byte)2));
            EnchantLogic.SetLevel(item, Data.enchantments["16"], 9);
            Assert.Equal(NbtTagType.Byte, item.tag["tag"]["ench"][0]["lvl"].Type);
            EnchantLogic.SetLevel(item, Data.enchantments["16"], 300);
            Assert.Equal(NbtTagType.Short, item.tag["tag"]["ench"][0]["lvl"].Type);
            Assert.Equal((short)300, (short)item.tag["tag"]["ench"][0]["lvl"]);
        }

        /// <summary>A 1.8 player, known by its keys, keeps text ids, and the tab's era B
        /// items are never given the 1.7 repair.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void InventorySave_18Player_KeepsTextIds(bool loadedFromList)
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
            if (loadedFromList)
                list.Add((object)NbtTag.CreateCompound(
                    "id", "276", "Count", (byte)1, "Slot", (byte)0));
            NbtTag player = NbtTag.CreateCompound("XpSeed", 0, "Inventory", list);
            var slots = new Dictionary<byte, ItemSlot> { { 0, new ItemSlot(0) } };
            InventoryHarness.Load(player, slots);
            if (!loadedFromList)
                slots[0].Item = new Item(NbtTag.CreateCompound(
                    "id", "276", "Count", (byte)1, "Slot", (byte)0));
            else Assert.Equal(FormatEra.B, slots[0].Item.Era);
            // An era A item placed in an empty 1.8 list is not converted by the file rule.
            Assert.Equal(0, InventoryHarness.Save(player, slots));
            Assert.Equal(NbtTagType.String, player["Inventory"][0]["id"].Type);
        }

        /// <summary>The repair after a save leaves era B items alone.</summary>
        [Fact]
        public void FixStringIds_SkipsEraBItems()
        {
            var item = new Item(NbtTag.CreateCompound("id", "276"), Adapter("B12"));
            var slots = new Dictionary<byte, ItemSlot>
            {
                { 0, new ItemSlot(0) { Item = item } }
            };
            Assert.Equal(0, InventoryHarness.Save(NbtTag.CreateCompound(), slots));
            InventoryHarness.FixStringIds(slots);
            Assert.Equal(NbtTagType.String, item.tag["id"].Type);
        }

        // ---- enchantment sets and books ---------------------------------------------------

        /// <summary>The enchantments added after 1.7, by version.</summary>
        [Theory]
        [InlineData(null, "8")]
        [InlineData(169, "70,8,9")]
        [InlineData(819, "10,70,71,8,9")]
        [InlineData(1343, "10,22,70,71,8,9")]
        public void Enchantments_DependOnDataVersion(int? version, string later)
        {
            IEnumerable<string> extra = EraBAdapter.For(version).Enchantments.Keys
                .Except(EraAAdapter.Instance.Enchantments.Keys)
                .OrderBy(s => s, StringComparer.Ordinal);
            Assert.Equal(later, string.Join(",", extra));
        }

        /// <summary>Signing and unsigning re-encode the pages from 1.8 on.</summary>
        [Fact]
        public void BookSigning_InEraB_ConvertsIdAndPages()
        {
            Item book = Stack("B12", "386", 0, 0, "pages", Pages("hi"));
            Assert.True(BookLogic.SetSigned(book, true, "T", "A"));
            Assert.Equal("minecraft:written_book", book.ID);
            Assert.Equal("\"hi\"", (string)book.tag["tag"]["pages"][0]);
            Assert.True(BookLogic.SetSigned(book, false, "T", "A"));
            Assert.Equal("minecraft:writable_book", book.ID);
            Assert.Equal("hi", (string)book.tag["tag"]["pages"][0]);

            Item red = Stack("B12", "387", 0, 0,
                "pages", Pages("{\"text\":\"a\",\"bold\":true}"));
            NbtTag before = red.Clone().tag;
            Assert.False(BookLogic.SetSigned(red, false, "", ""));
            AssertSame(before, red.tag);
        }
    }
}
