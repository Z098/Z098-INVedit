using System.Collections.Generic;
using System.IO;
using System.Linq;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
	/// <summary>
	/// Item ids in the 1.7 format: new items store TAG_Short (1.1.0 wrote TAG_String) and
	/// saving repairs the digit-only text ids that 1.1.0 left in files.
	/// </summary>
	[Collection("GlobalState")]
	public class ItemIdTypeTests
	{
		/// <summary>A slot holding an item whose id tag has exactly the given value.</summary>
		static ItemSlot Slot(byte number, object id)
		{
			TestData.Ensure();
			NbtTag tag = NbtTag.CreateCompound(
				"id", id, "Count", (byte)1, "Slot", number, "Damage", (short)0);
			return new ItemSlot(number) { Item = new Item(tag) };
		}

		/// <summary>Wraps slots in the dictionary that InventoryHarness.Save takes.</summary>
		static Dictionary<byte, ItemSlot> Slots(params ItemSlot[] slots)
		{
			return slots.Select((s, i) => new { s, i }).ToDictionary(p => (byte)p.i, p => p.s);
		}

		/// <summary>The bug: an item created from a text id, as the item list does.</summary>
		[Theory]
		[InlineData("276", (short)276)]
		[InlineData("1", (short)1)]
		[InlineData("9999", (short)9999)]
		[InlineData("-5", (short)-5)]
		public void NewItem_NumericId_IsShort(string id, short expected)
		{
			TestData.Ensure();
			Item item = new Item(id, 1, 0, 0);
			Assert.Equal(NbtTagType.Short, item.tag["id"].Type);
			Assert.Equal(expected, (short)item.tag["id"]);
			Assert.Equal(id, item.ID);
		}

		[Theory]
		[InlineData("minecraft:stone")]
		[InlineData("99999")]
		public void NewItem_OtherId_StaysString(string id)
		{
			Item item = new Item(id);
			Assert.Equal(NbtTagType.String, item.tag["id"].Type);
			Assert.Equal(id, item.ID);
		}

		[Fact]
		public void NewItem_KnownId_IsStillRecognised()
		{
			TestData.Ensure();
			Assert.True(new Item("276").Known);
		}

		/// <summary>Every id in items.txt must give a TAG_Short when picked.</summary>
		[Fact]
		public void NewItem_EveryListedId_IsShort()
		{
			TestData.Ensure();
			foreach (string id in Data.items.Keys)
				Assert.Equal(NbtTagType.Short, new Item(id).tag["id"].Type);
		}

		[Fact]
		public void Save_ConvertsOnlyDigitTextIds_AndCountsThem()
		{
			Dictionary<byte, ItemSlot> slots = Slots(
				Slot(0, "276"), Slot(1, "minecraft:stone"), Slot(2, (short)1), Slot(3, "3"),
				Slot(4, "-5"), Slot(5, " 7"), Slot(6, "99999"));
			NbtTag player = NbtTag.CreateCompound();

			Assert.Equal(2, InventoryHarness.Save(player, slots));

			NbtTag list = player["Inventory"];
			Assert.Equal(NbtTagType.Short, list[0]["id"].Type);
			Assert.Equal((short)276, (short)list[0]["id"]);
			Assert.Equal("minecraft:stone", (string)list[1]["id"]);
			Assert.Equal(NbtTagType.String, list[1]["id"].Type);
			Assert.Equal(NbtTagType.Short, list[2]["id"].Type);
			Assert.Equal((short)3, (short)list[3]["id"]);
			Assert.Equal(NbtTagType.String, list[4]["id"].Type);
			Assert.Equal(NbtTagType.String, list[5]["id"].Type);
			Assert.Equal(NbtTagType.String, list[6]["id"].Type);
		}

		/// <summary>The tab is only changed once the file has been written.</summary>
		[Fact]
		public void Save_LeavesSlotItems_UntilFixStringIds()
		{
			Dictionary<byte, ItemSlot> slots = Slots(Slot(0, "276"));
			NbtTag player = NbtTag.CreateCompound();

			Assert.Equal(1, InventoryHarness.Save(player, slots));
			Assert.Equal(NbtTagType.String, slots[0].Item.tag["id"].Type);
			Assert.Equal(1, InventoryHarness.Save(player, slots));

			InventoryHarness.FixStringIds(slots);
			Assert.Equal(NbtTagType.Short, slots[0].Item.tag["id"].Type);
			Assert.Equal(0, InventoryHarness.Save(player, slots));
		}

		/// <summary>A file written by 1.1.0 is repaired through a real write and read.</summary>
		[Theory]
		[InlineData(".inv")]
		[InlineData(".dat")]
		public void Save_RepairsFileOnDisk(string extension)
		{
			string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + extension);
			try
			{
				NbtTag bad = NbtTag.CreateCompound(
					"id", "276", "Count", (byte)1, "Slot", (byte)0, "Damage", (short)0);
				NbtTag list = NbtTag.CreateList(NbtTagType.Compound);
				list.Add(bad);
				NbtTag.CreateCompound("Inventory", list).Save(path);

				NbtTag root = NbtTag.Load(path);
				Dictionary<byte, ItemSlot> slots = Slots(new ItemSlot(0));
				InventoryHarness.Load(root, slots);
				Assert.Equal(1, InventoryHarness.Save(root, slots));
				root.Save(path);

				NbtTag id = NbtTag.Load(path)["Inventory"][0]["id"];
				Assert.Equal(NbtTagType.Short, id.Type);
				Assert.Equal((short)276, (short)id);
			}
			finally { File.Delete(path); }
		}

		[Theory]
		[InlineData(1, "1 item id was ")]
		[InlineData(3, "3 item ids were ")]
		public void ConvertedIdsText_StatesTheCount(int count, string start)
		{
			Assert.StartsWith(start, SaveLogic.ConvertedIdsText(count));
		}
	}
}
