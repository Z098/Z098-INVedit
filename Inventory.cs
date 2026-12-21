using System;
using System.Collections.Generic;
using System.Windows.Forms;
using INVedit.Formats;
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
				// A player's DataVersion tells the era better than a single item can.
				IEraAdapter adapter = EraAdapterBase.ForPlayer(inventory.Parent);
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
					itemSlot.Item = adapter == null ? new Item(tag) : new Item(tag, adapter);
				}
			} finally { foreach (ItemSlot slot in slots.Values) slot.Refresh(); }
		}
		
		/// <summary>
		/// Whether the player or .inv compound, as loaded, is in the 1.7 format: it has no
		/// DataVersion and no 1.8 player key, and without a 1.7 player key its list is not
		/// made of text names only.
		/// </summary>
		static bool UsesNumericIds(NbtTag parent)
		{
			if (parent.Contains("DataVersion")) return false;
			IEraAdapter player = EraAdapterBase.ForPlayer(parent);
			if (player != null) return player.Era == FormatEra.A;
			if (!parent.Contains("Inventory")) return true;
			bool named = false;
			foreach (NbtTag item in parent["Inventory"]) {
				NbtTag id;
				if (!item.TryGet("id", out id)) continue;
				if (NbtNumbers.IsInteger(id)) return true;
				named |= EraAdapterBase.Infer(item).Era == FormatEra.B;
			}
			return !named;
		}
		
		/// <summary>
		/// Replaces the parent's Inventory list with the items in the slots. In a 1.7 file,
		/// digit-only text ids are written as TAG_Short (never in later formats). The slot
		/// items themselves are not changed, so after a failed
		/// save they are counted again (see <see cref="FixStringIds"/>).
		/// </summary>
		/// <returns>The number of ids converted in the written list.</returns>
		public static int Save(NbtTag parent, Dictionary<byte, ItemSlot> slots)
		{
			bool numericIds = UsesNumericIds(parent); // before the list is replaced
			NbtTag inventory = NbtTag.CreateList(NbtTagType.Compound);
			parent["Inventory"] = inventory; // replaces in place, keeping the key's position
			inventory = parent["Inventory"];
			int converted = 0;
			foreach (ItemSlot slot in slots.Values) {
				if (slot.Item == null) continue;
				NbtTag item = slot.Item.tag.Clone();
				if (numericIds && slot.Item.Era == FormatEra.A && Item.FixStringId(item))
					converted++;
				inventory.Add(item);
			}
			return converted;
		}

		/// <summary>Converts the slot items' digit-only ids, after a successful save.</summary>
		public static void FixStringIds(Dictionary<byte, ItemSlot> slots)
		{
			foreach (ItemSlot slot in slots.Values)
				if (slot.Item != null && slot.Item.Era == FormatEra.A)
					Item.FixStringId(slot.Item.tag);
		}
	}
}
