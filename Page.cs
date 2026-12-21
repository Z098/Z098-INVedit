using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Resources;
using INVedit.Formats;
using INVedit.Model;
using INVedit.Saves;

namespace INVedit
{
	/// <summary>The tab of one open file: its slots and the damage and count boxes.</summary>
	public class Page : TabPage
	{
		static ResourceManager resources;
		static Image head, chest, pants, boots, offhand;
		
		/// <summary>The offhand slot; shown, and listed in <see cref="slots"/>, only when the
		/// tab has one.</summary>
		ItemSlot offhandSlot;
		/// <summary>The Inventory and Ender Chest tabs.</summary>
		TabControl views;
		
		/// <summary>The frame of all slots; its title names the format.</summary>
		GroupBox boxInventory;
		/// <summary>The selected item's damage or variant.</summary>
		NumericUpDown boxDamage;
		/// <summary>The selected item's count.</summary>
		NumericUpDown boxCount;
		
		/// <summary>The slot that the number boxes edit, or null.</summary>
		public ItemSlot selected = null;
		/// <summary>The path of the tab's file, or null for a new tab.</summary>
		public string file = null;
		/// <summary>Not used; kept from the original code.</summary>
		public bool world = false;
		/// <summary>Whether there are unsaved changes.</summary>
		public bool changed = false;
		/// <summary>The slots of the Inventory list by Slot byte.</summary>
		public Dictionary<byte, ItemSlot> slots = new Dictionary<byte, ItemSlot>();
		/// <summary>The Ender Chest slots by Slot byte.</summary>
		public Dictionary<byte, ItemSlot> enderSlots = new Dictionary<byte, ItemSlot>();
		/// <summary>The tab's items, with what its file holds that the slots do not show.
		/// </summary>
		internal PlayerInventory inventory = new PlayerInventory();
		/// <summary>The file as it was opened or last saved, or null.</summary>
		internal WorldFile source;
		/// <summary>How the tab's items are stored; a new tab is 1.7.</summary>
		IEraAdapter adapter = EraAAdapter.Instance;

		/// <summary>The tab's format for the diagnostics report; no file name.</summary>
		internal string EraSummary
		{
			get {
				return "era " + adapter.Era + " (" + adapter.VersionName + "), DataVersion "
					+ (source?.Detection.DataVersion?.ToString() ?? "none");
			}
		}

		/// <summary>True after a save whose file could not be read again.</summary>
		internal bool NeedsReload { get; set; }

		/// <summary>The tab's adapter. Setting it makes the slots follow; items are never
		/// relabelled, so the slots are filled after it.</summary>
		internal IEraAdapter Adapter
		{
			get { return adapter; }
			set {
				adapter = value;
				foreach (ItemSlot slot in slots.Values) slot.Adapter = value;
				foreach (ItemSlot slot in enderSlots.Values) slot.Adapter = value;
				offhandSlot.Adapter = value;
				ShowOffhand();
				boxInventory.Text = FormatText(value);
			}
		}
		
		/// <summary>The era label. 1.6 and older files are read as 1.7, so it says so.
		/// </summary>
		static string FormatText(IEraAdapter version)
		{
			return "Format: " + version.VersionName
				+ (version.Era == FormatEra.A ? " or older" : "");
		}
		
		/// <summary>Raised when the editors have to show another slot or item.</summary>
		public event Action<ItemSlot> Changed;
		
