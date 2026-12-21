using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using INVedit.Formats;
using INVedit.Model;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;
using Xunit.Abstractions;

namespace INVedit.Tests
{
    /// <summary>Runs a model the way a tab does, through a slot dictionary.</summary>
    internal static class InventoryHarness
    {
        /// <summary>Fills the slots from a player or .inv root.</summary>
        public static void Load(NbtTag player, Dictionary<byte, ItemSlot> slots)
        {
            Page.Fill(PlayerInventory.Load(player), slots);
        }

        /// <summary>Writes the slots' items with a new model.</summary>
        /// <returns>The number of ids converted.</returns>
        public static int Save(NbtTag player, Dictionary<byte, ItemSlot> slots)
        {
            var model = new PlayerInventory();
            Page.Collect(model, slots);
            return model.WriteTo(player);
        }

        /// <summary>The repair after a successful save.</summary>
        public static void FixStringIds(Dictionary<byte, ItemSlot> slots)
        {
            var model = new PlayerInventory();
            Page.Collect(model, slots);
            model.WriteTo(NbtTag.CreateCompound()); // finds what a 1.7 save converts
            model.FixStringIds();
        }
    }

    /// <summary>Writing a player's items back changes only what was edited.</summary>
    [Collection("GlobalState")]
    public class PlayerInventoryTests
    {
        /// <summary>Test output, for the skip notice.</summary>
        readonly ITestOutputHelper output;

        /// <summary>Loads the item tables.</summary>
        public PlayerInventoryTests(ITestOutputHelper output)
        {
            this.output = output;
            TestData.Ensure();
        }

        /// <summary>A stack in the form of a version ("A", "B8" or "B12").</summary>
        static NbtTag Stack(string era, byte slot, byte count = 1, string custom = null)
        {
            object id = era == "A" ? (object)(short)276 : "minecraft:diamond_sword";
            NbtTag stack = NbtTag.CreateCompound(
                "id", id, "Count", count, "Slot", slot, "Damage", (short)0);
            if (custom != null) stack.Add("Custom", custom);
            return stack;
        }

        /// <summary>
        /// A player with everything a slot model cannot show, in an order that is not the
        /// slot order. Entries: 0 slot 9, 1 unknown slot 80, 2 head, 3 slot 0 with Count 0,
        /// 4 and 5 slot 1 twice, 6 offhand (not in A or B8), 7 slot 0.
        /// </summary>
        static NbtTag Player(string era)
        {
            NbtTag list = NbtSamples.ItemList(
                Stack(era, 9), Stack(era, 80, 1, "unknown"), Stack(era, 103),
                Stack(era, 0, 0, "empty"), Stack(era, 1, 2, "earlier"),
                Stack(era, 1, 3, "later"));
            if (era == "B12") list.Add((object)Stack(era, 150, 1, "offhand"));
            list.Add((object)Stack(era, 0, 5));
            NbtTag player = NbtTag.CreateCompound(
                era == "A" ? "AttackTime" : "XpSeed", (short)0, "Inventory", list,
                "EnderItems", NbtSamples.ItemList(Stack(era, 12), Stack(era, 40)),
                "Last", 1);
            if (era == "B12") player.Add("DataVersion", 1343);
            return player;
        }

        /// <summary>The bytes of a player as a file would hold them, uncompressed.</summary>
        static byte[] Bytes(NbtTag player)
        {
            return player.Serialize("", NbtCompression.None);
        }

        /// <summary>A separately read copy, as the save code reads the target.</summary>
        static NbtTag Copy(NbtTag player)
        {
            return NbtDocument.Parse(Bytes(player)).Root;
        }

        /// <summary>A model and its slots as the window has them (no offhand yet).</summary>
        static PlayerInventory Open(NbtTag player, out Dictionary<byte, ItemSlot> slots)
        {
            slots = Enumerable.Range(0, 36).Concat(Enumerable.Range(100, 4))
                .ToDictionary(n => (byte)n, n => new ItemSlot((byte)n));
            PlayerInventory model = PlayerInventory.Load(player);
            Page.Fill(model, slots);
            return model;
        }

