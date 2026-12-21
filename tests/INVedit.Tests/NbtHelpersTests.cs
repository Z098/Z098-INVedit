using System;
using System.IO;
using Minecraft.NBT;
using Xunit;

namespace INVedit.Tests
{
    /// <summary>Tests for <see cref="NbtNumbers"/>, <see cref="NbtCompare"/> and
    /// <see cref="NbtDocument"/>.</summary>
    public class NbtHelpersTests
    {
        // ---- NbtNumbers ---------------------------------------------------

        /// <summary>One sample of each integer tag type with its number.</summary>
        public static TheoryData<object, long> IntegerSamples => new TheoryData<object, long>
        {
            { (byte)150, 150L },
            { (short)-1234, -1234L },
            { 123456, 123456L },
            { -77L, -77L },
        };

        /// <summary>Every integer type reads as both int and long.</summary>
        [Theory]
        [MemberData(nameof(IntegerSamples))]
        public void Read_AcceptsEveryIntegerType(object stored, long expected)
        {
            NbtTag tag = NbtTag.Create(stored);

            Assert.True(NbtNumbers.IsInteger(tag));
            Assert.Equal(expected, NbtNumbers.ReadLong(tag));
            Assert.Equal((int)expected, NbtNumbers.ReadInt(tag));
            Assert.True(NbtNumbers.TryReadLong(tag, out long asLong));
            Assert.Equal(expected, asLong);
            Assert.True(NbtNumbers.TryReadInt(tag, out int asInt));
            Assert.Equal((int)expected, asInt);
        }

        /// <summary>A Long outside the int range reads as long only.</summary>
        [Theory]
        [InlineData(int.MaxValue + 1L)]
        [InlineData(int.MinValue - 1L)]
        public void ReadInt_OutOfIntRange_Fails(long number)
        {
            NbtTag tag = NbtTag.Create(number);

            Assert.Equal(number, NbtNumbers.ReadLong(tag));
            Assert.Throws<OverflowException>(() => NbtNumbers.ReadInt(tag));
            Assert.False(NbtNumbers.TryReadInt(tag, out int value));
            Assert.Equal(0, value);
        }

        /// <summary>Tags that are not integers, and null, are not read as numbers.</summary>
        [Fact]
        public void Read_RejectsNonIntegerTags()
        {
            NbtTag[] tags =
            {
                NbtTag.Create("276"),
                NbtTag.Create(1.5f),
                NbtTag.Create(2.0),
                NbtTag.Create(new byte[] { 1 }),
                NbtTag.CreateCompound(),
                NbtTag.CreateList(NbtTagType.Int),
            };
            foreach (NbtTag tag in tags)
            {
                Assert.False(NbtNumbers.IsInteger(tag));
                Assert.False(NbtNumbers.TryReadLong(tag, out _));
                Assert.False(NbtNumbers.TryReadInt(tag, out _));
                Assert.Throws<InvalidOperationException>(() => NbtNumbers.ReadLong(tag));
                Assert.Throws<InvalidOperationException>(() => NbtNumbers.ReadInt(tag));
            }
            Assert.False(NbtNumbers.TryReadInt(null, out _));
            Assert.False(NbtNumbers.TryReadLong(null, out long none));
            Assert.Equal(0L, none);
            Assert.Throws<ArgumentNullException>(() => NbtNumbers.ReadLong(null));
            Assert.Throws<ArgumentNullException>(
                () => NbtNumbers.SetNumberKeepType(null, 1));
        }

        /// <summary>Limits of each type are accepted and the type stays.</summary>
        [Theory]
        [InlineData(NbtTagType.Byte, 0L, byte.MaxValue)]
        [InlineData(NbtTagType.Short, short.MinValue, short.MaxValue)]
        [InlineData(NbtTagType.Int, int.MinValue, int.MaxValue)]
        [InlineData(NbtTagType.Long, long.MinValue, long.MaxValue)]
        public void SetNumberKeepType_AcceptsTheLimits(NbtTagType type, long min, long max)
        {
            NbtTag tag = Zero(type);
            foreach (long number in new[] { min, max })
            {
                NbtNumbers.SetNumberKeepType(tag, number);

                Assert.Equal(type, tag.Type);
                Assert.Equal(number, NbtNumbers.ReadLong(tag));
            }
        }

