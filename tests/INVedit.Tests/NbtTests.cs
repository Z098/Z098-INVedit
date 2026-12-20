using System;
using System.IO;
using System.Linq;
using System.Text;
using Minecraft.NBT;
using Minecraft.Utility;
using Xunit;

namespace INVedit.Tests
{
	public class NbtTests
	{
		// ---- helpers -------------------------------------------------------

		static byte[] B(params int[] values)
		{
			return values.Select(v => (byte)v).ToArray();
		}

		static byte[] Cat(params byte[][] parts)
		{
			return parts.SelectMany(p => p).ToArray();
		}

		/// <summary>Tag header bytes: type, 2-byte length, name (ASCII).</summary>
		static byte[] Hdr(int type, string name)
		{
			return Cat(B(type, 0, name.Length), Encoding.ASCII.GetBytes(name));
		}

		static NbtTag Parse(byte[] data)
		{
			string name;
			return NbtTag.Deserialize(data, out name);
		}

		static NbtTag RoundTrip(NbtTag tag, NbtCompression c = NbtCompression.None)
		{
			return Parse(tag.Serialize("", c));
		}

		static string[] Keys(NbtTag compound)
		{
			return compound.Select(t => t.Name).ToArray();
		}

		static string TempFile()
		{
			return Path.Combine(Path.GetTempPath(), "invedit_test_" + Guid.NewGuid().ToString("N") + ".dat");
		}

		// ---- every tag type ------------------------------------------------

		[Fact]
		public void AllTagTypes_RoundTrip_PreserveValues()
		{
			NbtTag root = NbtTag.CreateCompound(
				"byte", (byte)0xFE,
				"short", (short)-1234,
				"int", 123456789,
				"long", long.MinValue + 7,
				"float", 1.5f,
				"double", -2.25e100,
				"bytes", new byte[] { 0, 1, 255 },
				"string", "hello",
				"list", NbtTag.CreateList(NbtTagType.Int, 1, 2, 3),
				"compound", NbtTag.CreateCompound("inner", (byte)1),
				"ints", new int[] { int.MinValue, 0, int.MaxValue },
				"longs", new long[] { long.MinValue, 0, long.MaxValue });

			foreach (NbtCompression c in Enum.GetValues(typeof(NbtCompression)))
			{
				NbtTag r = RoundTrip(root, c);
				Assert.Equal(NbtTagType.Byte, r["byte"].Type);
				Assert.Equal((byte)0xFE, (byte)r["byte"]);
				Assert.Equal(NbtTagType.Short, r["short"].Type);
				Assert.Equal((short)-1234, (short)r["short"]);
				Assert.Equal(NbtTagType.Int, r["int"].Type);
				Assert.Equal(123456789, (int)r["int"]);
				Assert.Equal(NbtTagType.Long, r["long"].Type);
				Assert.Equal(long.MinValue + 7, (long)r["long"]);
				Assert.Equal(1.5f, (float)r["float"]);
				Assert.Equal(-2.25e100, (double)r["double"]);
				Assert.Equal(new byte[] { 0, 1, 255 }, (byte[])r["bytes"]);
				Assert.Equal("hello", (string)r["string"]);
				Assert.Equal(NbtTagType.List, r["list"].Type);
				Assert.Equal(NbtTagType.Int, r["list"].ListType);
				Assert.Equal(3, r["list"].Count);
				Assert.Equal(2, (int)r["list"][1]);
				Assert.Equal(NbtTagType.Compound, r["compound"].Type);
				Assert.Equal((byte)1, (byte)r["compound"]["inner"]);
				Assert.Equal(NbtTagType.IntArray, r["ints"].Type);
				Assert.Equal(new int[] { int.MinValue, 0, int.MaxValue }, (int[])r["ints"]);
				Assert.Equal(NbtTagType.LongArray, r["longs"].Type);
				Assert.Equal(new long[] { long.MinValue, 0, long.MaxValue }, (long[])r["longs"]);
			}
		}

		[Fact]
		public void LongArray_ReadFromHandBuiltBytes()
		{
			// compound "" { LongArray "l" = [1, -1] }
			byte[] data = Cat(
				B(10, 0, 0),
				Hdr(12, "l"), B(0, 0, 0, 2),
				B(0, 0, 0, 0, 0, 0, 0, 1),
				B(0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF),
				B(0));
			NbtTag r = Parse(data);
			Assert.Equal(NbtTagType.LongArray, r["l"].Type);
			Assert.Equal(new long[] { 1, -1 }, (long[])r["l"]);
			Assert.Equal(data, r.Serialize("", NbtCompression.None));
		}

