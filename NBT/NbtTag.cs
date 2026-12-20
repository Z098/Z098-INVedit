using System;
using System.IO;
using System.IO.Compression;
using System.Collections;
using System.Collections.Generic;

namespace Minecraft.NBT
{
    public abstract class NbtTag : IEnumerable<NbtTag>
    {
        internal string _name;

        public NbtTag Parent { get; internal set; }

        public string Name
        {
            get { return _name; }
            set { Rename(value); }
        }

        public abstract NbtTagType Type { get; }

        public virtual object Value
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        internal NbtTag() { }

        void Rename(string name)
        {
            if (name == null)
                throw new ArgumentNullException("value");
            if (name == _name) return;
            if (Parent == null || Parent.Type != NbtTagType.Compound)
                throw new Exception("Can't change the name of a Tag not in a Compound.");
            if (Parent.Contains(name))
                throw new Exception("This key is already present in the Tag's Parent.");
            Parent.RenameChild(this, name);
        }

        public void Remove()
        {
            if (Parent == null)
                throw new Exception("This Tag has no parent.");
            Parent.Remove(this);
        }

        internal abstract NbtTag Clone();

        #region Load and Save
        /// <summary>The compression this tag was read with (set on the root tag by Load/Read/Deserialize), or null if unknown.</summary>
        public NbtCompression? LoadedCompression { get; internal set; }

        /// <summary>Loads a file. The compression (GZip, zlib or none) is detected from the file header; the
        /// <paramref name="compressed"/> argument is kept for source compatibility and is ignored.</summary>
        public static NbtTag Load(string path, bool compressed = true)
        {
            string name;
            return Load(path, out name, compressed);
        }
        public static NbtTag Load(string path, out string name, bool compressed = true)
        {
            NbtTag tag = Deserialize(File.ReadAllBytes(path), out name);
            return tag;
        }
        public static NbtTag Read(Stream stream, bool compressed = false)
        {
            string name;
            return Read(stream, out name, compressed);
        }
        /// <summary>Reads a tag from a stream, detecting GZip, zlib or uncompressed data by header.
        /// Note: this consumes the whole remaining stream and the root must be a Compound
        /// (previously it read exactly one tag of any type).</summary>
        public static NbtTag Read(Stream stream, out string name, bool compressed = false)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");
            if (!stream.CanRead)
                throw new ArgumentException("Can't read from stream.", "stream");
            MemoryStream ms = new MemoryStream();
            stream.CopyTo(ms);
            return Deserialize(ms.ToArray(), out name);
        }

        /// <summary>Parses NBT bytes (GZip, zlib or uncompressed, detected by header). The root must be a Compound.</summary>
        public static NbtTag Deserialize(byte[] data, out string name)
        {
            if (data == null)
                throw new ArgumentNullException("data");
            NbtCompression compression;
            Stream source;
            if (data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B)
            {
                compression = NbtCompression.GZip;
                source = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            }
            else if (data.Length >= 2 && data[0] == 0x78 && ((data[0] << 8) | data[1]) % 31 == 0)
            {
                if ((data[1] & 0x20) != 0)
                    throw new NbtFormatException("zlib preset dictionary is not supported.", 1);
                compression = NbtCompression.ZLib;
                source = new DeflateStream(new MemoryStream(data, 2, data.Length - 2), CompressionMode.Decompress);
            }
            else
            {
                compression = NbtCompression.None;
                source = new MemoryStream(data);
            }
            NbtTag tag;
            try
            {
                using (source)
                    tag = new NbtReader(source).Read(out name);
            }
            catch (InvalidDataException ex)
            {
                throw new NbtFormatException("Corrupt " + compression + " data: " + ex.Message, -1);
            }
            if (tag == null || tag.Type != NbtTagType.Compound)
                throw new NbtFormatException("Root tag has to be Compound.", 0);
            tag.LoadedCompression = compression;
            return tag;
        }

