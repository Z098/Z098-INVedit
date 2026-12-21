using System;
using System.IO;

namespace Minecraft.NBT
{
    /// <summary>
    /// A whole NBT file: the root compound together with the root name and compression it was
    /// read with, so that saving does not lose either of them.
    /// </summary>
    public sealed class NbtDocument
    {
        /// <summary>The root compound. Edits are made directly on this tree.</summary>
        public NbtTag Root { get; }

        /// <summary>The name of the root tag, often empty.</summary>
        public string RootName { get; }

        /// <summary>The compression used by <see cref="Serialize"/> and <see cref="Save"/>.
        /// </summary>
        public NbtCompression Compression { get; }

        /// <summary>Wraps a tree that was built or loaded elsewhere.</summary>
        /// <param name="root">The root compound.</param>
        /// <param name="rootName">The root tag name.</param>
        /// <param name="compression">The compression to save with. Null means the one the
        /// root was loaded with (<see cref="NbtTag.LoadedCompression"/>), or GZip if it was
        /// not loaded.</param>
        /// <exception cref="ArgumentNullException">The root or the name is null.</exception>
        /// <exception cref="ArgumentException">The root is not a compound.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The compression is not a defined
        /// <see cref="NbtCompression"/> value.</exception>
        public NbtDocument(NbtTag root, string rootName = "",
            NbtCompression? compression = null)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));
            if (rootName == null)
                throw new ArgumentNullException(nameof(rootName));
            if (root.Type != NbtTagType.Compound)
                throw new ArgumentException("Root tag has to be Compound.", nameof(root));
            NbtCompression mode =
                compression ?? root.LoadedCompression ?? NbtCompression.GZip;
            // Serialize would otherwise write an undefined value as zlib.
            if (!Enum.IsDefined(typeof(NbtCompression), mode))
                throw new ArgumentOutOfRangeException(nameof(compression));
            Root = root;
            RootName = rootName;
            Compression = mode;
        }

        /// <summary>Parses NBT bytes; GZip, zlib or uncompressed is detected from the header.
        /// </summary>
        /// <param name="data">The file contents.</param>
        /// <returns>The document, remembering root name and compression.</returns>
        /// <exception cref="ArgumentNullException">The data is null.</exception>
        /// <exception cref="NbtFormatException">The data is not valid NBT.</exception>
        public static NbtDocument Parse(byte[] data)
        {
            string name;
            NbtTag root = NbtTag.Deserialize(data, out name);
            // The constructor takes over the compression that Deserialize detected.
            return new NbtDocument(root, name);
        }

        /// <summary>Reads a file.</summary>
        /// <param name="path">The file to read.</param>
        /// <returns>The document, remembering root name and compression.</returns>
        /// <exception cref="IOException">The file cannot be read.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the file is denied, or
        /// the path is a folder.</exception>
        /// <exception cref="NbtFormatException">The file is not valid NBT.</exception>
        public static NbtDocument Load(string path)
        {
            return Parse(File.ReadAllBytes(path));
        }

        /// <summary>Writes the tree to bytes with its root name and compression.</summary>
        /// <returns>The file contents.</returns>
        public byte[] Serialize()
        {
            return Root.Serialize(RootName, Compression);
        }

        /// <summary>Replaces a file with this document. This is a plain overwrite: it makes no
        /// backup and is not atomic.</summary>
        /// <param name="path">The file to write.</param>
        /// <exception cref="IOException">The file cannot be written.</exception>
        /// <exception cref="UnauthorizedAccessException">Access to the file is denied, the
        /// file is read-only, or the path is a folder.</exception>
        public void Save(string path)
        {
            // Serialize fully first, so a serialization failure leaves the file untouched.
            byte[] data = Serialize();
            File.WriteAllBytes(path, data);
        }
    }
}
