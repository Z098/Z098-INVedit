using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using INVedit.Formats;
using INVedit.Saves;
using INVedit.Tests.Builders;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>The offhand slot, the Ender Chest tab, new tabs and what a save does with
    /// them.</summary>
    [Collection("GlobalState")]
    public class PageLayoutTests : SaveFolderTest
    {
        /// <summary>Loads the item tables.</summary>
        public PageLayoutTests()
        {
            TestData.Ensure();
        }

        /// <summary>Opens a file that has to succeed.</summary>
        static Page Open(TabControl tabs, string path)
        {
            LoadResult result = TabLogic.OpenInto(tabs, path, files => null);
            Assert.NotNull(result.Content);
            return (Page)tabs.SelectedTab;
        }

        /// <summary>A 1.9 to 1.12 player with a shield in the offhand.</summary>
        static NbtTag WithShield()
        {
            NbtTag player = NbtSamples.Player(FormatEra.B);
            player["Inventory"].Add(NbtTag.CreateCompound("id", "minecraft:shield",
                "Count", (byte)1, "Slot", (byte)150, "Damage", (short)0));
            return player;
        }

        /// <summary>The Slot bytes of a list in a saved player file.</summary>
        static byte[] SlotsOf(string path, string list)
        {
            return WorldFile.Open(path).Player[list].Select(e => (byte)e["Slot"]).ToArray();
        }

        [Fact]
        public void OffhandSlot_OnlyWhereTheVersionHasIt()
        {
            using (var page = new Page())
            {
                Assert.False(page.slots.ContainsKey(150));
                page.Adapter = EraBAdapter.For(1343);
                Assert.True(page.slots.ContainsKey(150));
                page.Adapter = EraBAdapter.For(null);
                Assert.False(page.slots.ContainsKey(150));
                page.Adapter = EraBAdapter.UnknownVersion;
                Assert.False(page.slots.ContainsKey(150));
                Assert.Equal(40, page.slots.Count);
            }
        }

        [Fact]
        public void EnderChest_Has27SlotsAndShowsTheFile()
        {
            using (var tabs = new TabControl())
            {
                Page page = Open(tabs, Put("b.dat", WithShield()));
                Assert.Equal(Enumerable.Range(0, 27).Select(n => (byte)n),
                    page.enderSlots.Keys.OrderBy(n => n));
                Assert.Equal("minecraft:diamond_sword", page.enderSlots[12].Item.ID);
                Assert.Equal("minecraft:shield", page.slots[150].Item.ID);
                Assert.Equal("Format: " + page.Adapter.VersionName,
                    page.Controls.OfType<GroupBox>().Single().Text);
            }
        }

        [Fact]
        public void NewTab_TakesTheChosenVersion()
        {
            using (var tabs = new TabControl())
            {
                Page page = TabLogic.NewTab(tabs, EraBAdapter.UnknownVersion);
                Assert.Same(page, tabs.SelectedTab);
                Assert.Equal(FormatEra.B, page.Adapter.Era);
                Assert.Same(page.Adapter, page.enderSlots[0].Adapter);
                Assert.False(page.slots.ContainsKey(150));
            }
        }

        [Fact]
        public void Offhand_RefusesItemsOfAVersionWithoutIt()
        {
            Item item;
            string problem;
            Assert.False(DragLogic.TryPrepare(new CatalogDrag(Data.items["276"]["0"]),
                EraBAdapter.For(null), 150, out item, out problem));
            Assert.Contains("offhand", problem);
        }

        [Fact]
        public void SaveToAnotherWorld_ReplacesOffhandAndEnderWithTheWindows()
        {
            using (var tabs = new TabControl())
            {
                NbtTag source = NbtSamples.Player(FormatEra.B);
                source["EnderItems"] = NbtSamples.ItemList(NbtSamples.Item(FormatEra.B, 3));
                Page page = Open(tabs, Put("a.dat", source));
                string target = Put("b.dat", WithShield());

                Assert.Equal(SaveStatus.Saved, TabLogic.Save(page, target).Status);
                Assert.Equal(new byte[] { 3 }, SlotsOf(target, "EnderItems"));
                Assert.DoesNotContain((byte)150, SlotsOf(target, "Inventory"));
                Assert.Null(page.enderSlots[12].Item);
                Assert.NotNull(page.enderSlots[3].Item);
            }
        }

        [Fact]
        public void NewTab_KeepsTheTargetsChestAndShowsItAfterTheSave()
        {
            using (var tabs = new TabControl())
            {
                Page page = TabLogic.NewTab(tabs, EraBAdapter.UnknownVersion);
                page.enderSlots[0].Item = new Item(
                    NbtSamples.Item(FormatEra.B), EraBAdapter.UnknownVersion);
                string target = Put("b.dat", NbtSamples.Player(FormatEra.B));

                SaveResult result = TabLogic.Save(page, target);
                Assert.Equal(SaveStatus.Saved, result.Status);
                Assert.Equal(new byte[] { 12, 0 }, SlotsOf(target, "EnderItems"));
                Assert.NotNull(page.enderSlots[12].Item);
                Assert.NotNull(page.enderSlots[0].Item);
            }
        }

        [Fact]
        public void ReplaceNote_NamesTheSlotsAPartialChestOverwrites()
        {
            using (var tabs = new TabControl())
            {
                Page page = TabLogic.NewTab(tabs, EraBAdapter.UnknownVersion);
                string target = Put("b.dat", NbtSamples.Player(FormatEra.B));
                Assert.Equal("", TabLogic.ReplaceNote(page, target));

                page.enderSlots[12].Item = new Item(NbtTag.CreateCompound(
                    "id", "minecraft:stone", "Count", (byte)1, "Slot", (byte)12,
                    "Damage", (short)0), EraBAdapter.UnknownVersion);
                string note = TabLogic.ReplaceNote(page, target);
                Assert.Contains("Items removed: 1, in slot 13.", note);
            }
        }

        [Fact]
        public void ReplaceNote_CountsWhatAWholeChestRemoves()
        {
            using (var tabs = new TabControl())
            {
                NbtTag source = NbtSamples.Player(FormatEra.B);
                source["EnderItems"] = NbtSamples.ItemList();
                Page page = Open(tabs, Put("a.dat", source));
                string target = Put("b.dat", NbtSamples.Player(FormatEra.B));
                Assert.EndsWith("removed or replaced: 1.",
                    TabLogic.ReplaceNote(page, target));
                Assert.Contains("could not be checked",
                    TabLogic.ReplaceNote(page, At("missing.dat")));
            }
        }

        [Fact]
        public void ReplacesText_SaysWhatIsReplaced()
        {
            var none = new int[0];
            Assert.Equal("", SaveLogic.ReplacesText(false, false, none));
            Assert.Contains("offhand will be replaced",
                SaveLogic.ReplacesText(true, false, none));
            Assert.Contains("offhand and Ender Chest",
                SaveLogic.ReplacesText(true, true, none));
            Assert.Contains("replaced: 0.", SaveLogic.ReplacesText(false, true, none));
            Assert.Contains("in slot 1, 27.",
                SaveLogic.ReplacesText(false, false, new[] { 0, 26 }));
            Assert.Contains("could not be checked",
                SaveLogic.ReplacesText(false, false, null));
        }

        [Fact]
        public void OverwritingAnotherInv_DropsItsEnderChest()
        {
            using (var tabs = new TabControl())
            {
                string inv = At("kit.inv");
                TabLogic.Save(Open(tabs, Put("a.dat", WithShield())), inv);
                NbtTag source = NbtSamples.Player(FormatEra.B);
                source["EnderItems"] = NbtSamples.ItemList();
                Page page = Open(tabs, Put("b.dat", source));

                Assert.Equal(SaveStatus.Saved, TabLogic.Save(page, inv).Status);
                Assert.Empty(SlotsOf(inv, "EnderItems"));
                Assert.DoesNotContain((byte)150, SlotsOf(inv, "Inventory"));
            }
        }

        [Fact]
        public void EnderItem_OfAnOlderVersionsMissingThing_IsRefusedOnSave()
        {
            using (var tabs = new TabControl())
            {
                NbtTag source = NbtSamples.Player(FormatEra.B);
                source["EnderItems"] = NbtSamples.ItemList(NbtTag.CreateCompound(
                    "id", "minecraft:purple_shulker_box", "Count", (byte)1,
                    "Slot", (byte)0, "Damage", (short)0));
                Page page = Open(tabs, Put("a.dat", source));
                NbtTag old = NbtSamples.Player(FormatEra.B);
                old["DataVersion"].Remove();
                string target = Put("b.dat", old);
                byte[] before = File.ReadAllBytes(target);

                SaveResult result = TabLogic.Save(page, target);
                Assert.Equal(SaveStatus.RefusedFormat, result.Status);
                Assert.Contains("Ender 0:", result.Message);
                Assert.Equal(before, File.ReadAllBytes(target));
            }
        }

        [Fact]
        public void Filling_CreatesNoWindow()
        {
            // A window that accepts drops can only be made on a single-threaded apartment;
            // making one while a tab is filled crashed the tests.
            using (var page = new Page())
            {
                page.Adapter = EraBAdapter.For(1343);
                Assert.False(page.slots[150].IsHandleCreated);
                Assert.False(page.IsHandleCreated);
            }
        }

        [Fact]
        public void OffhandSlot_IsVisibleOnceThePageHasItsWindow()
        {
            OnStaThread(() =>
            {
                using (var page = new Page())
                {
                    page.Adapter = EraBAdapter.For(1343);
                    page.CreateControl();
                    page.Controls.OfType<GroupBox>().Single().CreateControl();
                    Assert.True(page.slots[150].Visible);
                    ItemSlot offhand = page.slots[150];
                    page.Adapter = EraBAdapter.For(null);
                    Assert.False(offhand.Visible);
                    page.Adapter = EraBAdapter.For(1343);
                    Assert.True(offhand.Visible);
                }
            });
        }

        /// <summary>Runs a test body that needs windows.</summary>
        static void OnStaThread(Action body)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Fact]
        public void DraggingOverAnInnerHeader_SwitchesTheView()
        {
            OnStaThread(() =>
            {
                using (var page = new Page())
                {
                    TabControl views = page.Controls.OfType<GroupBox>().Single()
                        .Controls.OfType<TabControl>().Single();
                    Rectangle header = views.GetTabRect(1);
                    var point = new Point(header.X + header.Width / 2,
                        header.Y + header.Height / 2);
                    page.HoverView(point, null);
                    Assert.Equal(0, views.SelectedIndex);
                    page.HoverView(point, new object());
                    Assert.Equal(1, views.SelectedIndex);
                }
            });
        }
    }
}
