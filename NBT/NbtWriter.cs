using System;
using System.IO;

using Minecraft.Utility;

namespace Minecraft.NBT
{
	public class NbtWriter
	{
		BigEndianWriter _writer;
		
		public NbtWriter(Stream stream)
		{
			if (stream == null)
				throw new ArgumentNullException("stream");
			if (!stream.CanWrite)
				throw new ArgumentException("Can't write to stream.", "stream");
			_writer = new BigEndianWriter(stream);
		}
		
		public void Write(string name, NbtTag tag)
		{
			if (name == null)
				throw new ArgumentNullException("name");
			if (tag == null)
				throw new ArgumentNullException("tag");
			Write((byte)tag.Type);
			Write(name);
			Write(tag, false);
		}
		public void Write(NbtTag tag)
		{
			Write(tag, true);
		}
		void Write(NbtTag tag, bool writeType)
		{
			if (tag == null)
				throw new ArgumentNullException("tag");
			if (writeType) Write((byte)tag.Type);
			switch (tag.Type) {
				case NbtTagType.Byte:
					Write((byte)tag.Value);
					break;
				case NbtTagType.Short:
					Write((short)tag.Value);
					break;
				case NbtTagType.Int:
					Write((int)tag.Value);
					break;
				case NbtTagType.Long:
					Write((long)tag.Value);
					break;
				case NbtTagType.Float:
					Write((float)tag.Value);
					break;
				case NbtTagType.Double:
					Write((double)tag.Value);
					break;
				case NbtTagType.ByteArray:
					Write((byte[])tag.Value);
					break;
				case NbtTagType.String:
					Write((string)tag.Value);
					break;
				case NbtTagType.List:
					if (tag.Count > 0 && tag.ListType == NbtTagType.End)
						throw new NbtFormatException("Non-empty list with End element type.", -1);
					Write((byte)tag.ListType);
					Write(tag.Count);
					foreach (NbtTag item in tag) {
						if (item.Type != tag.ListType)
							throw new NbtFormatException("List of " + tag.ListType + " contains a " + item.Type + " tag.", -1);
						Write(item, false);
					}
					break;
				case NbtTagType.Compound:
					foreach(NbtTag item in tag)
						Write(item.Name, item);
					Write((byte)NbtTagType.End);
					break;
				case NbtTagType.IntArray:
					Write((int[])tag.Value);
					break;
				case NbtTagType.LongArray:
					Write((long[])tag.Value);
					break;
				default:
					throw new NbtFormatException("Unknown TagType '"+(int)tag.Type+"'.", -1);
			}
		}
		
		void Write(byte value)
		{
			_writer.Write(value);
		}
		void Write(short value)
		{
			_writer.Write(value);
		}
		void Write(int value)
		{
			_writer.Write(value);
		}
		void Write(long value)
		{
			_writer.Write(value);
		}
		void Write(float value)
		{
			_writer.Write(value);
		}
		void Write(double value)
		{
			_writer.Write(value);
		}
		void Write(byte[] value)
		{
			Write(value.Length);
			_writer.Write(value);
		}
		void Write(string value)
		{
			byte[] bytes = ModifiedUtf8.GetBytes(value);
			if (bytes.Length > ushort.MaxValue)
				throw new Exception("String too long.");
			Write(unchecked((short)(ushort)bytes.Length));
			_writer.Write(bytes);
		}
		void Write(int[] value)
		{
			Write(value.Length);
			foreach (int i in value)
				_writer.Write(i);
		}
		void Write(long[] value)
		{
			Write(value.Length);
			foreach (long l in value)
				_writer.Write(l);
		}
	}
}