        /// <summary>A slot of the offhand or Ender Chest.</summary>
        static SlotKey Offhand()
        {
            SlotKey key;
            Assert.True(SlotKey.TryFromInventory(150, out key));
            return key;
        }

        /// <summary>An Ender Chest slot.</summary>
        static SlotKey Ender(byte slot)
        {
            SlotKey key;
            Assert.True(SlotKey.TryFromEnder(slot, out key));
            return key;
        }

        /// <summary>The entries of a list as text-free byte strings, for comparison.</summary>
        static List<string> Entries(NbtTag player, string list = "Inventory")
        {
            return player[list].Select(entry => Convert.ToBase64String(Bytes(entry))).ToList();
        }

        // ---- unchanged --------------------------------------------------------------------

        /// <summary>An unedited write-back of the synthetic players changes no byte.</summary>
        [Theory]
        [InlineData("A")]
        [InlineData("B8")]
        [InlineData("B12")]
        public void Unedited_IsByteIdentical(string era)
        {
            NbtTag player = Player(era);
            byte[] before = Bytes(player);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            Assert.Equal(before, Bytes(player));

            NbtTag target = Copy(player);
            Page.Collect(model, slots);
            Assert.Equal(0, model.WriteTo(target));
            Assert.Equal(before, Bytes(target));
        }

        /// <summary>The same for every editable player of the A and B test worlds. Messages
        /// name the world folder only, never the player file.</summary>
        [Fact]
        public void Unedited_Fixtures_AreByteIdentical()
        {
            string dir = FixtureScanner.PrivateWorldsDir();
            if (dir == null)
            {
                output.WriteLine("NOTICE: private fixtures not found; test skipped.");
                return;
            }
            foreach (string file in FixtureScanner.WorldDatFiles(dir))
            {
                string world = file.Substring(dir.Length).TrimStart('\\', '/')
                    .Split('\\', '/')[0];
                bool level = Path.GetFileName(file) == "level.dat";
                NbtDocument document = NbtDocument.Load(file);
                if (!EraDetector.Detect(document,
                        level ? NbtFileKind.LevelDat : NbtFileKind.PlayerDat).IsEditable)
                    continue;
                NbtTag player = document.Root;
                if (level && !player["Data"].TryGet("Player", out player)) continue;

                Dictionary<byte, ItemSlot> slots;
                PlayerInventory model = Open(player, out slots);
                Page.Collect(model, slots);
                Assert.Equal(0, model.WriteTo(player));

                byte[] original;
                using (var source = new GZipStream(
                    File.OpenRead(file), CompressionMode.Decompress))
                using (var memory = new MemoryStream())
                {
                    source.CopyTo(memory);
                    original = memory.ToArray();
                }
                byte[] written = document.Root.Serialize(
                    document.RootName, NbtCompression.None);
                Assert.True(original.SequenceEqual(written), world + ": bytes differ");
            }
        }

        // ---- edits ------------------------------------------------------------------------

        /// <summary>One changed count changes that tag and nothing else.</summary>
        [Theory]
        [InlineData("A")]
        [InlineData("B8")]
        [InlineData("B12")]
        public void OneEdit_ChangesOnlyThatEntry(string era)
        {
            NbtTag player = Player(era);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            slots[9].Item.Count = 7;

            NbtTag target = Copy(player);
            Page.Collect(model, slots);
            model.WriteTo(target);

            Assert.Equal("$.Inventory[0].Count", NbtCompare.FirstDifference(player, target));
            target["Inventory"][0]["Count"].Value = (byte)1;
            Assert.Equal(Bytes(player), Bytes(target));
        }

