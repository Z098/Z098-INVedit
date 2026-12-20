using System;

namespace Minecraft.NBT
{
	/// <summary>Thrown when NBT data is malformed. Offset is the byte position (in the
	/// decompressed stream) where the problem was detected, or -1 if unknown.</summary>
	public class NbtFormatException : FormatException
	{
		public long Offset { get; private set; }

		public NbtFormatException(string message, long offset)
			: base(message + (offset >= 0 ? " (at byte offset " + offset + ")" : ""))
		{
			Offset = offset;
		}
	}
}
