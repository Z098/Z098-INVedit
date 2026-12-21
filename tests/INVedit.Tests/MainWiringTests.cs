using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using INVedit.Formats;
using INVedit.Saves;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>The window's logic: opening, saving and dragging between tabs, driven through
    /// TabLogic, Page and ItemSlot without a window.</summary>
    [Collection("GlobalState")]
    public class MainWiringTests : SaveFolderTest, IDisposable
    {
        /// <summary>The tabs of the pretend window.</summary>
        readonly TabControl tabs = new TabControl();

        /// <summary>The refusals shown.</summary>
        readonly List<string> refusals = new List<string>();

        /// <summary>The refusal display to restore.</summary>
        readonly Action<Control, string> oldRefusal = ItemSlot.ShowRefusal;

        /// <summary>Loads the item tables and captures refusals.</summary>
        public MainWiringTests()
        {
            TestData.Ensure();
            ItemSlot.ShowRefusal = (slot, problem) => refusals.Add(problem);
        }

        /// <summary>Restores the refusal display.</summary>
        void IDisposable.Dispose()
        {
            ItemSlot.ShowRefusal = oldRefusal;
            tabs.Dispose();
        }

        /// <summary>A chooser that must not be asked.</summary>
        static string NoChooser(IList<string> files)
        {
            throw new InvalidOperationException("No choice expected.");
        }

        /// <summary>Opens a file that has to succeed and returns its tab.</summary>
        Page Open(string path)
        {
            LoadResult result = TabLogic.OpenInto(tabs, path, NoChooser);
            Assert.NotNull(result.Content);
            return (Page)tabs.TabPages[tabs.TabPages.Count - 1];
        }

        /// <summary>Drops data on a slot as the window does, and returns the effect.</summary>
        static DragDropEffects Drop(ItemSlot target, object data)
        {
            var args = new DragEventArgs(new DataObject(data), 0, 0, 0,
                DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link,
                DragDropEffects.None);
            typeof(ItemSlot).GetMethod("OnDragDrop",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, new object[] { args });
            return args.Effect;
        }

        /// <summary>A whole drag from one slot to another.</summary>
        static DragDropEffects Drag(ItemSlot source, ItemSlot target)
        {
            source.BeginDrag();
            DragDropEffects effect = Drop(target, source.Item);
            source.EndDrag(effect);
            return effect;
        }

        /// <summary>Stacks of one item that differ in other data swap, not merge.</summary>
        [Fact]
        public void Drag_OntoSameIdWithOtherData_Swaps()
        {
            TestData.Ensure();
            using (var source = new ItemSlot(0) { Item = new Item("1", 3) })
            using (var target = new ItemSlot(1) { Item = new Item("1", 5, 1) })
            {
                target.Item.CustomName = "Named";
                Assert.Equal(DragDropEffects.Move, Drag(source, target));
                Assert.Equal(3, target.Item.Count);
                Assert.Null(target.Item.CustomName);
                Assert.Equal(5, source.Item.Count);
                Assert.Equal("Named", source.Item.CustomName);
            }
        }

        /// <summary>The listed diamond sword.</summary>
        static CatalogDrag Sword()
        {
            return new CatalogDrag(Data.items["276"]["0"]);
        }

        /// <summary>A 1.12 item that 1.7 does not have.</summary>
        static NbtTag Shield(byte slot)
        {
            return NbtTag.CreateCompound("id", "minecraft:shield", "Count", (byte)1,
                "Slot", slot, "Damage", (short)0);
        }

        [Fact]
        public void UnreadableFile_LeavesNoTab()
        {
            string path = At("broken.dat");
            File.WriteAllBytes(path, new byte[] { 10, 0, 0, 3 });
            LoadResult result = TabLogic.OpenInto(tabs, path, NoChooser);
            Assert.NotNull(result.Error);
            Assert.Empty(tabs.TabPages);
        }

        [Theory]
        [InlineData(FormatEra.C)]
        [InlineData(FormatEra.D)]
        [InlineData(FormatEra.E)]
        public void NewerFiles_AreRefusedWithoutATab(FormatEra era)
        {
            string path = Put("player.dat", NbtSamples.Player(era));
            LoadResult result = TabLogic.OpenInto(tabs, path, NoChooser);
            Assert.NotNull(result.Refusal);
            Assert.Empty(tabs.TabPages);
        }

        [Fact]
        public void FailedReload_RemovesTheTab()
        {
            Page page = Open(Put("player.dat", NbtSamples.Player(FormatEra.A)));
            File.WriteAllBytes(page.file, new byte[] { 1, 2, 3 });
            LoadResult result = TabLogic.Reload(tabs, page, NoChooser);
            Assert.Null(result.Content);
            Assert.Empty(tabs.TabPages);
        }

        [Fact]
        public void WorldWithoutPlayer_OpensTheChosenFile_OrNothing()
        {
            NbtTag level = NbtSamples.Level(FormatEra.A);
            level["Data"]["Player"].Remove();
            string path = Put("level.dat", level);
            Directory.CreateDirectory(At("playerdata"));
            string player = Put(Path.Combine("playerdata", "p.dat"),
                NbtSamples.Player(FormatEra.A));

            TabLogic.OpenInto(tabs, path, files => null);
            Assert.Empty(tabs.TabPages);

            TabLogic.OpenInto(tabs, path, files => files[0]);
            Assert.Equal(player, ((Page)tabs.TabPages[0]).file);
            Assert.Equal(player, TabLogic.WorldTarget(path, files => files[0]));
        }

        [Fact]
        public void ListedItem_TakesTheFormOfItsTab()
        {
            Page old = Open(Put("a.dat", NbtSamples.Player(FormatEra.A)));
            Page newer = Open(Put("b.dat", NbtSamples.Player(FormatEra.B)));
            Drop(old.slots[9], Sword());
            Drop(newer.slots[9], Sword());
            Assert.Equal(NbtTagType.Short, old.slots[9].Item.tag["id"].Type);
            Assert.Equal("minecraft:diamond_sword", newer.slots[9].Item.ID);
            Assert.True(newer.changed);
        }

        [Fact]
        public void LevelWithDataVersionInDataOnly_HasThatVersion()
        {
            NbtTag level = NbtSamples.Level(FormatEra.B);
            level["Data"]["Player"]["DataVersion"].Remove();
            Page page = Open(Put("level.dat", level));
            Assert.Equal(1343L, page.Adapter.DataVersion);
            Assert.Equal(1343L, page.slots[0].Item.Adapter.DataVersion);
        }

        [Fact]
        public void DragBetweenTabs_Converts()
        {
            Page old = Open(Put("a.dat", NbtSamples.Player(FormatEra.A)));
            Page newer = Open(Put("b.dat", NbtSamples.Player(FormatEra.B)));
            Assert.Equal(DragDropEffects.Move, Drag(old.slots[0], newer.slots[9]));
            Assert.Null(old.slots[0].Item);
            Assert.Equal("minecraft:diamond_sword", newer.slots[9].Item.ID);
            Assert.Empty(refusals);
        }

        [Fact]
        public void RefusedDrag_MovesNothingAndSaysWhy()
        {
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["Inventory"].Add(Shield(1));
            Page newer = Open(Put("b.dat", player));
            Page old = Open(Put("a.dat", NbtSamples.Player(FormatEra.A)));

            Assert.Equal(DragDropEffects.None, Drag(newer.slots[1], old.slots[9]));
            Assert.Equal("minecraft:shield", newer.slots[1].Item.ID);
            Assert.Null(old.slots[9].Item);

            // A swap is refused as a whole when the item going back does not fit.
            Assert.Equal(DragDropEffects.None, Drag(old.slots[0], newer.slots[1]));
            Assert.Equal("minecraft:shield", newer.slots[1].Item.ID);
            Assert.Equal("276", old.slots[0].Item.ID);
            Assert.Equal(2, refusals.Count);
        }

        [Fact]
        public void InvKeepsItsEra_AndIsBackedUpWhenOverwritten()
        {
            Page page = Open(Put("b.dat", NbtSamples.Player(FormatEra.B)));
            string inv = At("kit.inv");
            SaveResult first = TabLogic.Save(page, inv);
            Assert.Equal(SaveStatus.Saved, first.Status);
            Assert.Null(first.BackupPath);
            Assert.Equal(inv, page.file);
            Assert.False(page.changed);

            SaveResult second = TabLogic.Save(page, inv);
            Assert.Equal(SaveStatus.Saved, second.Status);
            Assert.True(File.Exists(second.BackupPath));
            Assert.Equal(FormatEra.B, Open(inv).Adapter.Era);
        }

        [Fact]
        public void RefusedSave_KeepsTheTabsFile()
        {
            Page page = Open(Put("a.dat", NbtSamples.Player(FormatEra.A)));
            string before = page.file;
            SaveResult result = TabLogic.Save(page,
                Put("b.dat", NbtSamples.Player(FormatEra.B)));
            Assert.Equal(SaveStatus.RefusedFormat, result.Status);
            Assert.Equal(before, page.file);
        }

        /// <summary>A 1.8 player: era B keys and no DataVersion.</summary>
        static NbtTag Player18()
        {
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["DataVersion"].Remove();
            return player;
        }

        /// <summary>A stack of a 1.8 to 1.12 item in slot 1.</summary>
        static NbtTag Named(string id, short damage)
        {
            return NbtTag.CreateCompound("id", id, "Count", (byte)1,
                "Slot", (byte)1, "Damage", damage);
        }

        [Fact]
        public void Potion18_IsNotWrittenIntoA112World()
        {
            NbtTag player = Player18();
            player["Inventory"].Add(Named("minecraft:potion", 8193));
            Page page = Open(Put("old.dat", player));
            string target = Put("new.dat", NbtSamples.Player(FormatEra.B));
            byte[] before = File.ReadAllBytes(target);

            SaveResult result = TabLogic.Save(page, target);
            Assert.Equal(SaveStatus.RefusedFormat, result.Status);
            Assert.Contains("Main 1:", result.Message);
            Assert.Equal(before, File.ReadAllBytes(target));
        }

        [Fact]
        public void Item112_IsNotWrittenIntoA18World()
        {
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["Inventory"].Add(Named("minecraft:purple_shulker_box", 0));
            Page page = Open(Put("new.dat", player));
            string target = Put("old.dat", Player18());
            byte[] before = File.ReadAllBytes(target);

            SaveResult result = TabLogic.Save(page, target);
            Assert.Equal(SaveStatus.RefusedFormat, result.Status);
            Assert.Equal(before, File.ReadAllBytes(target));
            Assert.Equal("minecraft:purple_shulker_box", page.slots[1].Item.ID);
        }

        [Fact]
        public void ConvertedSave_ShowsTheConvertedItems()
        {
            Page page = Open(Put("old.dat", Player18()));
            SaveResult result = TabLogic.Save(page,
                Put("new.dat", NbtSamples.Player(FormatEra.B)));
            Assert.Equal(SaveStatus.Saved, result.Status);
            Assert.True(result.Adapted > 0);
            Assert.Equal(1343L, page.Adapter.DataVersion);
            Assert.Equal(1343L, page.slots[0].Item.Adapter.DataVersion);
        }

        [Fact]
        public void InvRemembersItsVersion()
        {
            string newer = At("new.inv"), older = At("old.inv");
            TabLogic.Save(Open(Put("new.dat", NbtSamples.Player(FormatEra.B))), newer);
            TabLogic.Save(Open(Put("old.dat", Player18())), older);
            Assert.Equal(1343L, Open(newer).Adapter.DataVersion);
            IEraAdapter adapter = Open(older).Adapter;
            Assert.True(adapter.IsVersionKnown);
            Assert.Null(adapter.DataVersion);

            // A tab of unknown version leaves no version of the file it overwrites.
            Page unknown = Open(Put("plain.inv",
                NbtSamples.Inv("B", NbtSamples.Item(FormatEra.B))));
            Assert.Equal(SaveStatus.Saved, TabLogic.Save(unknown, newer).Status);
            Assert.False(Open(newer).Adapter.IsVersionKnown);
        }

        [Fact]
        public void Search_FindsRegistryNames()
        {
            Assert.Equal("276", DragLogic.EntriesByName("diamond_sword")[0].id);
            Assert.Equal("276", DragLogic.EntriesByName("minecraft:diamond_sword")[0].id);
            Assert.Empty(DragLogic.EntriesByName("minecraft:shield"));
        }

        [Fact]
        public void RightClick_KeepsVariantsAndUnlistedItems()
        {
            var bed = new ItemSlot(0)
            {
                Item = new Item(NbtTag.CreateCompound("id", "minecraft:bed",
                    "Count", (byte)1, "Slot", (byte)0, "Damage", (short)14))
            };
            bed.FillAndRepair();
            Assert.Equal(14, bed.Item.Damage);
            var shield = new ItemSlot(0) { Item = new Item(Shield(0)) };
            shield.FillAndRepair();
            Assert.Equal(1, shield.Item.Count);
        }

        [Fact]
        public void UnlistedItem_HasShortLabelAndFullTooltip()
        {
            var shield = new Item(Shield(0));
            Assert.Equal("shield", DragLogic.ShortLabel(shield.ID));
            Assert.Equal("prismar", DragLogic.ShortLabel("minecraft:prismarine_shard"));
            Assert.Contains("minecraft:shield", DragLogic.ToolTipText(shield));
            Assert.Equal("", DragLogic.ToolTipText(null));
        }
    }
}
