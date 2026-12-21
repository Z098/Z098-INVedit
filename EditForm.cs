using System;
using System.Drawing;
using System.Windows.Forms;
using INVedit.Formats;
using Minecraft.NBT;

namespace INVedit
{
    /// <summary>Editor for the text, title and author of a book.</summary>
    public partial class EditForm : Form
    {
        /// <summary>The slot being edited, or null.</summary>
        ItemSlot slot;
        /// <summary>Index of the shown page.</summary>
        int page;

        /// <summary>Creates the window.</summary>
        public EditForm()
        {
            InitializeComponent();
            UiScaler.Attach(this);
        }

        /// <summary>Centers the window on its owner.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CenterToParent();
        }

        /// <summary>Shows the book of a slot; other items disable the controls.</summary>
        public void Update(ItemSlot slot)
        {
            // Same slot as before: keep the title/author text typed while unsigned.
            bool keepText = (slot != null && slot == this.slot);

            boxTitle.TextChanged -= BoxTitleTextChanged;
            boxAuthor.TextChanged -= BoxAuthorTextChanged;
            boxSigned.CheckedChanged -= BoxSignedCheckedChanged;
            boxText.TextChanged -= BoxTextTextChanged;

            this.slot = slot;
            Item item = ((slot != null) ? slot.Item : null);

            if (item != null && item.Era == FormatEra.A &&
                (item.Kind == ItemKind.WritableBook || item.Kind == ItemKind.WrittenBook))
            {
                string title = "";
                string author = "";
                int pages = 0;
                string pageText = "";

                if (!item.tag.Contains("tag")) item.tag["tag"] = NbtTag.CreateCompound();
                NbtTag tag = item.tag["tag"];
                if (item.Kind == ItemKind.WrittenBook)
                {
                    if (!tag.Contains("title")) tag.Add("title", "");
                    if (!tag.Contains("author")) tag.Add("author", "");
                }
                // An unsigned book has no title/author in the file; the boxes keep what the user
                // typed.
                title = tag.Contains("title")
                    ? (string)tag["title"] : (keepText ? boxTitle.Text : "");
                author = tag.Contains("author")
                    ? (string)tag["author"] : (keepText ? boxAuthor.Text : "");
                if (!tag.Contains("pages"))
                    tag["pages"] = NbtTag.CreateList(NbtTagType.String);
                if (tag["pages"].Count == 0)
                    tag["pages"].Add("");
                page = 0;
                pages = tag["pages"].Count;
                pageText = ((string)tag["pages"][page]).Replace("\n", "\r\n");

                boxTitle.Text = title;
                boxTitle.Enabled = (item.Kind == ItemKind.WrittenBook);
                boxAuthor.Text = author;
                boxAuthor.Enabled = (item.Kind == ItemKind.WrittenBook);
                boxSigned.Checked = (item.Kind == ItemKind.WrittenBook);
                boxSigned.Enabled = true;
                boxText.Text = pageText;
                boxText.Enabled = true;
                labelPage.Text = "Page " + (page + 1) + " of " + pages;
                btnNext.Enabled = true;
            }
            else
            {
                boxTitle.Text = "";
                boxTitle.Enabled = false;
                boxAuthor.Text = "";
                boxAuthor.Enabled = false;
                boxSigned.Checked = false;
                boxSigned.Enabled = false;
                boxText.Text = "";
                boxText.Enabled = false;
                labelPage.Text = "Page 0 of 0";
                btnPrevious.Enabled = false;
                btnNext.Enabled = false;
            }

            boxTitle.TextChanged += BoxTitleTextChanged;
            boxAuthor.TextChanged += BoxAuthorTextChanged;
            boxSigned.CheckedChanged += BoxSignedCheckedChanged;
            boxText.TextChanged += BoxTextTextChanged;
        }

        /// <summary>Shows the advice on editing books.</summary>
        void BtnHelpClick(object sender, EventArgs e)
        {
            MessageBox.Show("It is recommended to edit the contents of books ingame\n" +
                            "instead of INVedit, to make sure everything looks like\n" +
                            "you want and you don't exceed the page's text limit.",
                            "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Stores the title of a signed book.</summary>
        void BoxTitleTextChanged(object sender, EventArgs e)
        {
            if (slot.Item.Kind != ItemKind.WrittenBook) return;
            slot.Item.tag["tag"]["title"].Value = boxTitle.Text;
            slot.CallChanged();
        }

        /// <summary>Stores the author of a signed book.</summary>
        void BoxAuthorTextChanged(object sender, EventArgs e)
        {
            if (slot.Item.Kind != ItemKind.WrittenBook) return;
            slot.Item.tag["tag"]["author"].Value = boxAuthor.Text;
            slot.CallChanged();
        }

        /// <summary>Signs or unsigns the book.</summary>
        void BoxSignedCheckedChanged(object sender, EventArgs e)
        {
            BookLogic.SetSigned(slot.Item, boxSigned.Checked, boxTitle.Text, boxAuthor.Text);
            boxTitle.Enabled = boxSigned.Checked;
            boxAuthor.Enabled = boxSigned.Checked;
            slot.CallChanged();
        }

        /// <summary>Stores the text of the shown page.</summary>
        void BoxTextTextChanged(object sender, EventArgs e)
        {
            string text = boxText.Text.Replace("\r\n", "\n");
            NbtTag pages = slot.Item.tag["tag"]["pages"];
            if (text == "")
            {
                pages[page].Value = text;
                if (page == pages.Count - 1)
                    for (int p = page; p > 1; p--)
                    {
                        if ((string)pages[p].Value == "")
                            pages[p].Remove();
                        else break;
                    }
            }
            else
            {
                while (pages.Count < page + 1)
                    pages.Add("");
                pages[page].Value = text;
            }
            slot.CallChanged();
        }

        /// <summary>Shows the previous page.</summary>
        void BtnPreviousClick(object sender, EventArgs e)
        {
            page--;
            if (page <= 0)
                btnPrevious.Enabled = false;

            NbtTag pages = slot.Item.tag["tag"]["pages"];
            int pageCount = Math.Max(page + 1, pages.Count);
            labelPage.Text = "Page " + (page + 1) + " of " + pageCount;

            boxText.TextChanged -= BoxTextTextChanged;
            boxText.Text = ((page < pages.Count)
                ? ((string)pages[page].Value).Replace("\n", "\r\n") : "");
            boxText.TextChanged += BoxTextTextChanged;
        }

        /// <summary>Shows the next page.</summary>
        void BtnNextClick(object sender, EventArgs e)
        {
            page++;
            if (page > 0)
                btnPrevious.Enabled = true;

            NbtTag pages = slot.Item.tag["tag"]["pages"];
            int pageCount = Math.Max(page + 1, pages.Count);
            labelPage.Text = "Page " + (page + 1) + " of " + pageCount;

            boxText.TextChanged -= BoxTextTextChanged;
            boxText.Text = ((page < pages.Count)
                ? ((string)pages[page].Value).Replace("\n", "\r\n") : "");
            boxText.TextChanged += BoxTextTextChanged;
        }
    }
}