		/// <summary>Builds the slots and number boxes.</summary>
		public Page()
		{
			UseVisualStyleBackColor = true;
			
			if (resources == null) {
				resources = new ResourceManager("INVedit.Resources", GetType().Assembly);
				head = (Image)resources.GetObject("head");
				chest = (Image)resources.GetObject("chest");
				pants = (Image)resources.GetObject("pants");
				boots = (Image)resources.GetObject("boots");
				offhand = (Image)resources.GetObject("offhand");
			}
			
			boxInventory = new GroupBox(){ Text = FormatText(adapter),
			                             Location = new Point(6, 6), Size = new Size(461, 314) };
			Controls.Add(boxInventory);
			boxInventory.Controls.Add(new Label(){
			Location = new Point(287, 19), Size = new Size(54, 20),
			Text = "Damage:", TextAlign = ContentAlignment.MiddleRight });
			boxInventory.Controls.Add(new Label(){
			Location = new Point(287, 44), Size = new Size(54, 20),
			Text = "Count:", TextAlign = ContentAlignment.MiddleRight });
			boxDamage = new NumericUpDown();
			boxDamage.Location = new Point(344, 21);
			boxDamage.Size = new Size(57, 20);
			boxDamage.Minimum = -32768;
			boxDamage.Maximum = 32767;
			boxDamage.TextAlign = HorizontalAlignment.Right;
			boxDamage.Enabled = false;
			boxInventory.Controls.Add(boxDamage);
			boxCount = new NumericUpDown();
			boxCount.Location = new Point(344, 46);
			boxCount.Size = new Size(57, 20);
			boxCount.Minimum = 0;
			boxCount.Maximum = 255;
			boxCount.TextAlign = HorizontalAlignment.Right;
			boxCount.Enabled = false;
			boxInventory.Controls.Add(boxCount);
			
			CreateSlot(slots, boxInventory, 103, 7, 19, head);
			CreateSlot(slots, boxInventory, 102, 7 + 50, 19, chest);
			CreateSlot(slots, boxInventory, 101, 7 + 100, 19, pants);
			CreateSlot(slots, boxInventory, 100, 7 + 150, 19, boots);
			offhandSlot = CreateSlot(slots, boxInventory, EraAdapterBase.OffhandSlot,
			                         7 + 200, 19, offhand);
			slots.Remove(EraAdapterBase.OffhandSlot);
			offhandSlot.Visible = false;
			boxInventory.HandleCreated += delegate {
				offhandSlot.Visible = slots.ContainsKey(EraAdapterBase.OffhandSlot);
			};
			
			views = new TabControl(){ Location = new Point(2, 72), Size = new Size(458, 238),
			                        AllowDrop = true };
			TabPage main = new TabPage("Inventory"){ UseVisualStyleBackColor = true };
			TabPage ender = new TabPage("Ender Chest"){ UseVisualStyleBackColor = true };
			views.TabPages.Add(main);
			views.TabPages.Add(ender);
			views.DragOver += ViewsDragOver;
			views.SelectedIndexChanged += ViewChanged;
			boxInventory.Controls.Add(views);
			for (int row = 0; row < 3; ++row)
				for (int i = 0; i < 9; ++i) {
					CreateSlot(slots, main, (byte)(9 + row*9 + i), 1 + i*50, 3 + row*50);
					CreateSlot(enderSlots, ender, (byte)(row*9 + i), 1 + i*50, 3 + row*50);
				}
			for (int i = 0; i < 9; ++i) CreateSlot(slots, main, (byte)i, 1 + i*50, 159);
			
			DeleteItemSlot delete = new DeleteItemSlot(
				(Image)resources.GetObject("delete1"),
				(Image)resources.GetObject("delete2")
			){ Location = new Point(407, 19), UseVisualStyleBackColor = true };
			boxInventory.Controls.Add(delete);
			
			boxDamage.LostFocus += BoxLostFocus;
			boxCount.LostFocus += BoxLostFocus;
			boxDamage.ValueChanged += ValueChanged;
			boxCount.ValueChanged += ValueChanged;

			// Scale the fixed-pixel layout to the user's font size / UI scale.
			UiScaler.ApplyContent(this);
		}

		/// <summary>Shows a completely read file, replacing what the tab held.</summary>
		internal void Show(TabContent content)
		{
			source = content.File;
			file = content.File.Path;
			inventory = content.Inventory;
			NeedsReload = false;
			Adapter = content.Adapter;
			RefillItems();
			Text = TabLogic.TabName(file);
			changed = false;
		}

