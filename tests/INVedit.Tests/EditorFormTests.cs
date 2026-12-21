using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using INVedit.Formats;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
	/// <summary>Loads items.txt once for all tests that need the item and enchantment tables.</summary>
	internal static class TestData
	{
		static readonly object Lock = new object();
		static bool loaded;

		public static void Ensure()
		{
			lock (Lock)
			{
				if (loaded) return;
				string old = Directory.GetCurrentDirectory();
				string dir = AppDomain.CurrentDomain.BaseDirectory;
				Directory.SetCurrentDirectory(dir);
				try
				{
					Data.Headless = true;
					Data.Init(Path.Combine(dir, "items.txt"));
				}
				finally { Data.Headless = false; Directory.SetCurrentDirectory(old); }
				loaded = true;
			}
		}

		/// <summary>A 1.7-format item: numeric (TAG_Short) id, as real 1.7 files store it.</summary>
		public static ItemSlot Slot(short id, params object[] extra)
		{
			NbtTag tag = NbtTag.CreateCompound("id", id, "Count", (byte)1, "Slot", (byte)0, "Damage", (short)0);
			if (extra.Length > 0) tag.Add("tag", NbtTag.CreateCompound(extra));
			return new ItemSlot(0) { Item = new Item(tag) };
		}

		/// <summary>A 1.8 to 1.12 item of the given DataVersion (null for 1.8).</summary>
		public static ItemSlot SlotB(string id, long? version, params object[] extra)
		{
			NbtTag tag = NbtTag.CreateCompound(
				"id", id, "Count", (byte)1, "Slot", (byte)0, "Damage", (short)0);
			if (extra.Length > 0) tag.Add("tag", NbtTag.CreateCompound(extra));
			return new ItemSlot(0) { Item = new Item(tag, EraBAdapter.For(version)) };
		}

		/// <summary>A list of strings, as book pages and lore are stored.</summary>
		public static NbtTag Strings(params string[] values)
		{
			NbtTag list = NbtTag.CreateList(NbtTagType.String);
			foreach (string value in values) list.Add((object)value);
			return list;
		}

		public static T Find<T>(Form f, string name) where T : Control
		{
			return (T)f.Controls.Find(name, true)[0];
		}
	}


	[Collection("GlobalState")]
	public class EnchantFormTests
	{
		[Fact]
		public void Update_ShowsApplicableEnchantmentsWithoutUnsafeBox()
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				ItemSlot slot = TestData.Slot(276); // diamond sword, 1.7 numeric id
				form.Update(slot);
				var boxName = TestData.Find<ComboBox>(form, "boxName");
				Assert.True(boxName.Enabled);
				Assert.Contains(boxName.Items.Cast<Data.Enchantment>(), e => e.name == "Sharpness");
				Assert.DoesNotContain(boxName.Items.Cast<Data.Enchantment>(), e => e.name == "Power");
			}
		}

		[Fact]
		public void Update_ListsExistingEnchantmentsWithNames()
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				NbtTag ench = NbtTag.CreateList(NbtTagType.Compound);
				ench.Add(NbtTag.CreateCompound("id", (short)16, "lvl", (short)3));
				ItemSlot slot = TestData.Slot(276, "ench", ench);
				form.Update(slot);
				var list = TestData.Find<ListView>(form, "boxEnchantments");
				Assert.Single(list.Items);
				Assert.Equal("Sharpness", list.Items[0].SubItems[0].Text);
				Assert.Equal("3", list.Items[0].SubItems[1].Text);
			}
		}

		[Fact]
		public void IdText_IsThePlainValueNotTheTagDump()
		{
			NbtTag t = NbtTag.CreateCompound("id", (short)16);
			Assert.Equal("16", EnchantLogic.IdText(t["id"]));
		}

		[Fact]
		public void SetLevel_WritesShortIdAndUpdatesExistingEntryWithoutDuplicates()
		{
			TestData.Ensure();
			Item item = TestData.Slot(276).Item;
			Data.Enchantment sharp = Data.enchantments["16"];
			EnchantLogic.SetLevel(item, sharp, 2);
			EnchantLogic.SetLevel(item, sharp, 4);
			NbtTag list = item.tag["tag"]["ench"];
			Assert.Equal(1, list.Count);
			Assert.Equal(NbtTagType.Short, list[0]["id"].Type);
			Assert.Equal((short)16, (short)list[0]["id"]);
			Assert.Equal((short)4, (short)list[0]["lvl"]);
			EnchantLogic.SetLevel(item, sharp, 0);
			Assert.False(item.tag.Contains("tag"));
		}
	}

	[Collection("GlobalState")]
	public class BookFormTests
	{
		static ItemSlot Writable()
		{
			return TestData.Slot(386, "pages", MakePages("hello"));
		}

		static NbtTag MakePages(string text)
		{
			NbtTag pages = NbtTag.CreateList(NbtTagType.String);
			pages.Add(text);
			return pages;
		}

		[Fact]
		public void SignedCheckbox_IsANormalCheckbox()
		{
			using (var form = new EditForm())
				Assert.Equal(Appearance.Normal, TestData.Find<CheckBox>(form, "boxSigned").Appearance);
		}

		[Fact]
		public void CheckingSigned_EnablesTitleAndAuthor_AndKeepsIdAShort()
		{
			TestData.Ensure();
			using (var form = new EditForm())
			{
				ItemSlot slot = Writable();
				form.Update(slot);
				var signed = TestData.Find<CheckBox>(form, "boxSigned");
				var title = TestData.Find<TextBox>(form, "boxTitle");
				var author = TestData.Find<TextBox>(form, "boxAuthor");
				Assert.False(title.Enabled);
				signed.Checked = true;
				Assert.True(title.Enabled);
				Assert.True(author.Enabled);
				Assert.Equal(NbtTagType.Short, slot.Item.tag["id"].Type);
				Assert.Equal((short)387, (short)slot.Item.tag["id"]);
				// simulate the owner window refreshing the form after the change
				form.Update(slot);
				Assert.True(title.Enabled);
				Assert.True(signed.Checked);
			}
		}

		[Fact]
		public void Unsign_KeepsTextVisibleAndResignWritesItBack()
		{
			TestData.Ensure();
			using (var form = new EditForm())
			{
				ItemSlot slot = Writable();
				form.Update(slot);
				var signed = TestData.Find<CheckBox>(form, "boxSigned");
				var title = TestData.Find<TextBox>(form, "boxTitle");
				var author = TestData.Find<TextBox>(form, "boxAuthor");
				signed.Checked = true;
				title.Text = "My Book";
				author.Text = "Me";
				Assert.Equal("My Book", (string)slot.Item.tag["tag"]["title"]);

				signed.Checked = false;
				Assert.Equal("My Book", title.Text);
				Assert.Equal("Me", author.Text);
				Assert.False(title.Enabled);
				Assert.False(slot.Item.tag["tag"].Contains("title"));
				Assert.Equal((short)386, (short)slot.Item.tag["id"]);

				signed.Checked = true;
				Assert.Equal("My Book", (string)slot.Item.tag["tag"]["title"]);
				Assert.Equal("Me", (string)slot.Item.tag["tag"]["author"]);
				Assert.True(title.Enabled);
			}
		}

		[Fact]
		public void ItemId_Setter_KeepsTheStoredType()
		{
			Item s = TestData.Slot(386).Item;
			s.ID = "387";
			Assert.Equal(NbtTagType.Short, s.tag["id"].Type);
			Assert.Equal((short)387, (short)s.tag["id"]);

			Item str = new Item(NbtTag.CreateCompound("id", "386"));
			str.ID = "387";
			Assert.Equal(NbtTagType.String, str.tag["id"].Type);
			Assert.Equal("387", str.ID);
		}
	}

	/// <summary>Reproductions of the v1.1.0 editor crashes and the rules for both eras.
	/// </summary>
	[Collection("GlobalState")]
	public class EraEditorTests
	{
		/// <summary>An enchantment list with one Int entry, as commands write it.</summary>
		static NbtTag IntEnch(int id, int level)
		{
			NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
			list.Add((object)NbtTag.CreateCompound("id", id, "lvl", level));
			return list;
		}

		/// <summary>Picks an enchantment in the name box.</summary>
		static void Choose(EnchantForm form, string name)
		{
			var box = TestData.Find<ComboBox>(form, "boxName");
			box.SelectedItem = box.Items.Cast<Data.Enchantment>().Single(e => e.name == name);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void Enchant_IntLevel_IsShownAndKeepsItsType(bool eraB)
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				ItemSlot slot = eraB
					? TestData.SlotB("minecraft:diamond_sword", 1343, "ench", IntEnch(16, 3))
					: TestData.Slot(276, "ench", IntEnch(16, 3));
				form.Update(slot);
				var list = TestData.Find<ListView>(form, "boxEnchantments");
				Assert.Equal("3", list.Items[0].SubItems[1].Text);
				Choose(form, "Sharpness");
				TestData.Find<NumericUpDown>(form, "editLevel").Value = 4;
				NbtTag entry = slot.Item.tag["tag"]["ench"][0];
				Assert.Equal(NbtTagType.Int, entry["lvl"].Type);
				Assert.Equal(4, (int)entry["lvl"]);
				Assert.Equal(NbtTagType.Int, entry["id"].Type);
			}
		}

		[Fact]
		public void Enchant_HugeIntLevel_IsShownReadOnlyAndUnchanged()
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				ItemSlot slot = TestData.Slot(276, "ench", IntEnch(16, 100000));
				form.Update(slot);
				Choose(form, "Sharpness");
				Assert.False(TestData.Find<NumericUpDown>(form, "editLevel").Enabled);
				form.Update(null);
				Assert.Equal(100000, (int)slot.Item.tag["tag"]["ench"][0]["lvl"]);
			}
		}

		[Theory]
		[InlineData(null, false)]
		[InlineData(1343L, true)]
		public void Enchant_BOnlyEnchantments_FollowTheDataVersion(long? version, bool mending)
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				var box = TestData.Find<ComboBox>(form, "boxName");
				form.Update(TestData.SlotB("minecraft:diamond_boots", version));
				var names = box.Items.Cast<Data.Enchantment>().Select(e => e.name).ToList();
				Assert.Contains("Depth Strider", names);
				Assert.Equal(mending, names.Contains("Mending"));
				form.Update(TestData.Slot(313));
				Assert.DoesNotContain("Depth Strider",
					box.Items.Cast<Data.Enchantment>().Select(e => e.name));
			}
		}

		[Fact]
		public void Enchant_AddsToAnEmptyByteList()
		{
			TestData.Ensure();
			Item item = TestData.Slot(276, "ench", NbtTag.CreateList(NbtTagType.Byte)).Item;
			EnchantLogic.SetLevel(item, Data.enchantments["16"], 1);
			Assert.Equal(NbtTagType.Compound, item.tag["tag"]["ench"].ListType);
		}

		[Fact]
		public void Enchant_TickingAllowWithNothingSelected_FillsTheList()
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				form.Update(TestData.Slot(1));
				var box = TestData.Find<ComboBox>(form, "boxName");
				var allow = TestData.Find<CheckBox>(form, "boxAllow");
				Assert.False(box.Enabled);
				allow.Checked = true;
				Assert.True(box.Enabled);
				Assert.NotEmpty(box.Items);
				allow.Checked = false;
				Assert.False(box.Enabled);
				Assert.Empty(box.Items);
			}
		}

		[Fact]
		public void Enchant_DeleteKeyRemovesAHugeNegativeLevel()
		{
			TestData.Ensure();
			using (var form = new EnchantForm())
			{
				ItemSlot slot = TestData.Slot(276, "ench", IntEnch(16, -100000));
				form.Update(slot);
				Choose(form, "Sharpness");
				typeof(EnchantForm).GetMethod("BoxEnchantmentsKeyDown",
						System.Reflection.BindingFlags.Instance
						| System.Reflection.BindingFlags.NonPublic)
					.Invoke(form, new object[] { form, new KeyEventArgs(Keys.Delete) });
				Assert.False(slot.Item.tag.Contains("tag"));
			}
		}

		[Fact]
		public void SetLevel_SkipsEntriesWithoutIdAndLeavesANonListAlone()
		{
			TestData.Ensure();
			NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
			list.Add((object)NbtTag.CreateCompound("lvl", (short)1));
			Item item = TestData.Slot(276, "ench", list).Item;
			EnchantLogic.SetLevel(item, Data.enchantments["16"], 2);
			Assert.Equal(2, item.tag["tag"]["ench"].Count);

			item = TestData.Slot(276, "ench", 5).Item;
			NbtTag before = item.tag.Clone();
			Assert.Null(EnchantLogic.SetLevel(item, Data.enchantments["16"], 2));
			Assert.True(NbtCompare.AreEqual(before, item.tag));
		}

		[Theory]
		[InlineData("tag")]
		[InlineData("pages")]
		public void SetSigned_DamagedShapeChangesNothing(string damaged)
		{
			TestData.Ensure();
			Item item = damaged == "pages"
				? TestData.Slot(386, "pages", 5).Item
				: new Item(NbtTag.CreateCompound("id", (short)386, "tag", 5));
			NbtTag before = item.tag.Clone();
			Assert.False(BookLogic.SetSigned(item, true, "T", "A"));
			Assert.True(NbtCompare.AreEqual(before, item.tag));
		}

		[Fact]
		public void Head_CompoundOwner_IsReadOnlyUntilConfirmed()
		{
			TestData.Ensure();
			var saved = ItemDataForm.Confirm;
			try
			{
				bool answer = false;
				ItemDataForm.Confirm = (owner, text) => answer;
				using (var form = new ItemDataForm())
				{
					ItemSlot slot = TestData.Slot(397, "SkullOwner",
						NbtTag.CreateCompound("Name", "Alex", "Id", "x"));
					NbtTag before = slot.Item.tag.Clone();
					form.Update(slot);
					var box = TestData.Find<TextBox>(form, "boxPlayer");
					Assert.Equal("Alex", box.Text);
					Assert.True(box.ReadOnly);
					form.UnlockOwner();
					Assert.True(box.ReadOnly);
					Assert.True(NbtCompare.AreEqual(before, slot.Item.tag));
					answer = true;
					form.UnlockOwner();
					Assert.False(box.ReadOnly);
					box.Text = "Steve";
					Assert.Equal(NbtTagType.String, slot.Item.tag["tag"]["SkullOwner"].Type);
					Assert.Equal("Steve", slot.Item.SkullOwner);
				}
			}
			finally { ItemDataForm.Confirm = saved; }
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void SelectingItems_AddsNoKeys(bool eraB)
		{
			TestData.Ensure();
			ItemSlot[] slots = eraB
				? new[] { TestData.SlotB("minecraft:writable_book", 1343),
					TestData.SlotB("minecraft:written_book", null),
					TestData.SlotB("minecraft:leather_helmet", 1343),
					TestData.SlotB("minecraft:skull", 1343) }
				: new[] { TestData.Slot(386), TestData.Slot(387), TestData.Slot(298),
					TestData.Slot(397) };
			using (var book = new EditForm())
			using (var data = new ItemDataForm())
			using (var enchant = new EnchantForm())
				foreach (ItemSlot slot in slots)
				{
					NbtTag before = slot.Item.tag.Clone();
					book.Update(slot);
					data.Update(slot);
					enchant.Update(slot);
					Assert.Null(NbtCompare.FirstDifference(before, slot.Item.tag));
				}
		}

		[Fact]
		public void Book_EraB_ShowsDecodedTextAndWritesJsonOnlyWhenSigned()
		{
			TestData.Ensure();
			using (var form = new EditForm())
			{
				ItemSlot slot = TestData.SlotB("minecraft:written_book", 1343,
					"pages", TestData.Strings("{\"text\":\"hi\"}"), "title", "T",
					"author", "A");
				form.Update(slot);
				var text = TestData.Find<TextBox>(form, "boxText");
				Assert.Equal("hi", text.Text);
				text.Text = "bye";
				Assert.Equal("\"bye\"", (string)slot.Item.tag["tag"]["pages"][0]);
				TestData.Find<CheckBox>(form, "boxSigned").Checked = false;
				Assert.Equal("bye", (string)slot.Item.tag["tag"]["pages"][0]);
				Assert.Equal("minecraft:writable_book", slot.Item.ID);
			}
		}

		[Fact]
		public void Book_EraB_FormattedPageIsReadOnlyAndUnsigningIsRefused()
		{
			TestData.Ensure();
			var saved = EditForm.ShowMessage;
			try
			{
				string message = null;
				EditForm.ShowMessage = (owner, m) => message = m;
				using (var form = new EditForm())
				{
					ItemSlot slot = TestData.SlotB("minecraft:written_book", 1343, "pages",
						TestData.Strings("{\"text\":\"hi\",\"color\":\"red\"}"));
					NbtTag before = slot.Item.tag.Clone();
					form.Update(slot);
					Assert.True(TestData.Find<TextBox>(form, "boxText").ReadOnly);
					var signed = TestData.Find<CheckBox>(form, "boxSigned");
					signed.Checked = false;
					Assert.True(signed.Checked);
					Assert.NotNull(message);
					Assert.True(NbtCompare.AreEqual(before, slot.Item.tag));
				}
			}
			finally { EditForm.ShowMessage = saved; }
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void ItemData_WritesNameLoreAndColor_AndRemovesEmptyContainers(bool eraB)
		{
			TestData.Ensure();
			using (var form = new ItemDataForm())
			{
				ItemSlot slot = eraB
					? TestData.SlotB("minecraft:leather_helmet", 1343) : TestData.Slot(298);
				form.Update(slot);
				var name = TestData.Find<TextBox>(form, "boxName");
				var color = TestData.Find<TextBox>(form, "boxColor");
				var lore = TestData.Find<TextBox>(form, "boxLore");
				name.Text = "Hat";
				color.Text = "FF0000";
				lore.Text = "one";
				Assert.Equal("Hat", slot.Item.CustomName);
				Assert.Equal(0xFF0000, slot.Item.Color);
				Assert.Equal(new[] { "one" }, slot.Item.Lore);
				name.Text = "";
				color.Text = "";
				lore.Text = "";
				Assert.False(slot.Item.tag.Contains("tag"));
			}
		}

		[Fact]
		public void AltSplit_OnlyOntoAnIdenticalStackWithRoom()
		{
			TestData.Ensure();
			Item white = TestData.Slot(35).Item, other = white.Clone();
			Assert.True(DragLogic.CanSplitOnto(white, other));
			other.Damage = 14;
			Assert.False(DragLogic.CanSplitOnto(white, other));
			other.Damage = 0;
			other.CustomName = "Named";
			Assert.False(DragLogic.CanSplitOnto(white, other));
			other = white.Clone();
			white.Count = 64;
			Assert.False(DragLogic.CanSplitOnto(white, other));
		}
	}
}