        /// <summary>A number outside the type's range throws and changes nothing.</summary>
        [Theory]
        [InlineData(NbtTagType.Byte, -1L)]
        [InlineData(NbtTagType.Byte, 256L)]
        [InlineData(NbtTagType.Short, short.MinValue - 1L)]
        [InlineData(NbtTagType.Short, short.MaxValue + 1L)]
        [InlineData(NbtTagType.Int, int.MinValue - 1L)]
        [InlineData(NbtTagType.Int, int.MaxValue + 1L)]
        public void SetNumberKeepType_Overflow_Throws(NbtTagType type, long number)
        {
            NbtTag tag = Zero(type);

            Assert.Throws<OverflowException>(
                () => NbtNumbers.SetNumberKeepType(tag, number));

            Assert.Equal(type, tag.Type);
            Assert.Equal(0L, NbtNumbers.ReadLong(tag));
        }

        /// <summary>Writing a number over another tag type is refused.</summary>
        [Fact]
        public void SetNumberKeepType_TypeChange_Throws()
        {
            NbtTag text = NbtTag.Create("276");
            NbtTag real = NbtTag.Create(1.0);
            NbtTag compound = NbtTag.CreateCompound();

            Assert.Throws<InvalidOperationException>(
                () => NbtNumbers.SetNumberKeepType(text, 1));
            Assert.Throws<InvalidOperationException>(
                () => NbtNumbers.SetNumberKeepType(real, 1));
            Assert.Throws<InvalidOperationException>(
                () => NbtNumbers.SetNumberKeepType(compound, 1));

            Assert.Equal("276", (string)text);
            Assert.Equal(NbtTagType.Double, real.Type);
        }

        /// <summary>Items of a typed list can be changed in place.</summary>
        [Fact]
        public void SetNumberKeepType_WorksOnListItems()
        {
            NbtTag list = NbtTag.CreateList(NbtTagType.Short, (short)1);

            NbtNumbers.SetNumberKeepType(list[0], 9);

            Assert.Equal((short)9, (short)list[0]);
        }

        // ---- NbtCompare ---------------------------------------------------

        /// <summary>Equal trees, including all value types, have no difference.</summary>
        [Fact]
        public void Compare_EqualTrees_HaveNoDifference()
        {
            Assert.Null(NbtCompare.FirstDifference(Sample(), Sample()));
            Assert.True(NbtCompare.AreEqual(Sample(), Sample()));
        }

        /// <summary>A changed value is reported with its full path.</summary>
        [Fact]
        public void Compare_ChangedValue_GivesNestedPath()
        {
            NbtTag changed = Sample();
            changed["Data"]["Inventory"][1]["Count"].Value = (byte)5;

            Assert.Equal("$.Data.Inventory[1].Count",
                NbtCompare.FirstDifference(Sample(), changed));
            Assert.False(NbtCompare.AreEqual(Sample(), changed));
        }

        /// <summary>The same number in another tag type is a difference.</summary>
        [Fact]
        public void Compare_ChangedType_IsADifference()
        {
            NbtTag changed = Sample();
            changed["Data"]["Inventory"][0]["Count"] = NbtTag.Create((short)1);

            Assert.Equal("$.Data.Inventory[0].Count",
                NbtCompare.FirstDifference(Sample(), changed));
        }

        /// <summary>Each array and floating point value takes part in the comparison.</summary>
        [Fact]
        public void Compare_ArraysAndReals_ReportTheirKey()
        {
            object[][] changes =
            {
                new object[] { "bytes", new byte[] { 1, 3 } },
                new object[] { "ints", new int[] { 1 } },
                new object[] { "longs", new long[] { 1L, 2L, 3L } },
                new object[] { "float", 2.5f },
                new object[] { "double", -0.0 },
                new object[] { "text", "Abc" },
            };
            foreach (object[] change in changes)
            {
                string key = (string)change[0];
                NbtTag changed = Sample();
                changed[key].Value = change[1];

                Assert.Equal("$." + key, NbtCompare.FirstDifference(Sample(), changed));
            }
        }