		/// <summary>Puts the tab's items into all its slots.</summary>
		internal void RefillItems()
		{
			ShowOffhand();
			Fill(inventory, slots);
			Fill(inventory, enderSlots, SlotKey.TryFromEnder);
		}
		
		/// <summary>Takes all the slots' items into the tab's model.</summary>
		internal void CollectItems()
		{
			Collect(inventory, slots);
			Collect(inventory, enderSlots, SlotKey.TryFromEnder);
		}
		
		/// <summary>Maps a Slot byte of one list to a slot.</summary>
		internal delegate bool SlotMap(byte slot, out SlotKey key);
		
		/// <summary>Puts a model's items into the slots and redraws them.</summary>
		/// <param name="model">The items.</param>
		/// <param name="slots">The slots by Slot byte.</param>
		/// <param name="map">The list's slot map; null for the Inventory list.</param>
		internal static void Fill(PlayerInventory model, IDictionary<byte, ItemSlot> slots,
		                          SlotMap map = null)
		{
			foreach (KeyValuePair<byte, ItemSlot> pair in slots) {
				SlotKey key;
				if ((map ?? SlotKey.TryFromInventory)(pair.Key, out key))
					pair.Value.Item = model[key];
				pair.Value.Refresh();
			}
		}
		
		/// <summary>Takes the slots' items into a model, before it is written.</summary>
		/// <param name="model">The items.</param>
		/// <param name="slots">The slots by Slot byte.</param>
		/// <param name="map">The list's slot map; null for the Inventory list.</param>
		internal static void Collect(PlayerInventory model, IDictionary<byte, ItemSlot> slots,
		                             SlotMap map = null)
		{
			foreach (KeyValuePair<byte, ItemSlot> pair in slots) {
				SlotKey key;
				if ((map ?? SlotKey.TryFromInventory)(pair.Key, out key))
					model[key] = pair.Value.Item;
			}
		}
		
		/// <summary>Shows the offhand slot when the tab's version has one, or its file holds
		/// an item there; otherwise it is not one of the tab's slots.</summary>
		void ShowOffhand()
		{
			SlotKey key;
			SlotKey.TryFromInventory(EraAdapterBase.OffhandSlot, out key);
			bool wanted = adapter.HasOffhand || inventory[key] != null;
			// Showing a child creates its window at once, which a page that is only being
			// filled must not do; the HandleCreated handler then shows the slot.
			if (!wanted || boxInventory.IsHandleCreated) offhandSlot.Visible = wanted;
			if (wanted) {
				slots[EraAdapterBase.OffhandSlot] = offhandSlot;
				return;
			}
			slots.Remove(EraAdapterBase.OffhandSlot);
			offhandSlot.Item = null;
			if (selected == offhandSlot) Deselect();
		}
		
		/// <summary>Switches between Inventory and Ender Chest while an item is dragged over
		/// their headers.</summary>
		void ViewsDragOver(object sender, DragEventArgs e)
		{
			HoverView(views.PointToClient(new Point(e.X, e.Y)), DragLogic.Payload(e.Data));
		}
		
		/// <summary>Selects the inner tab under a dragged item.</summary>
		/// <param name="point">The point in the inner tab control.</param>
		/// <param name="payload">The dragged item, or null for other data.</param>
		internal void HoverView(Point point, object payload)
		{
			TabPage hover = payload == null ? null : TabLogic.TabAt(views, point);
			if (hover != null && hover != views.SelectedTab) views.SelectedTab = hover;
		}
		
		/// <summary>Drops the selection of a slot that is no longer in view.</summary>
		void ViewChanged(object sender, EventArgs e)
		{
			TabPage view = selected?.Parent as TabPage;
			if (view != null && view != views.SelectedTab) Deselect();
		}
		
