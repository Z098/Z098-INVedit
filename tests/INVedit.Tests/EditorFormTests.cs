using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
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
}
