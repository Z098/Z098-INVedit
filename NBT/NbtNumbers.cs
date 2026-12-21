using System;

namespace Minecraft.NBT
{
    /// <summary>
    /// Tolerant reads and type-preserving writes for the integer tags (Byte, Short, Int and Long).
    /// Different Minecraft versions and commands store the same number with different tag types,
    /// so a plain cast of <see cref="NbtTag.Value"/> is not safe.
    /// </summary>
    /// <remarks>Byte tags are unsigned (0 to 255) here, as everywhere in this NBT library: the
    /// offhand slot -106, for example, is the byte 150.</remarks>
    public static class NbtNumbers
    {
        /// <summary>Tells whether the tag is a Byte, Short, Int or Long tag.</summary>
        /// <param name="tag">The tag to test; null gives false.</param>
        /// <returns>True for the four integer tag types.</returns>
        public static bool IsInteger(NbtTag tag)
        {
            return tag != null
                && tag.Type >= NbtTagType.Byte && tag.Type <= NbtTagType.Long;
        }

        /// <summary>Reads any integer tag as a long.</summary>
        /// <param name="tag">The tag to read; may be null.</param>
        /// <param name="value">The number, or 0 when the read fails.</param>
        /// <returns>False when the tag is null or not an integer tag.</returns>
        public static bool TryReadLong(NbtTag tag, out long value)
        {
            value = 0;
            if (!IsInteger(tag))
                return false;
            value = Convert.ToInt64(tag.Value);
            return true;
        }

        /// <summary>Reads any integer tag as an int.</summary>
        /// <param name="tag">The tag to read; may be null.</param>
        /// <param name="value">The number, or 0 when the read fails.</param>
        /// <returns>False when the tag is null, is not an integer tag, or holds a number that
        /// does not fit in an int.</returns>
        public static bool TryReadInt(NbtTag tag, out int value)
        {
            value = 0;
            long number;
            if (!TryReadLong(tag, out number) || number < int.MinValue || number > int.MaxValue)
                return false;
            value = (int)number;
            return true;
        }

        /// <summary>Reads any integer tag as a long.</summary>
        /// <param name="tag">A Byte, Short, Int or Long tag.</param>
        /// <returns>The number.</returns>
        /// <exception cref="ArgumentNullException">The tag is null.</exception>
        /// <exception cref="InvalidOperationException">The tag is not an integer tag.</exception>
        public static long ReadLong(NbtTag tag)
        {
            RequireInteger(tag);
            return Convert.ToInt64(tag.Value);
        }

        /// <summary>Reads any integer tag as an int.</summary>
        /// <param name="tag">A Byte, Short, Int or Long tag.</param>
        /// <returns>The number.</returns>
        /// <exception cref="ArgumentNullException">The tag is null.</exception>
        /// <exception cref="InvalidOperationException">The tag is not an integer tag.</exception>
        /// <exception cref="OverflowException">The number does not fit in an int.</exception>
        public static int ReadInt(NbtTag tag)
        {
            return checked((int)ReadLong(tag));
        }

        /// <summary>Stores a number in an existing integer tag without changing its type.</summary>
        /// <param name="tag">A Byte, Short, Int or Long tag.</param>
        /// <param name="value">The new number.</param>
        /// <exception cref="ArgumentNullException">The tag is null.</exception>
        /// <exception cref="InvalidOperationException">The tag is not an integer tag, so storing
        /// a number would change its type.</exception>
        /// <exception cref="OverflowException">The number does not fit in the tag's type. The
        /// tag keeps its old value.</exception>
        public static void SetNumberKeepType(NbtTag tag, long value)
        {
            RequireInteger(tag);
            // The boxed type decides the tag type, so box exactly the current one. The checked
            // casts run before the assignment, which leaves the tag untouched on overflow.
            object boxed;
            switch (tag.Type)
            {
                case NbtTagType.Byte: boxed = checked((byte)value); break;
                case NbtTagType.Short: boxed = checked((short)value); break;
                case NbtTagType.Int: boxed = checked((int)value); break;
                default: boxed = value; break;
            }
            tag.Value = boxed;
        }

        /// <summary>Throws unless the tag is a non-null integer tag.</summary>
        /// <param name="tag">The tag to check.</param>
        static void RequireInteger(NbtTag tag)
        {
            if (tag == null)
                throw new ArgumentNullException(nameof(tag));
            if (!IsInteger(tag))
                throw new InvalidOperationException(
                    "Expected an integer tag, but found " + tag.Type + ".");
        }
    }
}
