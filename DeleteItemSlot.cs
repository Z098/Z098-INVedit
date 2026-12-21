using System;
using System.Drawing;
using System.Windows.Forms;

namespace INVedit
{
	/// <summary>The trash slot: a dragged item dropped here is removed.</summary>
	public class DeleteItemSlot : ItemSlot
	{
		/// <summary>Image during a drag.</summary>
		Image enabled;
		/// <summary>Image otherwise.</summary>
		Image disabled;

		/// <summary>Raised after an item was dropped here.</summary>
		public event Action<ItemSlot> DeleteDone = delegate {  };

		/// <summary>Creates the slot with its two images.</summary>
		public DeleteItemSlot(Image enabled, Image disabled) : base(0xFF)
		{
			this.enabled = enabled;
			this.disabled = disabled;
			Enabled = false;

			DragBegin += delegate { Enabled = true; Refresh(); };
			DragEnd += delegate { Enabled = false; Refresh(); };
		}

		/// <inheritdoc/>
		protected override void OnEnabledChanged(EventArgs e)
		{
			base.OnEnabledChanged(e);
			Default = Enabled ? enabled : disabled;
		}

		/// <summary>Accepts any item, whatever its version.</summary>
		protected override void OnDragOver(DragEventArgs e)
		{
			e.Effect = e.Data.GetDataPresent(typeof(Item))
				? DragDropEffects.Move : DragDropEffects.None;
		}

		/// <summary>Removes the item: the drag source gets nothing back.</summary>
		protected override void OnDragDrop(DragEventArgs e)
		{
			OnDragOver(e);
			if (e.Effect == DragDropEffects.None) return;
			other = null;
			DeleteDone(this);
		}
	}
}
