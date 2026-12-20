using System;
using System.Collections.Generic;

namespace Minecraft.NBT
{
	class NbtTagCompound : NbtTag
	{
		// Insertion-ordered: _items keeps order, _dict gives O(1) lookup.
		List<NbtTag> _items = new List<NbtTag>();
		Dictionary<string, NbtTag> _dict = new Dictionary<string, NbtTag>();
		
		public override NbtTagType Type {
			get { return NbtTagType.Compound; }
		}
		
		public override int Count { get { return _items.Count; } }
		
		public override NbtTag this[string key] {
			get { return _dict[key]; }
			set {
				if (key == null)
					throw new ArgumentNullException("key");
				if (value == null)
					throw new ArgumentNullException("value");
				if (value.Parent != null)
					value = value.Clone();
				NbtTag old;
				if (_dict.TryGetValue(key, out old)) {
					// Replace in place so the key keeps its position.
					int index = _items.IndexOf(old);
					old._name = null;
					old.Parent = null;
					_items[index] = value;
				} else _items.Add(value);
				_dict[key] = value;
				value._name = key;
				value.Parent = this;
			}
		}
		
		internal override NbtTag Clone()
		{
			NbtTagCompound compound = new NbtTagCompound();
			foreach (NbtTag tag in this) compound.Add(tag.Name, tag);
			return compound;
		}
		
		public override NbtTag Add(string key, NbtTag item)
		{
			if (key == null)
				throw new ArgumentNullException("key");
			if (item == null)
				throw new ArgumentNullException("item");
			if (item.Parent != null)
				item = item.Clone();
			_dict.Add(key, item);
			_items.Add(item);
			item._name = key;
			item.Parent = this;
			return item;
		}
		
		public override bool Contains(string key)
		{
			return _dict.ContainsKey(key);
		}
		
		public override bool TryGet(string key, out NbtTag tag)
		{
			return _dict.TryGetValue(key, out tag);
		}
		
		internal override void RenameChild(NbtTag item, string name)
		{
			_dict.Remove(item._name);
			_dict.Add(name, item);
			item._name = name;
		}
		
		protected override void Remove(NbtTag item)
		{
			_dict.Remove(item.Name);
			_items.Remove(item);
			item._name = null;
			item.Parent = null;
		}
		public override void Clear()
		{
			foreach (NbtTag item in _items) {
				item._name = null;
				item.Parent = null;
			}
			_items.Clear();
			_dict.Clear();
		}
		
		public override IEnumerator<NbtTag> GetEnumerator()
		{
			return _items.GetEnumerator();
		}
		
		internal override string ToString(int indent)
		{
			string str = new string(' ', indent*2);
			str += "TAG_Compound";
			if (Name != null)
				str += "(\""+Name+"\")";
			str += ": "+Count;
			if (Count == 1)
				str += " entry";
			else str += " entries";
			if (Count != 0) {
				str += "\n"+new string(' ', indent*2)+"{\n";
				foreach (NbtTag tag in this)
					str += tag.ToString(indent+2)+"\n";
				str += new string(' ', indent*2)+"}";
			}
			return str;
		}
	}
}
