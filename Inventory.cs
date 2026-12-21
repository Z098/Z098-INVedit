using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Minecraft.NBT;

namespace INVedit
{
	/// <summary>Reads and writes the Inventory list of a player or .inv file.</summary>
	public static class Inventory
	{
		/// <summary>Fills the slots from an Inventory list.</summary>
		public static void Load(NbtTag inventory, Dictionary<byte, ItemSlot> slots)
		{
			try {
				foreach (ItemSlot slot in slots.Values) slot.Item = null;
				foreach (NbtTag tag in inventory) {
					byte slot = (byte)tag["Slot"];
					byte count = (byte)tag["Count"];
					if (count == 0) continue;
					if (!slots.ContainsKey(slot)) {
						MessageBox.Show("Unknown slot '"+slot+"', discarded item.",
						                "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
						continue;
					}
					ItemSlot itemSlot = slots[slot];
					itemSlot.Item = new Item(tag);
				}
			} finally { foreach (ItemSlot slot in slots.Values) slot.Refresh(); }
		}
		
		/// <summary>
		/// Replaces the parent's Inventory list with the items in the slots. Digit-only text ids
		/// are written as TAG_Short; the slot items themselves are not changed, so after a failed
		/// save they are counted again (see <see cref="FixStringIds"/>).
		/// </summary>
		/// <returns>The number of ids converted in the written list.</returns>
		public static int Save(NbtTag parent, Dictionary<byte, ItemSlot> slots)
		{
			NbtTag inventory = NbtTag.CreateList(NbtTagType.Compound);
			parent["Inventory"] = inventory; // replaces in place, keeping the key's position
			inventory = parent["Inventory"];
			int converted = 0;
			foreach (ItemSlot slot in slots.Values) {
				if (slot.Item == null) continue;
				NbtTag item = slot.Item.tag.Clone();
				if (Item.FixStringId(item)) converted++;
				inventory.Add(item);
			}
			return converted;
		}

		/// <summary>Converts the slot items' digit-only ids, after a successful save.</summary>
		public static void FixStringIds(Dictionary<byte, ItemSlot> slots)
		{
			foreach (ItemSlot slot in slots.Values)
				if (slot.Item != null) Item.FixStringId(slot.Item.tag);
		}
	}
}