		[Fact]
		public void EmptyArrays_RoundTrip()
		{
			NbtTag root = NbtTag.CreateCompound(
				"b", new byte[0], "i", new int[0], "l", new long[0]);
			NbtTag r = RoundTrip(root);
			Assert.Empty((byte[])r["b"]);
			Assert.Empty((int[])r["i"]);
			Assert.Empty((long[])r["l"]);
		}

		// ---- lists ---------------------------------------------------------

		[Fact]
		public void ListOfLists_RoundTrip()
		{
			NbtTag outer = NbtTag.CreateList(NbtTagType.List,
				NbtTag.CreateList(NbtTagType.Short, (short)1, (short)2),
				NbtTag.CreateList(NbtTagType.String, "a"));
			NbtTag r = RoundTrip(NbtTag.CreateCompound("o", outer));
			NbtTag list = r["o"];
			Assert.Equal(NbtTagType.List, list.ListType);
			Assert.Equal(2, list.Count);
			Assert.Equal(NbtTagType.Short, list[0].ListType);
			Assert.Equal((short)2, (short)list[0][1]);
			Assert.Equal(NbtTagType.String, list[1].ListType);
			Assert.Equal("a", (string)list[1][0]);
		}

		[Fact]
		public void ListOfIntArrays_RoundTrip()
		{
			NbtTag l = NbtTag.CreateList(NbtTagType.IntArray, new int[] { 1, 2 }, new int[0], new int[] { -5 });
			NbtTag r = RoundTrip(NbtTag.CreateCompound("l", l))["l"];
			Assert.Equal(NbtTagType.IntArray, r.ListType);
			Assert.Equal(3, r.Count);
			Assert.Equal(new int[] { 1, 2 }, (int[])r[0]);
			Assert.Empty((int[])r[1]);
			Assert.Equal(new int[] { -5 }, (int[])r[2]);
		}

		[Fact]
		public void ListOfLongArrays_RoundTrip()
		{
			NbtTag l = NbtTag.CreateList(NbtTagType.LongArray, new long[] { 9L, 10L });
			NbtTag r = RoundTrip(NbtTag.CreateCompound("l", l))["l"];
			Assert.Equal(NbtTagType.LongArray, r.ListType);
			Assert.Equal(new long[] { 9L, 10L }, (long[])r[0]);
		}

		[Fact]
		public void ListOfCompounds_RoundTrip()
		{
			NbtTag l = NbtTag.CreateList(NbtTagType.Compound,
				NbtTag.CreateCompound("a", 1), NbtTag.CreateCompound("b", 2));
			NbtTag r = RoundTrip(NbtTag.CreateCompound("l", l))["l"];
			Assert.Equal(2, r.Count);
			Assert.Equal(1, (int)r[0]["a"]);
			Assert.Equal(2, (int)r[1]["b"]);
		}

		[Fact]
		public void EmptyList_WithEndElementType_KeepsEndType()
		{
			// compound "" { List "e" of End, length 0 }
			byte[] data = Cat(B(10, 0, 0), Hdr(9, "e"), B(0, 0, 0, 0, 0), B(0));
			NbtTag r = Parse(data);
			Assert.Equal(NbtTagType.End, r["e"].ListType);
			Assert.Equal(0, r["e"].Count);
			Assert.Equal(data, r.Serialize("", NbtCompression.None));
		}

		[Fact]
		public void EmptyList_WithOtherElementType_KeepsType()
		{
			NbtTag r = RoundTrip(NbtTag.CreateCompound("e", NbtTag.CreateList(NbtTagType.Compound)));
			Assert.Equal(NbtTagType.Compound, r["e"].ListType);
			Assert.Equal(0, r["e"].Count);
		}

		[Fact]
		public void AddingToEndTypedList_AdoptsItemType()
		{
			NbtTag l = NbtTag.CreateList(NbtTagType.End);
			l.Add(5);
			Assert.Equal(NbtTagType.Int, l.ListType);
			NbtTag r = RoundTrip(NbtTag.CreateCompound("l", l))["l"];
			Assert.Equal(NbtTagType.Int, r.ListType);
			Assert.Equal(5, (int)r[0]);
		}

