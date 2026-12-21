using System;
using System.Collections.Generic;
using System.Linq;

namespace Minecraft.NBT
{
    /// <summary>
    /// Deep structural comparison of two tag trees. Two trees are equal exactly when they would
    /// be written as the same bytes (under the same root name): tag types, values, compound key
    /// order, list order and list element types all count.
    /// </summary>
    /// <remarks>
    /// Paths start with "$" for the compared tag itself, followed by ".key" for compound entries
    /// and "[index]" for list items, for example "$.Data.Player.Inventory[2].Count". A path holds
    /// key names and indexes only, never values. The names of the two compared tags are ignored.
    /// </remarks>
    public static class NbtCompare
    {
        /// <summary>The path of the compared tag itself.</summary>
        public const string RootPath = "$";

        /// <summary>Tells whether two tag trees are identical.</summary>
        /// <param name="expected">The first tree.</param>
        /// <param name="actual">The second tree.</param>
        /// <returns>True when there is no difference.</returns>
        /// <exception cref="ArgumentNullException">Either tree is null.</exception>
        public static bool AreEqual(NbtTag expected, NbtTag actual)
        {
            return FirstDifference(expected, actual) == null;
        }

        /// <summary>Finds the first place where two tag trees differ, in the order of the
        /// first tree.</summary>
        /// <param name="expected">The first tree.</param>
        /// <param name="actual">The second tree.</param>
        /// <returns>The path of the first difference, or null when the trees are equal. A key or
        /// list item that only one tree has is reported with its own path.</returns>
        /// <exception cref="ArgumentNullException">Either tree is null.</exception>
        public static string FirstDifference(NbtTag expected, NbtTag actual)
        {
            if (expected == null)
                throw new ArgumentNullException(nameof(expected));
            if (actual == null)
                throw new ArgumentNullException(nameof(actual));
            return Compare(expected, actual, RootPath);
        }

        /// <summary>Compares two tags found at the same path.</summary>
        /// <param name="expected">The tag from the first tree.</param>
        /// <param name="actual">The tag from the second tree.</param>
        /// <param name="path">The path of both tags.</param>
        /// <returns>The path of the first difference, or null.</returns>
        static string Compare(NbtTag expected, NbtTag actual, string path)
        {
            if (expected.Type != actual.Type)
                return path;
            switch (expected.Type)
            {
                case NbtTagType.Compound:
                    return CompareCompounds(expected, actual, path);
                case NbtTagType.List:
                    return CompareLists(expected, actual, path);
                default:
                    return ValuesEqual(expected.Value, actual.Value) ? null : path;
            }
        }

        /// <summary>Compares two compounds entry by entry, including the key order.</summary>
        /// <param name="expected">The compound from the first tree.</param>
        /// <param name="actual">The compound from the second tree.</param>
        /// <param name="path">The path of both compounds.</param>
        /// <returns>The path of the first difference, or null.</returns>
        static string CompareCompounds(NbtTag expected, NbtTag actual, string path)
        {
            List<NbtTag> left = expected.ToList();
            List<NbtTag> right = actual.ToList();
            for (int i = 0; i < Math.Max(left.Count, right.Count); i++)
            {
                if (i >= right.Count)
                    return path + "." + left[i].Name;
                if (i >= left.Count)
                    return path + "." + right[i].Name;
                if (left[i].Name != right[i].Name)
                {
                    // Name the key that was added or removed. If both sides have both keys,
                    // only the order differs and the first tree's key is reported.
                    bool added = actual.Contains(left[i].Name)
                        && !expected.Contains(right[i].Name);
                    return path + "." + (added ? right[i].Name : left[i].Name);
                }
                string difference = Compare(left[i], right[i], path + "." + left[i].Name);
                if (difference != null)
                    return difference;
            }
            return null;
        }

        /// <summary>Compares two lists: element type first, then the items in order.</summary>
        /// <param name="expected">The list from the first tree.</param>
        /// <param name="actual">The list from the second tree.</param>
        /// <param name="path">The path of both lists.</param>
        /// <returns>The path of the first difference, or null.</returns>
        static string CompareLists(NbtTag expected, NbtTag actual, string path)
        {
            // The element type is written even for an empty list, so it counts.
            if (expected.ListType != actual.ListType)
                return path;
            int shared = Math.Min(expected.Count, actual.Count);
            for (int i = 0; i < shared; i++)
            {
                string difference = Compare(expected[i], actual[i], path + "[" + i + "]");
                if (difference != null)
                    return difference;
            }
            return expected.Count == actual.Count ? null : path + "[" + shared + "]";
        }

        /// <summary>Compares the values of two value tags of the same type.</summary>
        /// <param name="expected">The first value.</param>
        /// <param name="actual">The second value.</param>
        /// <returns>True when both would be written as the same bytes.</returns>
        static bool ValuesEqual(object expected, object actual)
        {
            switch (expected)
            {
                case byte[] bytes:
                    return bytes.SequenceEqual((byte[])actual);
                case int[] ints:
                    return ints.SequenceEqual((int[])actual);
                case long[] longs:
                    return longs.SequenceEqual((long[])actual);
                // Floating point is compared bit by bit: 0.0 and -0.0 differ on disk, and a
                // NaN read back unchanged must count as equal.
                case float single:
                    return BitConverter.GetBytes(single)
                        .SequenceEqual(BitConverter.GetBytes((float)actual));
                case double number:
                    return BitConverter.DoubleToInt64Bits(number)
                        == BitConverter.DoubleToInt64Bits((double)actual);
                default:
                    return expected.Equals(actual);
            }
        }
    }
}