		/// <summary>Leaves no slot selected.</summary>
		void Deselect()
		{
			selected.Selected = false;
			selected.Refresh();
			selected = null;
			boxDamage.ValueChanged -= ValueChanged;
			boxCount.ValueChanged -= ValueChanged;
			boxDamage.Enabled = boxCount.Enabled = false;
			boxDamage.Value = 0;
			boxCount.Minimum = 0;
			boxCount.Value = 0;
			boxDamage.ValueChanged += ValueChanged;
			boxCount.ValueChanged += ValueChanged;
			Changed?.Invoke(null);
		}
		
		/// <summary>Adds one slot.</summary>
		ItemSlot CreateSlot(Dictionary<byte, ItemSlot> group, Control parent, byte slot,
		                    int x, int y, Image def = null)
		{
			ItemSlot itemSlot = new ItemSlot(slot){
				Location = new Point(x, y), Default = def, UseVisualStyleBackColor = true
			};
			itemSlot.GotFocus += SelectionChanged;
			itemSlot.Changed += (enchantment) => ItemChanged(true, enchantment);
			parent.Controls.Add(itemSlot);
			group.Add(slot, itemSlot);
			return itemSlot;
		}
		
		/// <summary>Shows 0 in an emptied number box.</summary>
		void BoxLostFocus(object sender, EventArgs e)
		{
			NumericUpDown box = (NumericUpDown)sender;
			if (box.Text == "") box.Text = "0";
		}
		
		/// <summary>Stores a typed damage or count.</summary>
		void ValueChanged(object sender, EventArgs e)
		{
			if (selected == null || selected.Item == null) return;
			NumericUpDown box = (NumericUpDown)sender;
			if (box == boxDamage) selected.Item.Damage = (short)box.Value;
			if (box == boxCount) selected.Item.Count = (byte)box.Value;
			selected.Refresh();
			
			if (!changed) {
				changed = true;
				Text += "*";
				if (Parent?.Parent != null) Parent.Parent.Text += "*";
			}
		}
		
		/// <summary>Selects a slot and shows its numbers.</summary>
		void SelectionChanged(object sender, EventArgs e)
		{
			if (selected != null) {
				selected.Selected = false;
				selected.Refresh();
			}
			selected = (ItemSlot)sender;
			selected.Selected = true;
			
			boxDamage.ValueChanged -= ValueChanged;
			boxCount.ValueChanged -= ValueChanged;
			
			bool enabled = (selected.Item != null);
			boxDamage.Enabled = enabled;
			boxCount.Enabled = enabled;
			boxDamage.Value = enabled ? (int)selected.Item.Damage : 0;
			boxCount.Minimum = enabled ? 1 : 0;
			boxCount.Value = enabled ? (int)selected.Item.Count : 0;
			
			boxDamage.ValueChanged += ValueChanged;
			boxCount.ValueChanged += ValueChanged;
			
			if (Changed != null) Changed(selected);
		}
		
		/// <summary>Updates the boxes and editors after a slot changed.</summary>
		/// <param name="change">Whether the tab now has unsaved changes.</param>
		/// <param name="enchantment">True when an editor changed the selected item.</param>
		public void ItemChanged(bool change, bool enchantment = false)
		{
			if (selected != null) {
				if (enchantment)
					selected.Refresh();
				
				boxDamage.ValueChanged -= ValueChanged;
				boxCount.ValueChanged -= ValueChanged;
				
				bool enabled = (selected.Item != null);
				boxDamage.Enabled = enabled;
				boxCount.Enabled = enabled;
				boxDamage.Value = enabled ? (int)selected.Item.Damage : 0;
				boxCount.Minimum = enabled ? 1 : 0;
				boxCount.Value = enabled ? (int)selected.Item.Count : 0;
				
				boxDamage.ValueChanged += ValueChanged;
				boxCount.ValueChanged += ValueChanged;
				
				if ((Parent as TabControl)?.SelectedTab == this &&
				    Changed != null && !enchantment) Changed(selected);
			}
			
			if (!changed && change) {
				changed = true;
				Text += "*";
				if ((Parent as TabControl)?.SelectedTab == this && Parent.Parent != null)
					Parent.Parent.Text += "*";
			}
		}
	}
}