        /// <summary>Of a repeated slot, the last entry is shown and edited.</summary>
        [Fact]
        public void RepeatedSlot_LastEntryIsTheItem()
        {
            NbtTag player = Player("B12");
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            Assert.Equal(3, slots[1].Item.Count);
            Assert.Equal(5, slots[0].Item.Count);

            slots[1].Item.Count = 9;
            Page.Collect(model, slots);
            NbtTag target = Copy(player);
            model.WriteTo(target);

            // The changed slot holds one entry, where the last one was.
            List<string> expected = Entries(player);
            expected.RemoveAt(4);
            List<string> written = Entries(target);
            Assert.Equal(expected.Count, written.Count);
            Assert.Equal(9, (byte)target["Inventory"][4]["Count"]);
            expected[4] = written[4];
            Assert.Equal(expected, written);
        }

        /// <summary>Deleting a repeated slot, or one with a trailing Count 0 entry, leaves no
        /// entry for it, and a second save changes no byte.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(0)]
        public void RepeatedSlot_Delete_RemovesAll_AndSavesTwiceTheSame(byte slot)
        {
            NbtTag player = Player("B12");
            player["Inventory"].Add((object)Stack("B12", 0, 0, "trailing"));
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            slots[slot].Item = null;

            NbtTag target = Copy(player);
            Page.Collect(model, slots);
            model.WriteTo(target);
            Assert.DoesNotContain(target["Inventory"], e => (byte)e["Slot"] == slot);
            Assert.Equal(player["Inventory"].Count - (slot == 1 ? 2 : 3),
                target["Inventory"].Count);

            byte[] first = Bytes(target);
            model.Accept(target);
            Page.Collect(model, slots);
            model.WriteTo(target);
            Assert.Equal(first, Bytes(target));
        }

        /// <summary>A changed slot loses its trailing Count 0 entry, which would make the game
        /// show the slot empty.</summary>
        [Fact]
        public void TrailingCountZero_IsRemovedWhenTheSlotIsWritten()
        {
            NbtTag player = Player("B12");
            player["Inventory"].Add((object)Stack("B12", 9, 0, "trailing"));
            byte[] before = Bytes(player);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            NbtTag target = Copy(player);
            Page.Collect(model, slots);
            model.WriteTo(target);
            Assert.Equal(before, Bytes(target));

            slots[9].Item.Count = 8;
            Page.Collect(model, slots);
            model.WriteTo(target);
            NbtTag entry = Assert.Single(target["Inventory"], e => (byte)e["Slot"] == 9);
            Assert.Equal(8, (byte)entry["Count"]);
        }

        /// <summary>Only the ids of written items are repaired in the tab, so an unwritten
        /// offhand item does not count as changed afterwards.</summary>
        [Fact]
        public void FixStringIds_LeavesUnwrittenItems()
        {
            var model = new PlayerInventory();
            SlotKey main;
            Assert.True(SlotKey.TryFromInventory(0, out main));
            model[main] = new Item(NbtTag.CreateCompound(
                "id", "276", "Count", (byte)1, "Slot", (byte)0));
            NbtTag player = NbtTag.CreateCompound("AttackTime", (short)0);
            model.WriteTo(player);
            model.Accept(player);
            NbtTag unwritten = NbtTag.CreateCompound("id", "277");
            model[Ender(0)] = new Item(unwritten);

            model.FixStringIds();

            Assert.Equal(NbtTagType.Short, model[main].tag["id"].Type);
            Assert.Equal(NbtTagType.String, model[Ender(0)].tag["id"].Type);
        }

        /// <summary>Deleting and adding keeps every other entry, in order.</summary>
        [Theory]
        [InlineData("A")]
        [InlineData("B8")]
        [InlineData("B12")]
        public void DeleteAndAdd_KeepTheRest(string era)
        {
            NbtTag player = Player(era);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            List<string> expected = Entries(player);
            expected.RemoveAt(2); // the helmet
            slots[20].Item = slots[103].Item;
            slots[103].Item = null;

            NbtTag target = Copy(player);
            Page.Collect(model, slots);
            model.WriteTo(target);

            List<string> written = Entries(target);
            Assert.Equal(expected, written.Take(expected.Count));
            Assert.Equal(expected.Count + 1, written.Count);
            Assert.Equal(20, (byte)target["Inventory"][expected.Count]["Slot"]);
            Assert.Equal(Entries(player, "EnderItems"), Entries(target, "EnderItems"));
        }

