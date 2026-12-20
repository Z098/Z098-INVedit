using System;
using System.Text;

namespace Minecraft.Utility
{
	/// <summary>
	/// Java "modified UTF-8" as used by NBT strings: NUL is encoded as C0 80 and
	/// supplementary characters are encoded as two 3-byte surrogates (no 4-byte forms).
	/// </summary>
	public static class ModifiedUtf8
	{
		public static int GetByteCount(string value)
		{
			if (value == null)
				throw new ArgumentNullException("value");
			long count = 0;
			foreach (char c in value) {
				if (c >= 0x0001 && c <= 0x007F) count += 1;
				else if (c <= 0x07FF) count += 2;
				else count += 3;
			}
			if (count > int.MaxValue)
				throw new ArgumentException("String too long.", "value");
			return (int)count;
		}

		public static byte[] GetBytes(string value)
		{
			byte[] bytes = new byte[GetByteCount(value)];
			int i = 0;
			foreach (char c in value) {
				if (c >= 0x0001 && c <= 0x007F) {
					bytes[i++] = (byte)c;
				} else if (c <= 0x07FF) {
					bytes[i++] = (byte)(0xC0 | (c >> 6));
					bytes[i++] = (byte)(0x80 | (c & 0x3F));
				} else {
					bytes[i++] = (byte)(0xE0 | (c >> 12));
					bytes[i++] = (byte)(0x80 | ((c >> 6) & 0x3F));
					bytes[i++] = (byte)(0x80 | (c & 0x3F));
				}
			}
			return bytes;
		}

		/// <summary>Throws FormatException on malformed input.</summary>
		public static string GetString(byte[] bytes)
		{
			if (bytes == null)
				throw new ArgumentNullException("bytes");
			StringBuilder sb = new StringBuilder(bytes.Length);
			int i = 0;
			while (i < bytes.Length) {
				int b = bytes[i];
				if (b < 0x80) {
					sb.Append((char)b);
					i++;
				} else if ((b & 0xE0) == 0xC0) {
					if (i + 1 >= bytes.Length || (bytes[i + 1] & 0xC0) != 0x80)
						throw new FormatException("Malformed modified UTF-8 at index " + i + ".");
					sb.Append((char)(((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F)));
					i += 2;
				} else if ((b & 0xF0) == 0xE0) {
					if (i + 2 >= bytes.Length || (bytes[i + 1] & 0xC0) != 0x80 || (bytes[i + 2] & 0xC0) != 0x80)
						throw new FormatException("Malformed modified UTF-8 at index " + i + ".");
					sb.Append((char)(((b & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F)));
					i += 3;
				} else {
					throw new FormatException("Malformed modified UTF-8 at index " + i + ".");
				}
			}
			return sb.ToString();
		}
	}
}
