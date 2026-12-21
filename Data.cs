using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Resources;
using System.Text.RegularExpressions;

namespace INVedit
{
    /// <summary>Item, group and enchantment tables read from the files beside the exe.</summary>
    internal static class Data
    {
        /// <summary>Image files already loaded, by the path used in items.txt.</summary>
        static readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        /// <summary>All item icons; index 0 is the unknown-item icon.</summary>
        public static readonly ImageList list =
            new ImageList() { ColorDepth = ColorDepth.Depth32Bit };
        /// <summary>Items by numeric id (as text), then by damage value.</summary>
        public static readonly Items items = new Items();
        /// <summary>Item list groups by name.</summary>
        public static readonly Dictionary<string, Group> groups = new Dictionary<string, Group>();
        /// <summary>Item ids that at least one enchantment applies to.</summary>
        public static readonly List<string> enchantable = new List<string>();
        /// <summary>Enchantments of items.txt, by enchantment id.</summary>
        public static readonly Dictionary<string, Enchantment> enchantments =
            new Dictionary<string, Enchantment>();
        /// <summary>Numeric item ids mapped to the 1.8-1.12 registry names.</summary>
        public static readonly LegacyIdMap legacyIds = new LegacyIdMap();

        /// <summary>Icon shown for an item that is not in the tables.</summary>
        public static Image unknown;
        /// <summary>The ":version" option of items.txt.</summary>
        public static int version = int.MinValue;
        /// <summary>The ":mc-version" text of items.txt, shown in the main window.</summary>
        public static string mcVersion = "";

        /// <summary>
        /// When true (headless self test), parse errors are thrown instead of shown in a dialog.
        /// </summary>
        public static bool Headless;

        /// <summary>The id map file, expected in the same folder as items.txt.</summary>
        public const string LegacyIdsFile = "legacy-ids.txt";