        /// <summary>Offhand and Ender Chest are written only when changed, and can be changed
        /// back after a save.</summary>
        [Fact]
        public void OffhandAndEnder_AreWrittenWhenChanged_AndCanBeChangedBack()
        {
            NbtTag player = Player("B12");
            byte[] before = Bytes(player);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            model[Offhand()].Count = 4;
            model[Ender(12)] = null;

            NbtTag target = Copy(player);
            model.WriteTo(target);
            Assert.Equal(4, (byte)target["Inventory"][6]["Count"]);
            Assert.Equal(1, target["EnderItems"].Count);
            model.Accept(target);

            model[Offhand()].Count = 1;
            model.WriteTo(target);
            Assert.Equal(1, (byte)target["Inventory"][6]["Count"]);
            Assert.NotEqual(before, Bytes(target)); // the chest entry stays deleted
        }

        // ---- other targets -----------------------------------------------------------------

        /// <summary>Another world gets the shown slots, repeated ones included, and keeps what
        /// the window does not show.</summary>
        [Fact]
        public void OtherWorld_KeepsItsHiddenEntries()
        {
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(NbtSamples.Inv(null, Stack("B12", 2)), out slots);
            NbtTag target = Player("B12");
            byte[] ender = Bytes(target["EnderItems"][0]);

            Page.Collect(model, slots);
            model.WriteTo(target);

            Assert.Equal(new byte[] { 80, 150, 2 },
                target["Inventory"].Select(e => (byte)e["Slot"]).ToArray());
            Assert.Equal(2, target["EnderItems"].Count);
            Assert.Equal(ender, Bytes(target["EnderItems"][0]));
        }

        /// <summary>A new .inv file gets the hidden entries of the tab.</summary>
        [Fact]
        public void NewInvFile_GetsHiddenEntries()
        {
            NbtTag player = Player("B12");
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            NbtTag file = NbtSamples.Inv(null);

            Page.Collect(model, slots);
            model.WriteTo(file, true);

            Assert.Equal(Entries(player), Entries(file));
            Assert.Equal(Entries(player, "EnderItems"), Entries(file, "EnderItems"));
        }

        /// <summary>An empty list of another element type, as 1.7 writes it, stays as it is
        /// until something is added.</summary>
        [Fact]
        public void EmptyByteList_IsKeptOrReplaced()
        {
            NbtTag player = NbtTag.CreateCompound(
                "AttackTime", (short)0, "Inventory", NbtTag.CreateList(NbtTagType.Byte));
            byte[] before = Bytes(player);
            Dictionary<byte, ItemSlot> slots;
            PlayerInventory model = Open(player, out slots);
            model.WriteTo(player);
            Assert.Equal(before, Bytes(player));

            slots[0].Item = new Item(Stack("A", 0));
            Page.Collect(model, slots);
            model.WriteTo(player);
            Assert.Equal(NbtTagType.Compound, player["Inventory"].ListType);
            Assert.Equal(1, Copy(player)["Inventory"].Count);
        }

        /// <summary>A list of the wrong type is refused and nothing is written.</summary>
        [Fact]
        public void WrongListType_IsRefused()
        {
            NbtTag player = NbtTag.CreateCompound(
                "Inventory", NbtSamples.ItemList(), "EnderItems", 1);
            byte[] before = Bytes(player);
            Assert.Throws<InvalidOperationException>(() => PlayerInventory.Load(player));
            Assert.Throws<InvalidOperationException>(
                () => new PlayerInventory().WriteTo(player));
            Assert.Equal(before, Bytes(player));
        }
    }
}