		[Fact]
		public void NonEmptyListWithEndType_IsRejectedWhenReading()
		{
			// List of End with length 1
			byte[] data = Cat(B(10, 0, 0), Hdr(9, "e"), B(0, 0, 0, 0, 1), B(0));
			Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		// ---- errors --------------------------------------------------------

		[Fact]
		public void UnknownTagType_ThrowsWithOffsetOfTypeByte()
		{
			// Child tag with type 99 starts at offset 3 (after root header).
			byte[] data = Cat(B(10, 0, 0), Hdr(99, "a"), B(0, 0, 0, 1), B(0));
			NbtFormatException ex = Assert.Throws<NbtFormatException>(() => Parse(data));
			Assert.Equal(3, ex.Offset);
		}

		[Fact]
		public void UnknownListElementType_ThrowsWithOffsetOfListTypeByte()
		{
			// root header (3) + list tag type+name (4) = list element type byte at offset 7
			byte[] data = Cat(B(10, 0, 0), Hdr(9, "l"), B(99, 0, 0, 0, 0), B(0));
			NbtFormatException ex = Assert.Throws<NbtFormatException>(() => Parse(data));
			Assert.Equal(7, ex.Offset);
		}

		[Fact]
		public void NbtFormatException_IsAFormatException()
		{
			Assert.True(typeof(FormatException).IsAssignableFrom(typeof(NbtFormatException)));
		}

		[Fact]
		public void TruncatedData_Throws()
		{
			byte[] good = NbtTag.CreateCompound("s", "hello world", "i", 7).Serialize("", NbtCompression.None);
			for (int len = 1; len < good.Length; len++)
			{
				byte[] cut = good.Take(len).ToArray();
				Assert.Throws<NbtFormatException>(() => Parse(cut));
			}
		}

		[Fact]
		public void TruncatedGZip_Throws()
		{
			byte[] good = NbtTag.CreateCompound("s", new string('x', 500)).Serialize("", NbtCompression.GZip);
			byte[] cut = good.Take(good.Length / 2).ToArray();
			Assert.Throws<NbtFormatException>(() => Parse(cut));
		}

		[Fact]
		public void NegativeArrayLength_Throws()
		{
			byte[] data = Cat(B(10, 0, 0), Hdr(7, "b"), B(0xFF, 0xFF, 0xFF, 0xFF), B(0));
			Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		[Fact]
		public void HugeLengthPrefixWithLittleData_ThrowsNbtFormatException()
		{
			byte[] tail = B(1, 2, 3, 4);
			byte[][] cases = {
				Cat(B(10, 0, 0), Hdr(7, "b"), B(0x7F, 0xFF, 0xFF, 0xFF), tail),
				Cat(B(10, 0, 0), Hdr(11, "i"), B(0x1F, 0xFF, 0xFF, 0xFF), tail),
				Cat(B(10, 0, 0), Hdr(12, "l"), B(0x0F, 0xFF, 0xFF, 0xFF), tail),
				Cat(B(10, 0, 0), Hdr(9, "li"), B(3), B(0x7F, 0xFF, 0xFF, 0xFF), tail),
			};
			foreach (byte[] data in cases)
				Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		[Fact]
		public void DuplicateKey_Throws()
		{
			byte[] data = Cat(B(10, 0, 0), Hdr(1, "a"), B(1), Hdr(1, "a"), B(2), B(0));
			Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		[Fact]
		public void NonCompoundRoot_Throws()
		{
			byte[] data = Cat(Hdr(1, ""), B(5));
			Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		[Fact]
		public void TooDeeplyNested_Throws()
		{
			// 600 nested compounds (limit is 512)
			var bytes = new MemoryStream();
			for (int i = 0; i < 600; i++)
			{
				bytes.Write(B(10, 0, 1, 'a'), 0, 4);
			}
			for (int i = 0; i < 601; i++) bytes.WriteByte(0);
			byte[] data = bytes.ToArray();
			// data is 600 nested compounds named 'a' under a root compound
			Assert.Throws<NbtFormatException>(() => Parse(data));
		}

		[Fact]
		public void ReasonableNesting_Works()
		{
			NbtTag inner = NbtTag.CreateCompound("leaf", 1);
			for (int i = 0; i < 100; i++)
				inner = NbtTag.CreateCompound("n", inner);
			NbtTag r = RoundTrip(inner);
			for (int i = 0; i < 100; i++) r = r["n"];
			Assert.Equal(1, (int)r["leaf"]);
		}

		// ---- modified UTF-8 ------------------------------------------------

		[Fact]
		public void ModifiedUtf8_NulIsC080()
		{
			Assert.Equal(B(0xC0, 0x80), ModifiedUtf8.GetBytes("\0"));
			Assert.Equal("\0", ModifiedUtf8.GetString(B(0xC0, 0x80)));
			Assert.Equal(B('a', 0xC0, 0x80, 'b'), ModifiedUtf8.GetBytes("a\0b"));
		}

		[Fact]
		public void ModifiedUtf8_SurrogatePairIsSixBytes()
		{
			string s = char.ConvertFromUtf32(0x1F600); // grinning face
			Assert.Equal(2, s.Length);
			byte[] bytes = ModifiedUtf8.GetBytes(s);
			Assert.Equal(6, bytes.Length);
			// high surrogate D83D, low surrogate DE00, each as 3-byte sequence
			Assert.Equal(B(0xED, 0xA0, 0xBD, 0xED, 0xB8, 0x80), bytes);
			Assert.Equal(s, ModifiedUtf8.GetString(bytes));
			Assert.Equal(6, ModifiedUtf8.GetByteCount(s));
		}

		[Fact]
		public void ModifiedUtf8_NonAscii()
		{
			Assert.Equal(B(0xC3, 0xA9), ModifiedUtf8.GetBytes("\u00E9"));
			Assert.Equal(B(0xE2, 0x82, 0xAC), ModifiedUtf8.GetBytes("\u20AC"));
			string mixed = "caf\u00E9 \u20AC \u4E2D\u6587";
			Assert.Equal(mixed, ModifiedUtf8.GetString(ModifiedUtf8.GetBytes(mixed)));
		}

		[Fact]
		public void ModifiedUtf8_MalformedInput_Throws()
		{
			Assert.Throws<FormatException>(() => ModifiedUtf8.GetString(B(0xC3))); // truncated 2-byte
			Assert.Throws<FormatException>(() => ModifiedUtf8.GetString(B(0xE2, 0x82))); // truncated 3-byte
			Assert.Throws<FormatException>(() => ModifiedUtf8.GetString(B(0x80))); // stray continuation
			Assert.Throws<FormatException>(() => ModifiedUtf8.GetString(B(0xF0, 0x9F, 0x98, 0x80))); // 4-byte form not allowed
		}

		[Fact]
		public void NbtString_MalformedPayload_ThrowsNbtFormatExceptionAtPayloadStart()
		{
			byte[][] payloads = { B(0xF0, 0x9F, 0x98, 0x80), B(0xC3) };
			foreach (byte[] payload in payloads)
			{
				byte[] head = Cat(B(10, 0, 0), Hdr(8, "s"), B(0, payload.Length));
				byte[] data = Cat(head, payload, B(0));
				var ex = Assert.Throws<NbtFormatException>(() => Parse(data));
				Assert.Equal(head.Length, ex.Offset);
			}
		}

		[Fact]
		public void Strings_InNbt_UseModifiedUtf8OnTheWire()
		{
			string s = "a\0" + char.ConvertFromUtf32(0x1F600) + "\u00E9";
			byte[] data = NbtTag.CreateCompound("k", s).Serialize("", NbtCompression.None);
			byte[] expectedPayload = Cat(B('a', 0xC0, 0x80), B(0xED, 0xA0, 0xBD, 0xED, 0xB8, 0x80), B(0xC3, 0xA9));
			byte[] expected = Cat(B(10, 0, 0), Hdr(8, "k"), B(0, expectedPayload.Length), expectedPayload, B(0));
			Assert.Equal(expected, data);
			Assert.Equal(s, (string)Parse(data)["k"]);
		}

		[Fact]
		public void Strings_LengthIsUnsigned16Bit()
		{
			string s = new string('x', 40000); // > 32767, fits in unsigned short
			Assert.Equal(s, (string)RoundTrip(NbtTag.CreateCompound("big", s))["big"]);
		}

		[Fact]
		public void NonAsciiKeysAndRootName_RoundTrip()
		{
			byte[] data = NbtTag.CreateCompound("\u00FCber\u20AC", 1).Serialize("r\u00F6\u00F6t", NbtCompression.None);
			string name;
			NbtTag r = NbtTag.Deserialize(data, out name);
			Assert.Equal("r\u00F6\u00F6t", name);
			Assert.Equal(1, (int)r["\u00FCber\u20AC"]);
		}

		// ---- key order -----------------------------------------------------

		[Fact]
		public void CompoundKeyOrder_PreservedAfterRoundTrip()
		{
			string[] keys = { "zebra", "apple", "mango", "Banana", "_x", "id", "Count", "Slot", "Damage" };
			NbtTag root = NbtTag.CreateCompound();
			for (int i = 0; i < keys.Length; i++) root.Add(keys[i], i);
			Assert.Equal(keys, Keys(root));
			foreach (NbtCompression c in Enum.GetValues(typeof(NbtCompression)))
				Assert.Equal(keys, Keys(RoundTrip(root, c)));
		}

		[Fact]
		public void KeyOrder_ManyKeys_MatchesWireOrder()
		{
			byte[] data = Cat(B(10, 0, 0), Hdr(1, "z"), B(1), Hdr(1, "m"), B(2), Hdr(1, "a"), B(3), B(0));
			NbtTag r = Parse(data);
			Assert.Equal(new[] { "z", "m", "a" }, Keys(r));
			Assert.Equal(data, r.Serialize("", NbtCompression.None));
		}

		[Fact]
		public void ReplacingValueViaIndexer_KeepsPosition()
		{
			NbtTag root = NbtTag.CreateCompound("a", 1, "b", 2, "c", 3);
			root["b"] = NbtTag.Create(99);
			Assert.Equal(new[] { "a", "b", "c" }, Keys(root));
			Assert.Equal(99, (int)root["b"]);
		}

		[Fact]
		public void RenamingTag_KeepsPosition()
		{
			NbtTag root = NbtTag.CreateCompound("a", 1, "b", 2, "c", 3);
			root["b"].Name = "renamed";
			Assert.Equal(new[] { "a", "renamed", "c" }, Keys(root));
			Assert.True(root.Contains("renamed"));
			Assert.False(root.Contains("b"));
			Assert.Equal(2, (int)root["renamed"]);
		}

		[Fact]
		public void RemovingTag_KeepsOrderOfRest()
		{
			NbtTag root = NbtTag.CreateCompound("a", 1, "b", 2, "c", 3);
			root["b"].Remove();
			Assert.Equal(new[] { "a", "c" }, Keys(root));
		}

		// ---- the keys[i] bug ----------------------------------------------

		[Fact]
		public void CreateCompound_WithKeyAndValueArrays_UsesEachKey()
		{
			NbtTag c = NbtTag.CreateCompound(new[] { "one", "two", "three" }, new object[] { 1, 2, 3 });
			Assert.Equal(new[] { "one", "two", "three" }, Keys(c));
			Assert.Equal(1, (int)c["one"]);
			Assert.Equal(2, (int)c["two"]);
			Assert.Equal(3, (int)c["three"]);
		}

		[Fact]
		public void AddKeyArray_ToExistingCompound_UsesEachKey()
		{
			NbtTag c = NbtTag.CreateCompound();
			c.Add(new[] { "x", "y" }, new object[] { "X", "Y" });
			Assert.Equal("X", (string)c["x"]);
			Assert.Equal("Y", (string)c["y"]);
		}

		// ---- truncation / stale bytes -------------------------------------

		[Fact]
		public void Save_SmallerTreeOverLargerFile_LeavesNoStaleBytes()
		{
			string path = TempFile();
			try
			{
				NbtTag big = NbtTag.CreateCompound("blob", new byte[5000]);
				big.Save(path, "", false);
				long bigSize = new FileInfo(path).Length;
				Assert.True(bigSize > 5000);

				NbtTag small = NbtTag.CreateCompound("i", 1);
				small.Save(path, "", false);
				byte[] expected = small.Serialize("", NbtCompression.None);
				byte[] actual = File.ReadAllBytes(path);
				Assert.Equal(expected.Length, actual.Length);
				Assert.Equal(expected, actual);
				Assert.Equal(1, (int)NbtTag.Load(path)["i"]);
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void Save_GZipSmallerOverLarger_ExactSize()
		{
			string path = TempFile();
			try
			{
				// Random bytes do not compress well, so the first file is big.
				byte[] noise = new byte[20000];
				new Random(42).NextBytes(noise);
				NbtTag.CreateCompound("blob", noise).Save(path, "", true);
				NbtTag small = NbtTag.CreateCompound("i", 1);
				small.Save(path, "", true);
				long len = new FileInfo(path).Length;
				Assert.True(len < 200, "file is " + len + " bytes; stale data left behind?");
				Assert.Equal(1, (int)NbtTag.Load(path)["i"]);
			}
			finally { File.Delete(path); }
		}

		// ---- compression detection ----------------------------------------

		[Fact]
		public void Detects_GZip_ZLib_AndNone()
		{
			NbtTag src = NbtTag.CreateCompound("k", "v");
			byte[] gz = src.Serialize("", NbtCompression.GZip);
			byte[] zl = src.Serialize("", NbtCompression.ZLib);
			byte[] raw = src.Serialize("", NbtCompression.None);

			Assert.Equal(0x1F, gz[0]);
			Assert.Equal(0x8B, gz[1]);
			Assert.Equal(0x78, zl[0]);
			Assert.Equal(0, ((zl[0] << 8) | zl[1]) % 31);
			Assert.Equal(10, raw[0]);

			Assert.Equal(NbtCompression.GZip, Parse(gz).LoadedCompression);
			Assert.Equal(NbtCompression.ZLib, Parse(zl).LoadedCompression);
			Assert.Equal(NbtCompression.None, Parse(raw).LoadedCompression);
			foreach (byte[] d in new[] { gz, zl, raw })
				Assert.Equal("v", (string)Parse(d)["k"]);
		}

		[Fact]
		public void ZLib_HasValidAdler32Trailer()
		{
			NbtTag src = NbtTag.CreateCompound("k", new string('a', 1000));
			byte[] raw = src.Serialize("", NbtCompression.None);
			byte[] zl = src.Serialize("", NbtCompression.ZLib);
			uint a = 1, b = 0;
			foreach (byte x in raw) { a = (a + x) % 65521; b = (b + a) % 65521; }
			uint adler = (b << 16) | a;
			int n = zl.Length;
			uint stored = ((uint)zl[n - 4] << 24) | ((uint)zl[n - 3] << 16) | ((uint)zl[n - 2] << 8) | zl[n - 1];
			Assert.Equal(adler, stored);
		}

		[Fact]
		public void Load_ReadsEachCompressionFromDisk_AndResavesInSameCompression()
		{
			NbtTag src = NbtTag.CreateCompound("k", "v", "n", 5);
			foreach (NbtCompression c in Enum.GetValues(typeof(NbtCompression)))
			{
				string path = TempFile();
				try
				{
					File.WriteAllBytes(path, src.Serialize("", c));
					NbtTag loaded = NbtTag.Load(path);
					Assert.Equal(c, loaded.LoadedCompression);
					loaded["n"].Value = 6;
					loaded.Save(path);
					byte[] saved = File.ReadAllBytes(path);
					Assert.Equal(c, Parse(saved).LoadedCompression);
					Assert.Equal(6, (int)Parse(saved)["n"]);
				}
				finally { File.Delete(path); }
			}
		}

		[Fact]
		public void Save_WithExplicitCompress_OverridesLoadedCompression()
		{
			string path = TempFile();
			try
			{
				File.WriteAllBytes(path, NbtTag.CreateCompound("k", 1).Serialize("", NbtCompression.None));
				NbtTag loaded = NbtTag.Load(path);
				loaded.Save(path, "", true);
				Assert.Equal(NbtCompression.GZip, Parse(File.ReadAllBytes(path)).LoadedCompression);
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void Save_OfNewTree_DefaultsToGZip()
		{
			string path = TempFile();
			try
			{
				NbtTag.CreateCompound("k", 1).Save(path);
				byte[] b = File.ReadAllBytes(path);
				Assert.Equal(0x1F, b[0]);
				Assert.Equal(0x8B, b[1]);
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void Read_FromStream_DetectsCompression()
		{
			byte[] zl = NbtTag.CreateCompound("k", 3).Serialize("", NbtCompression.ZLib);
			NbtTag r = NbtTag.Read(new MemoryStream(zl));
			Assert.Equal(3, (int)r["k"]);
			Assert.Equal(NbtCompression.ZLib, r.LoadedCompression);
		}

		[Fact]
		public void OldCompressedFlag_IsIgnored()
		{
			string path = TempFile();
			try
			{
				File.WriteAllBytes(path, NbtTag.CreateCompound("k", 1).Serialize("", NbtCompression.GZip));
				Assert.Equal(1, (int)NbtTag.Load(path, false)["k"]);
				File.WriteAllBytes(path, NbtTag.CreateCompound("k", 2).Serialize("", NbtCompression.None));
				Assert.Equal(2, (int)NbtTag.Load(path, true)["k"]);
			}
			finally { File.Delete(path); }
		}

		// ---- byte-identical round trip ------------------------------------

		[Fact]
		public void HandBuiltTree_RoundTripsByteIdentical()
		{
			byte[] data = Cat(
				B(10, 0, 4), Encoding.ASCII.GetBytes("Data"),
				Hdr(1, "b"), B(0x7F),
				Hdr(2, "s"), B(0x80, 0x00),
				Hdr(3, "i"), B(0xDE, 0xAD, 0xBE, 0xEF),
				Hdr(4, "l"), B(0, 0, 0, 0, 0, 0, 1, 0),
				Hdr(5, "f"), B(0x3F, 0xC0, 0, 0),
				Hdr(6, "d"), B(0x40, 0x04, 0, 0, 0, 0, 0, 0),
				Hdr(7, "ba"), B(0, 0, 0, 3, 1, 2, 3),
				Hdr(8, "st"), B(0, 3, 'a', 0xC0, 0x80),
				Hdr(9, "li"), B(3, 0, 0, 0, 2), B(0, 0, 0, 1), B(0, 0, 0, 2),
				Hdr(9, "ll"), B(9, 0, 0, 0, 1), B(1, 0, 0, 0, 1), B(0x55),
				Hdr(9, "lc"), B(10, 0, 0, 0, 2), Hdr(1, "q"), B(1), B(0), B(0),
				Hdr(10, "co"), Hdr(1, "in"), B(9), B(0),
				Hdr(11, "ia"), B(0, 0, 0, 2), B(0, 0, 0, 7), B(0xFF, 0xFF, 0xFF, 0xFF),
				Hdr(12, "la"), B(0, 0, 0, 1), B(0x80, 0, 0, 0, 0, 0, 0, 0),
				B(0));
			NbtTag r = Parse(data);
			string name;
			NbtTag.Deserialize(data, out name);
			Assert.Equal("Data", name);
			Assert.Equal(data, r.Serialize("Data", NbtCompression.None));
		}

		[Fact]
		public void CompressedRoundTrip_DecompressesToIdenticalBytes()
		{
			NbtTag root = NbtTag.CreateCompound(
				"a", 1, "list", NbtTag.CreateList(NbtTagType.String, "x", "y"), "z", new long[] { 1, 2 });
			byte[] raw = root.Serialize("", NbtCompression.None);
			foreach (NbtCompression c in new[] { NbtCompression.GZip, NbtCompression.ZLib })
			{
				NbtTag r = Parse(root.Serialize("", c));
				Assert.Equal(raw, r.Serialize("", NbtCompression.None));
			}
		}

		// ---- writer validation --------------------------------------------

		[Fact]
		public void Writer_AcceptsListWhoseItemsMatchElementType()
		{
			// A list whose items match its element type serializes fine.
			NbtTag ok = NbtTag.CreateList(NbtTagType.Byte, (byte)1, (byte)2);
			Assert.NotEmpty(NbtTag.CreateCompound("l", ok).Serialize("", NbtCompression.None));
		}

		[Fact]
		public void Writer_RejectsListWithMismatchedItem_AndSaveLeavesFileUntouched()
		{
			NbtTag list = NbtTag.CreateList(NbtTagType.Byte, (byte)1);
			list.Add(5);
			NbtTag root = NbtTag.CreateCompound("l", list);
			Assert.Throws<NbtFormatException>(() => root.Serialize("", NbtCompression.None));

			string path = TempFile();
			try
			{
				byte[] original = B(1, 2, 3, 4, 5);
				File.WriteAllBytes(path, original);
				Assert.ThrowsAny<Exception>(() => root.Save(path));
				Assert.Equal(original, File.ReadAllBytes(path));
			}
			finally { File.Delete(path); }
		}

		[Fact]
		public void TryGet_FindsKeysAndRejectsNonCompound()
		{
			NbtTag c = NbtTag.CreateCompound("a", 1);
			NbtTag t;
			Assert.True(c.TryGet("a", out t));
			Assert.Equal(1, (int)t);
			Assert.False(c.TryGet("missing", out t));
			Assert.Null(t);
			Assert.Throws<NotSupportedException>(() => NbtTag.Create(5).TryGet("a", out t));
		}

		[Fact]
		public void InventorySave_KeepsKeyPosition()
		{
			NbtTag player = NbtTag.CreateCompound(
				"A", 1, "Inventory", NbtTag.CreateList(NbtTagType.Compound), "Z", 2);
			string[] before = Keys(player);
			Inventory.Save(player, new System.Collections.Generic.Dictionary<byte, ItemSlot>());
			Assert.Equal(before, Keys(player));
			Assert.True(player.Contains("Inventory"));
		}

		public static System.Collections.Generic.IEnumerable<object[]> FixtureFiles()
		{
			string dir = AppDomain.CurrentDomain.BaseDirectory;
			string fixtures = null;
			while (dir != null)
			{
				string candidate = Path.Combine(dir, "tests", "fixtures");
				if (Directory.Exists(candidate)) { fixtures = candidate; break; }
				candidate = Path.Combine(dir, "fixtures");
				if (Directory.Exists(candidate) && File.Exists(Path.Combine(dir, "INVedit.Tests.csproj"))) { fixtures = candidate; break; }
				dir = Path.GetDirectoryName(dir);
			}
			bool any = false;
			if (fixtures != null)
				foreach (string f in Directory.GetFiles(fixtures, "*.*", SearchOption.AllDirectories)
					.Where(f => f.EndsWith(".dat", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".inv", StringComparison.OrdinalIgnoreCase)))
				{
					any = true;
					yield return new object[] { f };
				}
			// Real worlds (level.dat + player files) from tests/fixtures-private or INVEDIT_TEST_WORLDS, when present.
			string priv = FixtureScanner.PrivateWorldsDir();
			if (priv != null)
				foreach (string f in Directory.GetFiles(priv, "*.dat", SearchOption.AllDirectories))
				{
					any = true;
					yield return new object[] { f };
				}
			// No fixtures available: one placeholder row (the test returns).
			if (!any) yield return new object[] { null };
		}

		[Theory]
		[MemberData(nameof(FixtureFiles))]
		public void Fixture_RoundTripsByteIdentical(string path)
		{
			if (path == null) return; // deferred until fixtures are captured; see memory/update-plan.md
			byte[] file = File.ReadAllBytes(path);
			byte[] expected = file;
			if (file.Length > 1 && file[0] == 0x1F && file[1] == 0x8B)
				using (var gz = new System.IO.Compression.GZipStream(new MemoryStream(file), System.IO.Compression.CompressionMode.Decompress))
				{
					var ms = new MemoryStream();
					gz.CopyTo(ms);
					expected = ms.ToArray();
				}
			else if (file.Length > 2 && file[0] == 0x78)
				using (var z = new System.IO.Compression.DeflateStream(new MemoryStream(file, 2, file.Length - 2), System.IO.Compression.CompressionMode.Decompress))
				{
					var ms = new MemoryStream();
					z.CopyTo(ms);
					expected = ms.ToArray();
				}
			string name;
			NbtTag tag = NbtTag.Deserialize(file, out name);
			Assert.Equal(expected, tag.Serialize(name, NbtCompression.None));
		}

		[Fact]
		public void Serialize_NonCompoundRoot_Throws()
		{
			Assert.ThrowsAny<Exception>(() => NbtTag.Create(5).Save(TempFile()));
		}

		[Fact]
		public void ToString_HandlesLongArray()
		{
			string s = NbtTag.CreateCompound("la", new long[] { 1, 2, 3 }).ToString();
			Assert.Contains("TAG_Long_Array", s);
			Assert.Contains("3 longs", s);
		}
	}
}
