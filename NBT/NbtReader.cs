using System;
using System.IO;

using Minecraft.Utility;

namespace Minecraft.NBT
{
	public class NbtReader
	{
		const int MaxDepth = 512;

		sealed class CountingStream : Stream
		{
			readonly Stream _inner;
			public long Count;
			public CountingStream(Stream inner) { _inner = inner; }
			public override bool CanRead { get { return true; } }
			public override bool CanSeek { get { return false; } }
			public override bool CanWrite { get { return false; } }
			public override long Length { get { throw new NotSupportedException(); } }
			public override long Position {
				get { return Count; }
				set { throw new NotSupportedException(); }
			}
			public override void Flush() { }
			public override int Read(byte[] buffer, int offset, int count)
			{
				int n = _inner.Read(buffer, offset, count);
				Count += n;
				return n;
			}
			public override int ReadByte()
			{
				int b = _inner.ReadByte();
				if (b >= 0) Count++;
				return b;
			}
			public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
			public override void SetLength(long value) { throw new NotSupportedException(); }
			public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
		}

		CountingStream _counter;
		BigEndianReader _reader;
		int _depth;

		public NbtReader(Stream stream)
		{
			if (stream == null)
				throw new ArgumentNullException("stream");
			if (!stream.CanRead)
				throw new ArgumentException("Can't read from stream.", "stream");
			_counter = new CountingStream(stream);
			_reader = new BigEndianReader(_counter);
		}

		/// <summary>Number of bytes consumed so far.</summary>
		public long Offset { get { return _counter.Count; } }

		public NbtTag Read(out string name)
		{
			name = null;
			try {
				return ReadNamed(out name);
			} catch (EndOfStreamException) {
				throw new NbtFormatException("Unexpected end of data.", Offset);
			}
		}
		public NbtTag Read(NbtTagType type)
		{
			try {
				return ReadPayload(type, Offset);
			} catch (EndOfStreamException) {
				throw new NbtFormatException("Unexpected end of data.", Offset);
			}
		}

		NbtTag ReadNamed(out string name)
		{
			name = null;
			long typeOffset = Offset;
			NbtTagType type = (NbtTagType)_reader.ReadByte();
			if (type == NbtTagType.End) return null;
			CheckType(type, typeOffset);
			name = ReadString();
			return ReadPayload(type, typeOffset);
		}

		static void CheckType(NbtTagType type, long offset)
		{
			if (type < NbtTagType.End || type > NbtTagType.LongArray)
				throw new NbtFormatException("Unknown tag type " + (int)type + ".", offset);
		}

		byte[] ReadExact(int length)
		{
			if (length < 0)
				throw new NbtFormatException("Negative length " + length + ".", Offset);
			const int chunk = 1 << 20;
			if (length <= chunk) {
				byte[] array = _reader.ReadBytes(length);
				if (array.Length < length) throw new EndOfStreamException();
				return array;
			}
			// Large: read in chunks so a bogus length can't force a huge allocation up front.
			MemoryStream ms = new MemoryStream();
			int remaining = length;
			while (remaining > 0) {
				byte[] part = _reader.ReadBytes(Math.Min(chunk, remaining));
				if (part.Length == 0) throw new EndOfStreamException();
				ms.Write(part, 0, part.Length);
				remaining -= part.Length;
			}
			return ms.ToArray();
		}

		string ReadString()
		{
			int length = (ushort)_reader.ReadInt16();
			long start = Offset;
			byte[] array = ReadExact(length);
			try {
				return ModifiedUtf8.GetString(array);
			} catch (FormatException ex) {
				throw new NbtFormatException("Invalid string: " + ex.Message, start);
			}
		}

		NbtTag ReadPayload(NbtTagType type, long typeOffset)
		{
			int length;
			switch (type) {
				case NbtTagType.End:
					return null;
				case NbtTagType.Byte:
					return NbtTag.Create(_reader.ReadByte());
				case NbtTagType.Short:
					return NbtTag.Create(_reader.ReadInt16());
				case NbtTagType.Int:
					return NbtTag.Create(_reader.ReadInt32());
				case NbtTagType.Long:
					return NbtTag.Create(_reader.ReadInt64());
				case NbtTagType.Float:
					return NbtTag.Create(_reader.ReadSingle());
				case NbtTagType.Double:
					return NbtTag.Create(_reader.ReadDouble());
				case NbtTagType.ByteArray:
					length = _reader.ReadInt32();
					return NbtTag.Create(ReadExact(length));
				case NbtTagType.String:
					return NbtTag.Create(ReadString());
				case NbtTagType.List: {
					long listTypeOffset = Offset;
					NbtTagType listType = (NbtTagType)_reader.ReadByte();
					if (listType < NbtTagType.End || listType > NbtTagType.LongArray)
						throw new NbtFormatException("Unknown list element type " + (int)listType + ".", listTypeOffset);
					int count = _reader.ReadInt32();
					if (count > 0 && listType == NbtTagType.End)
						throw new NbtFormatException("Non-empty list with End element type.", listTypeOffset);
					NbtTag list = NbtTag.CreateList(listType);
					Enter();
					for (int i = 0; i < count; i++)
						list.Add(ReadPayload(listType, Offset));
					_depth--;
					return list;
				}
				case NbtTagType.Compound: {
					NbtTag compound = NbtTag.CreateCompound();
					Enter();
					while (true) {
						long itemOffset = Offset;
						string name;
						NbtTag item = ReadNamed(out name);
						if (item == null) break;
						if (compound.Contains(name))
							throw new NbtFormatException("Duplicate key '" + name + "'.", itemOffset);
						compound.Add(name, item);
					}
					_depth--;
					return compound;
				}
				case NbtTagType.IntArray: {
					length = _reader.ReadInt32();
					if (length < 0 || length > int.MaxValue / 4)
						throw new NbtFormatException("Invalid IntArray length " + length + ".", Offset);
					byte[] raw = ReadExact(length * 4);
					int[] intArray = new int[length];
					for (int i = 0; i < length; i++)
						intArray[i] = (raw[i * 4] << 24) | (raw[i * 4 + 1] << 16) | (raw[i * 4 + 2] << 8) | raw[i * 4 + 3];
					return NbtTag.Create(intArray);
				}
				case NbtTagType.LongArray: {
					length = _reader.ReadInt32();
					if (length < 0 || length > int.MaxValue / 8)
						throw new NbtFormatException("Invalid LongArray length " + length + ".", Offset);
					byte[] raw = ReadExact(length * 8);
					long[] longArray = new long[length];
					for (int i = 0; i < length; i++) {
						long v = 0;
						for (int j = 0; j < 8; j++)
							v = (v << 8) | raw[i * 8 + j];
						longArray[i] = v;
					}
					return NbtTag.Create(longArray);
				}
				default:
					throw new NbtFormatException("Unknown tag type " + (int)type + ".", typeOffset);
			}
		}

		void Enter()
		{
			if (++_depth > MaxDepth)
				throw new NbtFormatException("Nesting too deep.", Offset);
		}
	}
}
