using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;
using INVedit.Formats;

namespace INVedit
{
    /// <summary>An inventory slot: draws its item and handles drag and drop, keys and the
    /// wheel.</summary>
    public class ItemSlot : CheckBox, IScalable
    {
        // Drawing sizes are written for 100% and multiplied by the current layout factor (see S).
        /// <summary>Font of the damage and id labels.</summary>
        Font font1 = new Font(FontFamily.GenericMonospace, 8, FontStyle.Bold);
        // Item count font (Segoe UI Bold, or generic bold sans-serif); created lazily from
        // the slot width.
        /// <summary>Font of the item count, or null until first drawn.</summary>
        Font countFont;
        /// <summary>Pixel size for which the count font was made.</summary>
        float countFontPixels;
        /// <summary>Current layout factor.</summary>
        double scale = 1.0;
        /// <summary>The item that the drag source gets back after a move (a swap or a
        /// rest).</summary>
        protected static Item other = null;
        /// <summary>The slot the current drag started in, or null (a drag from the item
        /// list).</summary>
        static ItemSlot dragSource;
        /// <summary>Tells the user why a drop was refused. Replaced by tests.</summary>
        internal static Action<Control, string> ShowRefusal = ShowRefusalDialog;
        /// <summary>The slot's tooltip.</summary>
        readonly ToolTip toolTip = new ToolTip();

        /// <summary>The data last dragged over the slot, so that it is prepared once.
        /// </summary>
        object hoverData;
        /// <summary>What <see cref="hoverData"/> becomes here; null when refused.</summary>
        Item hoverItem;

        /// <summary>The adapter of the tab the slot is in.</summary>
        internal IEraAdapter Adapter { get; set; } = EraAAdapter.Instance;

        /// <summary>Raised for all slots when a drag starts.</summary>
        protected static event Action DragBegin = delegate { };
        /// <summary>Raised for all slots when a drag ends.</summary>
        protected static event Action DragEnd = delegate { };

        /// <summary>Whether this is the slot that the number boxes edit.</summary>
        public bool Selected { get; set; }
        /// <summary>Slot byte of the inventory.</summary>
        public byte Slot { get; set; }
        /// <summary>The item in the slot, or null.</summary>
        public Item Item { get; set; }
        /// <summary>Image shown while the slot is empty.</summary>
        public Image Default { get; set; }

        /// <summary>Raised after the item changed; true when only its details changed.</summary>
        public event Action<bool> Changed = delegate { };

        /// <summary>Creates an empty slot.</summary>
        public ItemSlot(byte slot)
        {
            Slot = slot;

            Size = new Size(48, 48);

            Appearance = Appearance.Button;
            AllowDrop = true;
            TabStop = false;
        }

        /// <summary>Raises <see cref="Changed"/> after an editor changed the item.</summary>
        internal void CallChanged() { Changed(true); }

        /// <summary>Sets the layout factor used for the custom drawing (image, count text,
        /// durability bar).</summary>
        public void ApplyScale(double factor)
        {
            scale = factor;
            Font old1 = font1;
            font1 = new Font(FontFamily.GenericMonospace, (float)(8 * factor), FontStyle.Bold);
            old1.Dispose();
            Invalidate();
        }

        /// <summary>A 100% drawing size at the current layout factor.</summary>
        int S(int value) { return ScaleCalculator.Scale(value, scale); }

        /// <summary>Releases the fonts.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
                font1.Dispose();
                if (countFont != null) countFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Starts a drag (left button) or fills the stack and repairs it (right
        /// button).</summary>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            LostFocus -= OnLostFocus;
            LostFocus += OnLostFocus;
            if (Item == null) return;
            switch (e.Button)
            {
                case MouseButtons.Left:
                    Checked = true;
                    DragBegin();
                    BeginDrag();
                    DragDropEffects final = DoDragDrop(Item,
                        DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
                    DragEnd();
                    EndDrag(final);
                    Checked = false;
                    break;
                case MouseButtons.Right:
                    FillAndRepair();
                    break;
                default:
                    break;
            }
            Refresh();
        }

        /// <summary>Remembers this slot as the source of a drag.</summary>
        internal void BeginDrag()
        {
            dragSource = this;
            other = Item;
        }

        /// <summary>Takes back what the drop left for this slot.</summary>
        /// <param name="final">The effect the target chose; None moves nothing.</param>
        internal void EndDrag(DragDropEffects final)
        {
            dragSource = null;
            if (final == DragDropEffects.Move) { Item = other; Changed(false); }
            // A split already reduced this slot's item.
            else if (final == DragDropEffects.Link) Changed(false);
        }

        /// <summary>
        /// Fills a listed item to its stack size and repairs a tool. Items without durability
        /// keep their damage (it is a variant, color or map number), and nothing is changed
        /// on unlisted items, whose limits are not known.
        /// </summary>
        internal void FillAndRepair()
        {
            if (Item == null || !Item.Known) return;
            byte count = Item.Count;
            short damage = Item.Damage;
            Item.Count = Item.Stack;
            if (Item.MaxDamage > 0 && !Item.Alternative) Item.Damage = 0;
            if (count != Item.Count || damage != Item.Damage) Changed(false);
        }

        /// <summary>Shows the item's name and id when the mouse comes over the slot.</summary>
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            toolTip.SetToolTip(this, DragLogic.ToolTipText(Item));
        }