        /// <summary>A NaN that did not change counts as equal.</summary>
        [Fact]
        public void Compare_SameNaN_IsEqual()
        {
            NbtTag a = NbtTag.CreateCompound("d", double.NaN, "f", float.NaN);
            NbtTag b = NbtTag.CreateCompound("d", double.NaN, "f", float.NaN);

            Assert.True(NbtCompare.AreEqual(a, b));
        }

        /// <summary>Positive and negative zero differ, as they are saved differently.
        /// </summary>
        [Fact]
        public void Compare_SignedZeroFloats_Differ()
        {
            NbtTag positive = NbtTag.CreateCompound("f", 0.0f);
            NbtTag negative = NbtTag.CreateCompound("f", -0.0f);

            Assert.Equal("$.f", NbtCompare.FirstDifference(positive, negative));
        }

        /// <summary>NaNs with different payload bits differ.</summary>
        [Fact]
        public void Compare_DifferentNaNPayloads_Differ()
        {
            NbtTag a = NanPair(0x7FC00001, 0x7FF8000000000001L);
            NbtTag otherFloat = NanPair(0x7FC00002, 0x7FF8000000000001L);
            NbtTag otherDouble = NanPair(0x7FC00001, 0x7FF8000000000002L);

            Assert.True(NbtCompare.AreEqual(a, NanPair(0x7FC00001, 0x7FF8000000000001L)));
            Assert.Equal("$.f", NbtCompare.FirstDifference(a, otherFloat));
            Assert.Equal("$.d", NbtCompare.FirstDifference(a, otherDouble));
        }

        /// <summary>Arrays of equal length with different contents differ.</summary>
        [Fact]
        public void Compare_SameLengthArrays_Differ()
        {
            NbtTag ints = Sample();
            ints["ints"].Value = new int[] { 1, 3 };
            NbtTag longs = Sample();
            longs["longs"].Value = new long[] { 1L, 3L };

            Assert.Equal("$.ints", NbtCompare.FirstDifference(Sample(), ints));
            Assert.Equal("$.longs", NbtCompare.FirstDifference(Sample(), longs));
        }

        /// <summary>Empty arrays equal each other but not filled ones.</summary>
        [Fact]
        public void Compare_EmptyArrays()
        {
            object[][] pairs =
            {
                new object[] { new byte[0], new byte[] { 0 } },
                new object[] { new int[0], new int[] { 0 } },
                new object[] { new long[0], new long[] { 0L } },
            };
            foreach (object[] pair in pairs)
            {
                NbtTag empty = NbtTag.Create(pair[0]);

                Assert.True(NbtCompare.AreEqual(empty, NbtTag.Create(pair[0])));
                Assert.False(NbtCompare.AreEqual(empty, NbtTag.Create(pair[1])));
            }
        }

        /// <summary>A difference inside a list of lists is located with both indexes.
        /// </summary>
        [Fact]
        public void Compare_ListOfLists_GivesBothIndexes()
        {
            NbtTag a = NestedLists(3);

            Assert.True(NbtCompare.AreEqual(a, NestedLists(3)));
            Assert.Equal("$.l[1][0]", NbtCompare.FirstDifference(a, NestedLists(4)));
        }

        /// <summary>A changed Short or Long value is found.</summary>
        [Fact]
        public void Compare_ChangedShortAndLong_Differ()
        {
            NbtTag a = NbtTag.CreateCompound("s", (short)1, "l", 1L);
            NbtTag changedShort = NbtTag.CreateCompound("s", (short)2, "l", 1L);
            NbtTag changedLong = NbtTag.CreateCompound("s", (short)1, "l", 2L);

            Assert.Equal("$.s", NbtCompare.FirstDifference(a, changedShort));
            Assert.Equal("$.l", NbtCompare.FirstDifference(a, changedLong));
        }

        /// <summary>A renamed key is reported under the first tree's name.</summary>
        [Fact]
        public void Compare_RenamedKey_GivesFirstTreesName()
        {
            NbtTag a = NbtTag.CreateCompound("a", 1, "b", 2, "c", 3);
            NbtTag b = NbtTag.CreateCompound("a", 1, "z", 2, "c", 3);

            Assert.Equal("$.b", NbtCompare.FirstDifference(a, b));
            Assert.Equal("$.z", NbtCompare.FirstDifference(b, a));
        }