        /// <summary>Loads items.txt, then the id map beside it, replacing earlier data.</summary>
        /// <param name="path">Path of items.txt; image paths are relative to the current
        /// directory.</param>
        public static void Init(string path)
        {
            // Re-initialisation (self test, tests) starts from empty tables.
            items.Clear(); groups.Clear(); enchantable.Clear(); enchantments.Clear();
            images.Clear(); list.Images.Clear(); legacyIds.Clear();
            ResourceManager resources =
                new ResourceManager("INVedit.Resources", typeof(Data).Assembly);
            unknown = (Image)resources.GetObject("unknown");
            list.Images.Add(unknown);

            string[] lines = File.ReadAllLines(path);
            for (int i = 1; i <= lines.Length; ++i)
            {
                try
                {
                    string line = lines[i - 1].TrimStart();
                    if (line == "" || line[0] == '#') continue;
                    string[] split;
                    if (line[0] == ':')
                    {
                        split = line.Split(
                            new char[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        switch (split[0].ToLower())
                        {
                            case ":version":
                                try { version = int.Parse(split[1]); }
                                catch (Exception e)
                                {
                                    throw new DataException(
                                        "Failed to parse option " + split[0] + ".", e);
                                }
                                break;
                            case ":mc-version":
                                mcVersion = split[1];
                                break;
                            default:
                                throw new DataException("Unknown option '" + split[0] + "'.");
                        }
                        continue;
                    }
                    split = line.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    Exception ex = new DataException("Invalid number of colums.");
                    if (line[0] == '~') { if (split.Length != 4) throw ex; }
                    else if (line[0] == '+') { if (split.Length != 5) throw ex; }
                    else { if (split.Length < 4 || split.Length > 5) throw ex; }
                    if (line[0] == '~')
                    {
                        string name = split[1].Replace('_', ' ');
                        short icon;
                        try { icon = short.Parse(split[2]); }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to parse column 'ICON'.", e);
                        }
                        if (!items.ContainsKey(icon + ""))
                            throw new DataException(
                                "Invalid item id '" + icon + "' in column 'ICON'.");
                        int imageIndex = items["" + icon][0 + ""].imageIndex;
                        string[] l = split[3].Split(
                            new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        Group group = new Group(name, imageIndex);
                        foreach (string nn in l)
                        {
                            string n = nn;
                            string s;
                            short d = -1;
                            if (n.IndexOf('~') != -1)
                            {
                                string[] sp = n.Split('~');
                                n = sp[0];
                                try { d = short.Parse(sp[1]); }
                                catch (Exception e)
                                {
                                    throw new DataException("Failed to parse column 'ITEMS'.", e);
                                }
                            }
                            try { s = n; }
                            catch (Exception e)
                            {
                                throw new DataException("Failed to parse column 'ITEMS'.", e);
                            }
                            if (!items.ContainsKey(s))
                                throw new DataException(
                                    "Invalid item id '" + s + "' in column 'ITEMS'.");
                            if (d == -1) foreach (Item item in items[s].Values) group.Add(item);
                            else if (items[s].ContainsKey(d + "")) group.Add(items[s][d + ""]);
                            else throw new DataException(
                                "Invalid item damage '" + d + "' in column 'ITEMS'.");
                        }
                        groups.Add(name, group);
                    }
                    else if (line[0] == '+')
                    {
                        string id;
                        try { id = split[1]; }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to parse column 'EID'.", e);
                        }
                        string name = split[2].Replace('_', ' ');
                        short max;
                        try { max = short.Parse(split[3]); }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to parse column 'MAX'.", e);
                        }
                        string[] l = split[4].Split(
                            new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        List<string> itemList = new List<string>();
                        foreach (string nn in l)
                        {
                            string n = nn;
                            string s;
                            try { s = n; }
                            catch (Exception e)
                            {
                                throw new DataException("Failed to parse column 'ITEMS'.", e);
                            }
                            if (!items.ContainsKey(s))
                                throw new DataException(
                                    "Invalid item id '" + s + "' in column 'ITEMS'.");
                            enchantable.Add(s);
                            itemList.Add(s);
                        }
                        enchantments.Add(id, new Enchantment(id, name, max, itemList));
                    }
                    else
                    {
                        string name = split[1].Replace('_', ' ');
                        string id;
                        try { id = split[0]; }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to parse column 'ID'.", e);
                        }
                        Image image;
                        try { image = LoadImage(split[2]); }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to load image '" + split[2] +
                                                    "' (" + e.Message + ").", e);
                        }
                        string[] cords = split[3].Split(',');
                        if (cords.Length != 2)
                            throw new DataException("Failed to parse column 'CORDS'.");
                        int x, y;
                        try
                        {
                            x = int.Parse(cords[0]);
                            y = int.Parse(cords[1]);
                        }
                        catch (Exception e)
                        {
                            throw new DataException("Failed to parse column 'CORDS'.", e);
                        }
                        if (x < 0 || y < 0 ||
                            x * 16 + 16 > image.Width || y * 16 + 16 > image.Height)
                            throw new DataException("Invalid image cords " + x + "," + y + ".");
                        byte stack = 64;
                        byte preferred = 0;
                        short damage = 0;
                        short maxDamage = 0;
                        bool brackets = false;
                        if (split.Length == 5)
                        {
                            string str = split[4];
                            char chr = ' ';
                            if (str[0] == '(')
                            {
                                if (str[str.Length - 1] != ')')
                                    throw new DataException("Failed to parse column 'DAMAGE'.");
                                str = str.Substring(1, str.Length - 2);
                                brackets = true;
                            }
                            if (str[0] == '+' || str[0] == 'x')
                            {
                                chr = str[0];
                                str = str.Substring(1, str.Length - 1);
                            }
                            short val;
                            try { val = short.Parse(str); }
                            catch (Exception e)
                            {
                                throw new DataException("Failed to parse column 'DAMAGE'.", e);
                            }
                            switch (chr)
                            {
                                case '+':
                                    if (brackets || val <= 0)
                                        throw new DataException("Failed to parse column 'DAMAGE'.");
                                    stack = 1;
                                    maxDamage = val;
                                    break;
                                case 'x':
                                    if (val <= 0)
                                        throw new DataException("Failed to parse column 'DAMAGE'.");
                                    if (val > 255)
                                        throw new DataException("Failed to parse column 'DAMAGE'.");
                                    if (brackets) preferred = (byte)val;
                                    else stack = (byte)val;
                                    break;
                                default:
                                    if (brackets)
                                        throw new DataException("Failed to parse column 'DAMAGE'.");
                                    damage = val;
                                    break;
                            }
                        }
                        if (preferred == 0)
                            preferred = stack;
                        items.Add(new Item(
                            id, name, stack, preferred, damage, maxDamage, image, x, y));
                    }
                }
                catch (Exception e)
                {
                    Logger.Error("items.txt error at line " + i, e);
                    if (Headless)
                        throw new DataException(
                            "items.txt error at line " + i + ": " + e.Message);
                    // Cancel stops reading items.txt; the id map is still loaded below.
                    if (!ContinueAfterError("Error at line " + i + ": " + e.Message))
                        break;
                }
            }