        /// <summary>Shows a refusal once the drag is over.</summary>
        static void ShowRefusalDialog(Control slot, string problem)
        {
            Form owner = slot.FindForm();
            DeferLogic.AfterClose(owner, null, delegate
            {
                MessageBox.Show(owner, problem, "Cannot place this item",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        /// <summary>Redraws once the slot loses the focus.</summary>
        void OnLostFocus(object sender, EventArgs e)
        {
            LostFocus -= OnLostFocus;
            Refresh();
        }

        /// <summary>Deletes the item on the Delete key.</summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if ((e.KeyCode & Keys.Delete) != Keys.Delete) return;
            if (Item == null) return;
            Item = null;
            Changed(false);
            Refresh();
        }

        /// <summary>Chooses between move, copy, split and refuse for a dragged item.
        /// </summary>
        protected override void OnDragOver(DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            object data = DragLogic.Payload(e.Data);
            if (data == null || data == Item) return;
            bool movable = (e.AllowedEffect & DragDropEffects.Move) == DragDropEffects.Move;
            if (data != hoverData)
            {
                string unused;
                DragLogic.TryPrepare(data, Adapter, Slot, out hoverItem, out unused);
                hoverData = data;
            }
            Item item = hoverItem;
            // A refused item is still accepted here, so that the drop can say why.
            if (item == null)
                e.Effect = movable ? DragDropEffects.Move : DragDropEffects.Copy;
            else if (!movable)
                e.Effect = DragDropEffects.Copy;
            else if ((Control.ModifierKeys & Keys.Control) == Keys.Control)
                e.Effect = DragDropEffects.Copy;
            else if ((Control.ModifierKeys & Keys.Alt) == Keys.Alt && item.Count > 1)
            {
                if (Item == null || Item.ID == item.ID && Item.Count <= item.Stack)
                    e.Effect = DragDropEffects.Link;
            }
            else if (Item == null || Item.ID != item.ID || Item.Damage != item.Damage
                     || Item.Count < Item.Stack)
                e.Effect = DragDropEffects.Move;
        }

        /// <summary>Forgets what was prepared for the hovering data.</summary>
        protected override void OnDragLeave(EventArgs e)
        {
            hoverData = null;
            base.OnDragLeave(e);
        }

        /// <summary>Places, merges or splits the dragged item. A refusal moves nothing.
        /// </summary>
        protected override void OnDragDrop(DragEventArgs e)
        {
            hoverData = null;
            OnDragOver(e);
            hoverData = null;
            if (e.Effect == DragDropEffects.None) return;
            object data = DragLogic.Payload(e.Data);
            // The source's own object, which a split or merge leaves a rest in.
            Item dragged = data as Item;
            ItemSlot source = dragged == null ? null : dragSource;
            Item item;
            string problem;
            if (!DragLogic.TryPrepare(data, Adapter, Slot, out item, out problem))
            {
                Refuse(e, problem);
                return;
            }
            if (e.Effect == DragDropEffects.Link)
            {
                byte moved;
                if (Item == null)
                {
                    Item = item.Clone();
                    Item.Slot = Slot;
                    Item.Count -= (byte)(item.Count / 2);
                    moved = Item.Count;
                }
                else
                {
                    byte count = Item.Count;
                    Item.Count = Math.Min((byte)(count + item.Count / 2), (byte)64);
                    moved = (byte)(Item.Count - count);
                }
                if (dragged != null) dragged.Count -= moved;
            }
            else if (e.Effect == DragDropEffects.Move && Item != null && item.ID == Item.ID &&
                     Item.Damage == item.Damage)
            {
                byte count = (byte)Math.Min((int)Item.Count + item.Count, item.Stack);
                byte over = (byte)Math.Max((int)Item.Count + item.Count - item.Stack, 0);
                Item = Item.Clone();
                Item.Slot = Slot;
                Item.Count = count;
                if (source != null)
                {
                    if (over > 0) other.Count = over;
                    else other = null;
                }
            }
            else
            {
                if (e.Effect == DragDropEffects.Move && source != null)
                {
                    // The swapped item goes back, so it has to fit the source's version too.
                    Item back = null;
                    if (Item != null && !DragLogic.TryPrepare(
                            Item, source.Adapter, source.Slot, out back, out problem))
                    {
                        Refuse(e, problem);
                        return;
                    }
                    other = back;
                }
                Item = e.Effect == DragDropEffects.Copy ? item.Clone() : item;
                Item.Slot = Slot;
            }
            LostFocus -= OnLostFocus;
            LostFocus += OnLostFocus;
            try { Changed(false); }
            catch (Exception ex) { Diagnostics.ShowError("Could not update the item.", ex); }
            Refresh();
            Focus();
        }

        /// <summary>Ends a drop without moving anything and says why.</summary>
        void Refuse(DragEventArgs e, string problem)
        {
            e.Effect = DragDropEffects.None;
            Logger.Info("A drop was refused: " + problem);
            ShowRefusal(this, problem);
        }

        /// <summary>Changes the count, or with Shift the damage or variant.</summary>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Item == null) return;
            int count = (((Control.ModifierKeys & Keys.Control) == Keys.Control) ? 4 : 1) *
                Math.Sign(e.Delta);
            if ((Control.ModifierKeys & Keys.Shift) == Keys.Shift)
            {
                int before = Item.Damage;
                if (Item.MaxDamage > 0)
                {
                    int step = Math.Max(Math.Abs(count * (int)Item.MaxDamage / 32), 1);
                    int damage = (int)Item.Damage + step * -Math.Sign(count);
                    Item.Damage = (short)Math.Min(Math.Max(damage, 0), Item.MaxDamage);
                }
                else if (Item.Alternative)
                {
                    Dictionary<string, Data.Item> items = Data.items[Item.CatalogId];
                    List<string> list = new List<string>(items.Keys);
                    int index = list.IndexOf(Item.Damage + "");
                    if (index == -1) return;
                    if (count > 0)
                    {
                        if (index < list.Count - 1) Item.Damage = short.Parse(list[index + 1]);
                    }
                    else { if (index > 0) Item.Damage = short.Parse(list[index - 1]); }
                }
                if (before == Item.Damage) return;
            }
            else
            {
                if (Item.Stack == 1) return;
                int before = Item.Count;
                if (Item.Count == 1 && count == 4) count = 3;
                Item.Count = (byte)Math.Min(Math.Max((int)Item.Count + count, 1), Item.Stack);
                if (before == Item.Count) return;
            }
            Changed(false);
            Refresh();
        }

        /// <summary>Draws the selection frame, icon, count and damage.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            if (Selected)
                using (Pen pen = new Pen(Color.Black))
                {
                    g.DrawRectangle(pen, S(4), S(4), Width - 2 * S(4) - 1, Height - 2 * S(4) - 1);
                }

            Image image = Default;
            if (Item != null) image = Item.Image;
            if (image == null) return;

            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            if (Item != null && Item.Enchanted)
                using (SolidBrush tint = new SolidBrush(Color.FromArgb(80, Color.SlateBlue)))
                    g.FillRectangle(tint, S(5), S(5), Width - 2 * S(5), Height - 2 * S(5));

            int imageSize = S(32);
            g.DrawImage(image, (ClientSize.Width - imageSize) / 2,
                (ClientSize.Height - imageSize) / 2, imageSize, imageSize);

            if (Item == null) return;

            if (!Item.Known)
            {
                string value = DragLogic.ShortLabel(Item.ID);
                Color color1 = Color.Black;
                Color color2 = Color.White;
                DrawString3(g, color1, 0, -1, value);
                DrawString3(g, color1, 1, -1, value);
                DrawString3(g, color1, -1, 0, value);
                DrawString3(g, color1, 2, 0, value);
                DrawString3(g, color1, 0, 1, value);
                DrawString3(g, color1, 1, 1, value);
                DrawString3(g, color2, 0, 0, value);
                DrawString3(g, color2, 1, 0, value);
            }

            if (Item.Count > 1)
            {
                string value = Item.Count.ToString();
                Color color1 = Color.Black;
                Color color2 = Color.White;
                if (Item.Count > Item.Stack)
                    color1 = Color.FromArgb(172, 0, 0);
                DrawCount(g, color1, color2, value);
            }
            if (Item.Known &&
                !Data.items[Item.CatalogId].ContainsKey(Item.Damage + ""))
            {
                if (Item.Damage > 0 && Item.Damage <= Item.MaxDamage && Item.MaxDamage > 0)
                {
                    Rectangle rect = new Rectangle(S(5), ClientSize.Height - S(8),
                        ClientSize.Width - 2 * S(5), Math.Max(S(3), 1));
                    using (SolidBrush back = new SolidBrush(Color.Black))
                        g.FillRectangle(back, rect);
                    byte b = (byte)(Item.Damage * 255 / Item.MaxDamage);
                    Color color = Color.FromArgb(b, 255 - b, 0);
                    int width = (int)((1 - (double)Item.Damage / Item.MaxDamage) *
                        (ClientSize.Width - 2 * S(5)));
                    rect = new Rectangle(S(5), ClientSize.Height - S(8), width, Math.Max(S(3), 1));
                    using (SolidBrush bar = new SolidBrush(color)) g.FillRectangle(bar, rect);
                }
                else
                {
                    string value = Math.Abs((int)Item.Damage).ToString();
                    Color color1 = Color.FromArgb(56, 0, 0);
                    Color color2 = Color.FromArgb(240, 0, 0);
                    if (Item.Damage < 0)
                    {
                        color1 = Color.FromArgb(0, 56, 0);
                        color2 = Color.FromArgb(0, 212, 0);
                    }
                    DrawString(g, color1, 3, 1, value);
                    DrawString(g, color1, 4, 1, value);
                    DrawString(g, color1, 2, 2, value);
                    DrawString(g, color1, 5, 2, value);
                    DrawString(g, color1, 3, 3, value);
                    DrawString(g, color1, 4, 3, value);
                    DrawString(g, color2, 3, 2, value);
                    DrawString(g, color2, 4, 2, value);
                }
            }
        }

        /// <summary>The count font for the current slot width. Rebuilt only when the width
        /// changes.</summary>
        Font GetCountFont()
        {
            float pixels = CountFont.PixelSize(ClientSize.Width);
            if (countFont == null || Math.Abs(pixels - countFontPixels) > 0.01f)
            {
                Font old = countFont;
                using (FontFamily family = CountFont.CreateFamily())
                    countFont = new Font(family, pixels, FontStyle.Bold, GraphicsUnit.Pixel);
                countFontPixels = pixels;
                if (old != null) old.Dispose();
            }
            return countFont;
        }

        /// <summary>Draws the item count at the bottom right: dark outline and shadow, then
        /// the text, all offsets scaled by S().</summary>
        void DrawCount(Graphics g, Color outline, Color text, string value)
        {
            Font font = GetCountFont();
            int o = CountFont.OutlineOffset(scale);
            float x = ClientSize.Width - S(3) - o;
            float y = ClientSize.Height - S(2) - o;
            TextRenderingHint oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.Alignment = StringAlignment.Far;
                format.LineAlignment = StringAlignment.Far;
                using (SolidBrush dark = new SolidBrush(outline))
                    foreach (Point p in CountFont.OutlinePoints(o))
                        g.DrawString(value, font, dark, x + p.X, y + p.Y, format);
                using (SolidBrush light = new SolidBrush(text))
                    g.DrawString(value, font, light, x, y, format);
            }
            g.TextRenderingHint = oldHint;
        }

        /// <summary>Draws a damage label at a scaled offset.</summary>
        void DrawString(Graphics g, Color color, int x, int y, string text)
        {
            using (SolidBrush brush = new SolidBrush(color))
                g.DrawString(text, font1, brush, S(x) + S(2), S(y) + S(1));
        }
        /// <summary>Draws a label centred on the slot.</summary>
        void DrawString3(Graphics g, Color color, int x, int y, string text)
        {
            using (StringFormat format = new StringFormat()
                { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush brush = new SolidBrush(color))
                g.DrawString(text, font1, brush, ClientSize.Width / 2 + S(x),
                    ClientSize.Width / 2 + S(y), format);
        }
    }
}