        /// <summary>Missing and added keys are named, at the end or in the middle.</summary>
        [Fact]
        public void Compare_MissingAndAddedKeys_AreNamed()
        {
            NbtTag full = NbtTag.CreateCompound("a", 1, "b", 2, "c", 3);
            NbtTag noMiddle = NbtTag.CreateCompound("a", 1, "c", 3);
            NbtTag noEnd = NbtTag.CreateCompound("a", 1, "b", 2);

            Assert.Equal("$.b", NbtCompare.FirstDifference(full, noMiddle));
            Assert.Equal("$.b", NbtCompare.FirstDifference(noMiddle, full));
            Assert.Equal("$.c", NbtCompare.FirstDifference(full, noEnd));
            Assert.Equal("$.c", NbtCompare.FirstDifference(noEnd, full));
        }

        /// <summary>Key order counts, because it changes the saved bytes.</summary>
        [Fact]
        public void Compare_KeyOrder_IsADifference()
        {
            NbtTag a = NbtTag.CreateCompound("x", 1, "y", 2);
            NbtTag b = NbtTag.CreateCompound("y", 2, "x", 1);

            Assert.Equal("$.x", NbtCompare.FirstDifference(a, b));
        }

        /// <summary>List length and element type differences are located.</summary>
        [Fact]
        public void Compare_Lists_LengthAndElementType()
        {
            NbtTag two = NbtTag.CreateCompound(
                "l", NbtTag.CreateList(NbtTagType.Int, 1, 2));
            NbtTag one = NbtTag.CreateCompound("l", NbtTag.CreateList(NbtTagType.Int, 1));
            NbtTag noInts = NbtTag.CreateCompound("l", NbtTag.CreateList(NbtTagType.Int));
            NbtTag noEnd = NbtTag.CreateCompound("l", NbtTag.CreateList(NbtTagType.End));

            Assert.Equal("$.l[1]", NbtCompare.FirstDifference(two, one));
            Assert.Equal("$.l[1]", NbtCompare.FirstDifference(one, two));
            Assert.Equal("$.l", NbtCompare.FirstDifference(noInts, noEnd));
        }

        /// <summary>The compared tags themselves are "$", whatever their names.</summary>
        [Fact]
        public void Compare_RootAndSubtrees()
        {
            NbtTag parent = NbtTag.CreateCompound("first", 1, "second", 1);

            Assert.True(NbtCompare.AreEqual(parent["first"], parent["second"]));
            Assert.Equal(NbtCompare.RootPath,
                NbtCompare.FirstDifference(NbtTag.Create(1), NbtTag.Create(2)));
            Assert.Throws<ArgumentNullException>(
                () => NbtCompare.FirstDifference(null, parent));
            Assert.Throws<ArgumentNullException>(
                () => NbtCompare.FirstDifference(parent, null));
        }

        // ---- NbtDocument --------------------------------------------------

        /// <summary>Root name and compression survive a save and a load.</summary>
        [Theory]
        [InlineData(NbtCompression.None)]
        [InlineData(NbtCompression.GZip)]
        [InlineData(NbtCompression.ZLib)]
        public void Document_RoundTrip_KeepsRootNameAndCompression(NbtCompression mode)
        {
            string source = TempFile();
            string copy = TempFile();
            try
            {
                new NbtDocument(Sample(), "Level", mode).Save(source);

                NbtDocument loaded = NbtDocument.Load(source);
                loaded.Save(copy);
                NbtDocument again = NbtDocument.Load(copy);

                Assert.Equal("Level", loaded.RootName);
                Assert.Equal(mode, loaded.Compression);
                Assert.Equal("Level", again.RootName);
                Assert.Equal(mode, again.Compression);
                Assert.Null(NbtCompare.FirstDifference(Sample(), again.Root));
                Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(copy));
            }
            finally
            {
                File.Delete(source);
                File.Delete(copy);
            }
        }