            LoadLegacyIds(Path.Combine(
                Path.GetDirectoryName(Path.GetFullPath(path)), LegacyIdsFile));
        }

        /// <summary>Reads the id map; a missing or bad file leaves the map empty.</summary>
        static void LoadLegacyIds(string path)
        {
            try
            {
                legacyIds.Load(File.ReadAllLines(path));
            }
            catch (Exception e)
            {
                Logger.Error(LegacyIdsFile + " could not be loaded", e);
                if (Headless)
                    throw new DataException(LegacyIdsFile + " error: " + e.Message, e);
                ContinueAfterError(LegacyIdsFile + " error: " + e.Message);
            }
        }

        /// <summary>Shows a data file error; returns false if the user pressed Cancel.</summary>
        static bool ContinueAfterError(string message)
        {
            return MessageBox.Show(
                message + "\n\nDetails were saved to the log file:\n" + Logger.CurrentLogPath,
                "Warning", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning)
                != DialogResult.Cancel;
        }

        /// <summary>Loads an image file once and returns the cached copy afterwards.</summary>
        static Image LoadImage(string path)
        {
            if (images.ContainsKey(path)) return images[path];
            using (Bitmap bmp = new Bitmap(path))
            {
                Image image = new Bitmap(bmp);
                images[path] = image;
                return image;
            }
        }

        /// <summary>Items by id, then by damage value.</summary>
        internal class Items : Dictionary<String, Dictionary<String, Item>>
        {
            /// <summary>Adds an item under its id and damage value.</summary>
            public void Add(Item item)
            {
                Dictionary<string, Item> list;
                if (ContainsKey(item.id)) list = this[item.id];
                else { list = new Dictionary<string, Item>(); Add(item.id, list); }
                list.Add(item.damage + "", item);
            }
        }

        /// <summary>One line of the item table.</summary>
        internal class Item
        {
            /// <summary>Numeric item id as text.</summary>
            public readonly string id;
            /// <summary>Display name.</summary>
            public readonly string name;
            /// <summary>Largest stack size.</summary>
            public readonly byte stack;
            /// <summary>Count given to a newly placed stack.</summary>
            public readonly byte preferred;
            /// <summary>Damage value that selects this variant.</summary>
            public readonly short damage;
            /// <summary>Durability; 0 for items without it.</summary>
            public readonly short maxDamage;
            /// <summary>Index of the icon in <see cref="Data.list"/>.</summary>
            public readonly int imageIndex;

            /// <summary>Creates the entry and cuts its icon at (x, y) from the image.</summary>
            internal Item(string id, string name, byte stack, byte preferred, short damage,
                          short maxDamage, Image image, int x, int y)
            {
                this.id = id;
                this.name = name;
                this.stack = stack;
                this.preferred = preferred;
                this.damage = damage;
                this.maxDamage = maxDamage;

                Bitmap b = new Bitmap(16, 16);
                using (Graphics g = Graphics.FromImage(b))
                    g.DrawImage(image, new Rectangle(0, 0, 16, 16),
                                new Rectangle(x * 16, y * 16, 16, 16), GraphicsUnit.Pixel);

                imageIndex = Data.list.Images.Count;
                Data.list.Images.Add(b);
            }
        }

        /// <summary>A named set of items in the item list.</summary>
        internal class Group
        {
            /// <summary>Group name.</summary>
            public readonly string name;
            /// <summary>Icon of the group button.</summary>
            public readonly int imageIndex;
            /// <summary>Items in the group.</summary>
            public readonly List<Item> items = new List<Item>();

            /// <summary>Creates an empty group.</summary>
            internal Group(string name, int imageIndex)
            {
                this.name = name;
                this.imageIndex = imageIndex;
            }
            /// <summary>Adds an item to the group.</summary>
            internal void Add(Item item)
            {
                items.Add(item);
            }
        }

        /// <summary>One enchantment and the items it applies to.</summary>
        internal class Enchantment
        {
            /// <summary>Numeric enchantment id as text.</summary>
            public readonly string id;
            /// <summary>Display name.</summary>
            public readonly string name;
            /// <summary>Highest normal level.</summary>
            public readonly short max;
            /// <summary>Numeric ids of the items it applies to.</summary>
            public readonly List<string> items;

            /// <summary>Creates an enchantment.</summary>
            internal Enchantment(string id, string name, short max, List<string> items)
            {
                this.id = id;
                this.name = name;
                this.max = max;
                this.items = items;
            }
            /// <summary>The display name, as shown in the enchantment list.</summary>
            public override string ToString() { return name; }
        }

        /// <summary>One entry of legacy-ids.txt.</summary>
        internal class LegacyId
        {
            /// <summary>Numeric item or block id as text.</summary>
            public readonly string id;
            /// <summary>Registry name used by Minecraft 1.8-1.12, with "minecraft:".</summary>
            public readonly string name;
            /// <summary>False for a block that has no item in 1.8-1.12.</summary>
            public readonly bool hasItem;

            /// <summary>Creates an entry.</summary>
            internal LegacyId(string id, string name, bool hasItem)
            {
                this.id = id;
                this.name = name;
                this.hasItem = hasItem;
            }
        }

        /// <summary>
        /// The numeric id to 1.8-1.12 registry name map, plus the enchantments that exist only
        /// there. Only entries with an item form translate, so that translation is one-to-one.
        /// </summary>
        internal class LegacyIdMap
        {
            /// <summary>A valid namespaced registry name.</summary>
            static readonly Regex NamePattern = new Regex("^minecraft:[a-z0-9_]+$");

            /// <summary>Every entry by numeric id.</summary>
            readonly Dictionary<string, LegacyId> byId = new Dictionary<string, LegacyId>();
            /// <summary>Numeric id by name, only for entries with an item form.</summary>
            readonly Dictionary<string, string> byName = new Dictionary<string, string>();

            /// <summary>Era B (1.8-1.12) enchantments by id; 1.7 does not have them.</summary>
            public readonly Dictionary<string, Enchantment> eraBEnchantments =
                new Dictionary<string, Enchantment>();

            /// <summary>Every entry, including blocks without an item form.</summary>
            public IEnumerable<LegacyId> Entries { get { return byId.Values; } }

            /// <summary>Empties the map.</summary>
            public void Clear()
            {
                byId.Clear(); byName.Clear(); eraBEnchantments.Clear();
            }

            /// <summary>Gets the 1.8-1.12 item name for a numeric id.</summary>
            /// <returns>False if the id is unknown or has no item in 1.8-1.12.</returns>
            public bool TryGetName(string id, out string name)
            {
                LegacyId entry;
                name = byId.TryGetValue(id, out entry) && entry.hasItem ? entry.name : null;
                return name != null;
            }

            /// <summary>Gets the numeric item id for a namespaced 1.8-1.12 name.</summary>
            /// <returns>False if no item has that name.</returns>
            public bool TryGetId(string name, out string id)
            {
                return byName.TryGetValue(name, out id);
            }

            /// <summary>Replaces the map with the content of legacy-ids.txt.</summary>
            /// <exception cref="DataException">A line is invalid; the map is left empty.
            /// </exception>
            public void Load(string[] lines)
            {
                Clear();
                int number = 0;
                try
                {
                    while (number < lines.Length)
                    {
                        string line = lines[number++].Trim();
                        if (line == "" || line[0] == '#') continue;
                        // Long item lists continue on the next line after a comma.
                        while (line.EndsWith(",") && number < lines.Length)
                            line += lines[number++].Trim();
                        string[] split = line.Split(
                            new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (split[0] == "+") AddEnchantment(split);
                        else AddId(split);
                    }
                }
                catch (Exception e)
                {
                    Clear();
                    throw new DataException("Line " + number + ": " + e.Message, e);
                }
            }

            /// <summary>Adds an "ID NAME [-]" line.</summary>
            void AddId(string[] split)
            {
                if (split.Length < 2 || split.Length > 3 || (split.Length == 3 && split[2] != "-"))
                    throw new DataException("Invalid number of columns.");
                short number = short.Parse(split[0]);
                if (!NamePattern.IsMatch(split[1]))
                    throw new DataException("Invalid name '" + split[1] + "'.");
                LegacyId entry = new LegacyId(number.ToString(), split[1], split.Length == 2);
                byId.Add(entry.id, entry);
                if (entry.hasItem) byName.Add(entry.name, entry.id);
            }

            /// <summary>Adds a "+ EID NAME MAX ERA ITEMS" line.</summary>
            void AddEnchantment(string[] split)
            {
                if (split.Length != 6 || split[4] != "B")
                    throw new DataException("Invalid enchantment line.");
                List<string> itemList = new List<string>(split[5].Split(
                    new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                foreach (string item in itemList)
                    if (!byId.ContainsKey(item))
                        throw new DataException("Unmapped item id '" + item + "'.");
                // Later code reads the id as a number, so reject anything else here.
                short id, max;
                if (!short.TryParse(split[1], out id) || id < 0)
                    throw new DataException("Invalid enchantment id '" + split[1] + "'.");
                if (!short.TryParse(split[3], out max) || max <= 0)
                    throw new DataException("Invalid maximum level '" + split[3] + "'.");
                if (itemList.Count == 0)
                    throw new DataException("Empty item list.");
                eraBEnchantments.Add(id.ToString(), new Enchantment(
                    id.ToString(), split[2].Replace('_', ' '), max, itemList));
            }
        }
    }

    /// <summary>A data file (items.txt, legacy-ids.txt) is invalid.</summary>
    public class DataException : Exception
    {
        /// <summary>Creates the exception without a message.</summary>
        public DataException() : base() { }
        /// <summary>Creates the exception with a message.</summary>
        public DataException(string message) : base(message) { }
        /// <summary>Creates the exception with a message and its cause.</summary>
        public DataException(string message, Exception innerException)
            : base(message, innerException) { }
    }
}