        /// <summary>Saves to a file (replacing its contents completely). With compress == null the compression the
        /// tag was loaded with is used, or GZip if unknown; true = GZip, false = none.</summary>
        public void Save(string path, string name = "", bool? compress = null)
        {
            if (Type != NbtTagType.Compound)
                throw new NotSupportedException();
            NbtCompression mode = compress.HasValue
                ? (compress.Value ? NbtCompression.GZip : NbtCompression.None)
                : (LoadedCompression ?? NbtCompression.GZip);
            // Serialize fully first so a failure can't leave a half-written file; WriteAllBytes truncates.
            File.WriteAllBytes(path, Serialize(name, mode));
        }
        public void Write(Stream stream, string name = "", bool compress = false)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");
            if (!stream.CanWrite)
                throw new ArgumentException("Can't write to stream.", "stream");
            byte[] data = Serialize(name, compress ? NbtCompression.GZip : NbtCompression.None);
            stream.Write(data, 0, data.Length);
        }

        /// <summary>Serializes this tag (with the given root name) to a byte array.</summary>
        public byte[] Serialize(string name = "", NbtCompression compression = NbtCompression.None)
        {
            MemoryStream raw = new MemoryStream();
            new NbtWriter(raw).Write(name, this);
            byte[] rawBytes = raw.ToArray();
            if (compression == NbtCompression.None)
                return rawBytes;
            MemoryStream result = new MemoryStream();
            if (compression == NbtCompression.GZip)
            {
                using (Stream gz = new GZipStream(result, CompressionMode.Compress, true))
                    gz.Write(rawBytes, 0, rawBytes.Length);
            }
            else
            {
                result.WriteByte(0x78);
                result.WriteByte(0x9C);
                using (Stream df = new DeflateStream(result, CompressionMode.Compress, true))
                    df.Write(rawBytes, 0, rawBytes.Length);
                uint a = 1, b = 0;
                foreach (byte x in rawBytes)
                {
                    a = (a + x) % 65521;
                    b = (b + a) % 65521;
                }
                uint adler = (b << 16) | a;
                result.WriteByte((byte)(adler >> 24));
                result.WriteByte((byte)(adler >> 16));
                result.WriteByte((byte)(adler >> 8));
                result.WriteByte((byte)adler);
            }
            return result.ToArray();
        }
        #endregion

        #region Creating Tags
        public static NbtTag Create(object value)
        {
            return new NbtTagValue(value);
        }
        public static NbtTag CreateList(NbtTagType type)
        {
            return new NbtTagList(type);
        }
        public static NbtTag CreateList(NbtTagType type, params object[] values)
        {
            NbtTag list = new NbtTagList(type);
            list.Add(values);
            return list;
        }
        public static NbtTag CreateCompound()
        {
            return new NbtTagCompound();
        }
        public static NbtTag CreateCompound(params object[] values)
        {
            NbtTag compound = new NbtTagCompound();
            compound.Add(values);
            return compound;
        }
        public static NbtTag CreateCompound(string[] keys, object[] values)
        {
            NbtTag compound = new NbtTagCompound();
            compound.Add(keys, values);
            return compound;
        }
        #endregion

        #region List/Compound members
        public virtual NbtTagType ListType
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }
        public virtual int Count
        {
            get { throw new NotSupportedException(); }
        }

        public virtual NbtTag this[int index]
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }
        public virtual NbtTag this[string key]
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public void Add(params object[] values)
        {
            if (values == null)
                throw new ArgumentNullException("values");
            if (this is NbtTagList)
                foreach (object value in values)
                    Add(value);
            else if (this is NbtTagCompound)
            {
                if (values.Length % 2 != 0)
                    throw new ArgumentException("The number of keys and values has to be equal.");
                for (int i = 0; i < values.Length; i += 2)
                    Add((string)values[i], values[i + 1]);
            }
            else throw new NotSupportedException();
        }
        public void Add(string[] keys, object[] values)
        {
            if (keys == null)
                throw new ArgumentNullException("keys");
            if (values == null)
                throw new ArgumentNullException("values");
            if (!(this is NbtTagCompound))
                throw new NotSupportedException();
            if (keys.Length != values.Length)
                throw new ArgumentException("The number of keys and values has to be equal.");
            for (int i = 0; i < keys.Length; i++)
                Add(keys[i], values[i]);
        }
        public NbtTag Add(object value)
        {
            if (value is NbtTag)
                return Add((NbtTag)value);
            return Add(new NbtTagValue(value));
        }
        public virtual NbtTag Add(NbtTag item)
        {
            throw new NotSupportedException();
        }
        public NbtTag Add(string key, object value)
        {
            if (value is NbtTag)
                return Add(key, (NbtTag)value);
            return Add(key, new NbtTagValue(value));
        }
        public virtual NbtTag Add(string key, NbtTag value)
        {
            throw new NotSupportedException();
        }
        public NbtTag Insert(int index, object value)
        {
            if (value is NbtTag)
                return Insert(index, (NbtTag)value);
            return Insert(index, new NbtTagValue(value));
        }
        public virtual NbtTag Insert(int index, NbtTag item)
        {
            throw new NotSupportedException();
        }

        public virtual bool TryGet(string key, out NbtTag tag)
        {
            throw new NotSupportedException();
        }
        internal virtual void RenameChild(NbtTag item, string name)
        {
            throw new NotSupportedException();
        }
        public virtual bool Contains(string key)
        {
            throw new NotSupportedException();
        }
        public virtual int IndexOf(object value)
        {
            throw new NotSupportedException();
        }

        protected virtual void Remove(NbtTag item)
        {
            throw new NotSupportedException();
        }
        public virtual void RemoveAt(int index)
        {
            throw new NotSupportedException();
        }
        public virtual void Clear()
        {
            throw new NotSupportedException();
        }

        public virtual IEnumerator<NbtTag> GetEnumerator()
        {
            throw new NotSupportedException();
        }
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
        #endregion

        #region ToString()
        public override sealed string ToString()
        {
            return ToString(0);
        }

        internal abstract string ToString(int indent);
        #endregion

        #region Operators
        public static explicit operator byte(NbtTag tag)
        {
            return (byte)tag.Value;
        }
        public static explicit operator short(NbtTag tag)
        {
            return (short)tag.Value;
        }
        public static explicit operator int(NbtTag tag)
        {
            return (int)tag.Value;
        }
        public static explicit operator long(NbtTag tag)
        {
            return (long)tag.Value;
        }
        public static explicit operator float(NbtTag tag)
        {
            return (float)tag.Value;
        }
        public static explicit operator double(NbtTag tag)
        {
            return (double)tag.Value;
        }
        public static explicit operator byte[](NbtTag tag)
        {
            return (byte[])tag.Value;
        }
        public static explicit operator string(NbtTag tag)
        {
            return tag.Value + "";
        }
        public static explicit operator long[](NbtTag tag)
        {
            return (long[])tag.Value;
        }
        public static explicit operator int[](NbtTag tag)
        {
            return (int[])tag.Value;
        }
        #endregion
    }
}