        /// <summary>A new document has an empty root name and is GZip compressed.</summary>
        [Fact]
        public void Document_Defaults()
        {
            NbtDocument document = new NbtDocument(Sample());

            NbtDocument parsed = NbtDocument.Parse(document.Serialize());

            Assert.Equal("", parsed.RootName);
            Assert.Equal(NbtCompression.GZip, parsed.Compression);
        }

        /// <summary>Without an explicit compression, a loaded tree keeps its own.</summary>
        [Theory]
        [InlineData(NbtCompression.None)]
        [InlineData(NbtCompression.GZip)]
        [InlineData(NbtCompression.ZLib)]
        public void Document_DefaultCompression_IsTheLoadedOne(NbtCompression mode)
        {
            string name;
            NbtTag root = NbtTag.Deserialize(Sample().Serialize("", mode), out name);

            Assert.Equal(mode, new NbtDocument(root).Compression);
            Assert.Equal(NbtCompression.ZLib,
                new NbtDocument(root, "", NbtCompression.ZLib).Compression);
        }

        /// <summary>Data that is not valid NBT is refused.</summary>
        [Fact]
        public void Document_Parse_InvalidData_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => NbtDocument.Parse(null));
            Assert.Throws<NbtFormatException>(() => NbtDocument.Parse(new byte[0]));
            Assert.Throws<NbtFormatException>(
                () => NbtDocument.Parse(new byte[] { 1, 2, 3 }));
            Assert.Throws<NbtFormatException>(
                () => NbtDocument.Parse(new byte[] { 0x1F, 0x8B, 0, 0 }));
        }

        /// <summary>A root that is missing, not a compound, or has an undefined compression
        /// is refused.</summary>
        [Fact]
        public void Document_RejectsBadArguments()
        {
            Assert.Throws<ArgumentNullException>(() => new NbtDocument(null));
            Assert.Throws<ArgumentNullException>(
                () => new NbtDocument(NbtTag.CreateCompound(), null));
            Assert.Throws<ArgumentException>(() => new NbtDocument(NbtTag.Create(1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NbtDocument(
                NbtTag.CreateCompound(), "", (NbtCompression)99));
        }

        // ---- helpers ------------------------------------------------------

        /// <summary>Makes an integer tag of the given type holding zero.</summary>
        static NbtTag Zero(NbtTagType type)
        {
            switch (type)
            {
                case NbtTagType.Byte: return NbtTag.Create((byte)0);
                case NbtTagType.Short: return NbtTag.Create((short)0);
                case NbtTagType.Int: return NbtTag.Create(0);
                default: return NbtTag.Create(0L);
            }
        }

        /// <summary>A compound holding a float and a double made from raw bits.</summary>
        static NbtTag NanPair(int floatBits, long doubleBits)
        {
            return NbtTag.CreateCompound(
                "f", BitConverter.ToSingle(BitConverter.GetBytes(floatBits), 0),
                "d", BitConverter.Int64BitsToDouble(doubleBits));
        }

        /// <summary>A list of two int lists; the second holds the given number.</summary>
        static NbtTag NestedLists(int last)
        {
            return NbtTag.CreateCompound(
                "l", NbtTag.CreateList(NbtTagType.List,
                    NbtTag.CreateList(NbtTagType.Int, 1, 2),
                    NbtTag.CreateList(NbtTagType.Int, last)));
        }

        /// <summary>Builds a new tree with every value type and a nested inventory.</summary>
        static NbtTag Sample()
        {
            return NbtTag.CreateCompound(
                "Data", NbtTag.CreateCompound(
                    "Inventory", NbtTag.CreateList(NbtTagType.Compound,
                        NbtTag.CreateCompound("id", (short)1, "Count", (byte)1),
                        NbtTag.CreateCompound("id", (short)276, "Count", (byte)1))),
                "bytes", new byte[] { 1, 2 },
                "ints", new int[] { 1, 2 },
                "longs", new long[] { 1L, 2L },
                "float", 1.5f,
                "double", 0.0,
                "text", "abc");
        }

        /// <summary>A unique path in the temporary folder.</summary>
        static string TempFile()
        {
            return Path.Combine(
                Path.GetTempPath(), "invedit_test_" + Guid.NewGuid().ToString("N") + ".dat");
        }
    }
}
