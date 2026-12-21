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
		static Image head, chest, pants, boots;
		
		GroupBox boxInventory;
		NumericUpDown boxDamage;
		NumericUpDown boxCount;
		
		/// <summary>The slot that the number boxes edit, or null.</summary>
		public ItemSlot selected = null;
		/// <summary>The path of the tab's file, or null for a new tab.</summary>
		public string file = null;
		public bool world = false;
		/// <summary>Whether there are unsaved changes.</summary>
		public bool changed = false;
		/// <summary>The slots by Slot byte.</summary>
		public Dictionary<byte, ItemSlot> slots = new Dictionary<byte, ItemSlot>();
		/// <summary>The tab's items, with what its file holds that the slots do not show.
		/// </summary>
		internal PlayerInventory inventory = new PlayerInventory();
		/// <summary>The file as it was opened or last saved, or null.</summary>
		internal WorldFile source;
		/// <summary>How the tab's items are stored; a new tab is 1.7.</summary>
		IEraAdapter adapter = EraAAdapter.Instance;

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
			}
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
			}
			
			boxInventory = new GroupBox(){ Text = "Inventory", Location = new Point(6, 6),
			                             Size = new Size(461, 285) };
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
			
			CreateSlot(103, 7, 19, head);
			CreateSlot(102, 7 + 50, 19, chest);
			CreateSlot(101, 7 + 100, 19, pants);
			CreateSlot(100, 7 + 150, 19, boots);
			for (int i = 0; i < 9; ++i) CreateSlot((byte)(9+i), 7 + i*50, 75);
			for (int i = 0; i < 9; ++i) CreateSlot((byte)(18+i), 7 + i*50, 125);
			for (int i = 0; i < 9; ++i) CreateSlot((byte)(27+i), 7 + i*50, 175);
			for (int i = 0; i < 9; ++i) CreateSlot((byte)i, 7 + i*50, 231);
			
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
			Fill(inventory, slots);
			Text = TabLogic.TabName(file);
			changed = false;
		}

		/// <summary>Puts a model's items into the slots and redraws them.</summary>
		internal static void Fill(PlayerInventory model, IDictionary<byte, ItemSlot> slots)
		{
			foreach (KeyValuePair<byte, ItemSlot> pair in slots) {
				SlotKey key;
				if (SlotKey.TryFromInventory(pair.Key, out key)) pair.Value.Item = model[key];
				pair.Value.Refresh();
			}
		}
		
		/// <summary>Takes the slots' items into a model, before it is written.</summary>
		internal static void Collect(PlayerInventory model, IDictionary<byte, ItemSlot> slots)
		{
			foreach (KeyValuePair<byte, ItemSlot> pair in slots) {
				SlotKey key;
				if (SlotKey.TryFromInventory(pair.Key, out key)) model[key] = pair.Value.Item;
			}
		}
		
		/// <summary>Adds one slot.</summary>
		void CreateSlot(byte slot, int x, int y, Image def = null)
		{
			ItemSlot itemSlot = new ItemSlot(slot){
				Location = new Point(x, y), Default = def, UseVisualStyleBackColor = true
			};
			itemSlot.GotFocus += SelectionChanged;
			itemSlot.Changed += (enchantment) => ItemChanged(true, enchantment);
			boxInventory.Controls.Add(itemSlot);
			slots.Add(slot, itemSlot);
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
