using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace INVedit.Tests
{
	/// <summary>The numeric id to 1.8-1.12 registry name map of include/legacy-ids.txt.</summary>
	[Collection("GlobalState")]
	public class LegacyIdTests
	{
		/// <summary>The loaded map.</summary>
		static Data.LegacyIdMap Map
		{
			get { TestData.Ensure(); return Data.legacyIds; }
		}

		/// <summary>Translating to a name and back gives the same id for every item.</summary>
		[Fact]
		public void Map_IsOneToOne()
		{
			List<Data.LegacyId> items = Map.Entries.Where(e => e.hasItem).ToList();
			Assert.Equal(items.Count, items.Select(e => e.name).Distinct().Count());
			foreach (Data.LegacyId entry in items)
			{
				string name, id;
				Assert.True(Map.TryGetName(entry.id, out name));
				Assert.True(Map.TryGetId(name, out id));
				Assert.Equal(entry.id, id);
			}
		}

		/// <summary>Every name has the "minecraft:" namespace.</summary>
		[Fact]
		public void Map_EveryNameIsNamespaced()
		{
			Assert.NotEmpty(Map.Entries);
			Assert.All(Map.Entries, e => Assert.Matches("^minecraft:[a-z0-9_]+$", e.name));
		}

		/// <summary>Every items.txt id has an entry, and the map holds nothing else.</summary>
		[Fact]
		public void Map_CoversExactlyTheItemTable()
		{
			string[] mapped = Map.Entries.Select(e => e.id).OrderBy(s => s).ToArray();
			Assert.Equal(Data.items.Keys.OrderBy(s => s).ToArray(), mapped);
		}

		/// <summary>Ids found in the test worlds translate both ways.</summary>
		[Theory]
		[InlineData("1", "minecraft:stone")]
		[InlineData("257", "minecraft:iron_pickaxe")]
		[InlineData("264", "minecraft:diamond")]
		[InlineData("276", "minecraft:diamond_sword")]
		[InlineData("306", "minecraft:iron_helmet")]
		[InlineData("307", "minecraft:iron_chestplate")]
		[InlineData("308", "minecraft:iron_leggings")]
		[InlineData("309", "minecraft:iron_boots")]
		[InlineData("387", "minecraft:written_book")]
		[InlineData("397", "minecraft:skull")]
		public void Map_FixtureIds(string id, string expected)
		{
			string name, back;
			Assert.True(Map.TryGetName(id, out name));
			Assert.Equal(expected, name);
			Assert.True(Map.TryGetId(expected, out back));
			Assert.Equal(id, back);
		}

		/// <summary>A block and an item share a name; the name means the item.</summary>
		[Theory]
		[InlineData("26", "355", "minecraft:bed")]
		[InlineData("83", "338", "minecraft:reeds")]
		[InlineData("115", "372", "minecraft:nether_wart")]
		[InlineData("117", "379", "minecraft:brewing_stand")]
		[InlineData("118", "380", "minecraft:cauldron")]
		[InlineData("140", "390", "minecraft:flower_pot")]
		[InlineData("144", "397", "minecraft:skull")]
		public void Map_SharedName_BelongsToTheItem(string block, string item, string name)
		{
			string found, id;
			Assert.False(Map.TryGetName(block, out found));
			Assert.True(Map.TryGetId(name, out id));
			Assert.Equal(item, id);
		}

		/// <summary>The six later enchantments are complete and not offered for 1.7.</summary>
		[Fact]
		public void EraBEnchantments_AreKeptApartFromThe17Ones()
		{
			Assert.Equal(new[] { "10", "22", "70", "71", "8", "9" },
				Map.eraBEnchantments.Keys.OrderBy(s => s, StringComparer.Ordinal).ToArray());
			foreach (Data.Enchantment e in Map.eraBEnchantments.Values)
			{
				Assert.False(Data.enchantments.ContainsKey(e.id));
				Assert.True(e.max > 0);
				Assert.All(e.items, i => Assert.True(Data.items.ContainsKey(i), i));
			}
			// The continued lines of a long list are all read.
			Assert.Contains("403", Map.eraBEnchantments["70"].items);
		}

		/// <summary>The build copies the file beside the exe, where Data.Init looks.</summary>
		[Fact]
		public void File_IsCopiedToTheOutput()
		{
			Assert.True(File.Exists(Path.Combine(
				AppDomain.CurrentDomain.BaseDirectory, Data.LegacyIdsFile)));
		}

		/// <summary>A bad line is refused and nothing stays loaded.</summary>
		[Theory]
		[InlineData("1 stone")]
		[InlineData("x minecraft:stone")]
		[InlineData("1 minecraft:stone ?")]
		[InlineData("1 minecraft:stone\n1 minecraft:dirt")]
		[InlineData("1 minecraft:stone\n2 minecraft:stone")]
		[InlineData("+ 8 Depth_Strider 3 B 999")]
		[InlineData("1 minecraft:stone\n+ abc X 3 B 1")]
		[InlineData("1 minecraft:stone\n+ -1 X 3 B 1")]
		[InlineData("1 minecraft:stone\n+ 8 X 0 B 1")]
		[InlineData("1 minecraft:stone\n+ 8 X -2 B 1")]
		[InlineData("1 minecraft:stone\n+ 8 X 3 B ,,")]
		public void Load_InvalidText_ThrowsAndLeavesTheMapEmpty(string text)
		{
			var map = new Data.LegacyIdMap();
			Assert.Throws<DataException>(() => map.Load(text.Split('\n')));
			Assert.Empty(map.Entries);
		}
	}
}
