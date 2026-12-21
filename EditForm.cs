using System;
using System.Drawing;
using System.Windows.Forms;
using INVedit.Formats;

namespace INVedit
{
    /// <summary>Editor for the text, title and author of a book.</summary>
    public partial class EditForm : Form
    {
        /// <summary>The slot being edited, or null.</summary>
        ItemSlot slot;
        /// <summary>Index of the shown page.</summary>
        int page;

        /// <summary>Tells the user why something was not done. Replaced by tests.</summary>
        internal static Action<Form, string> ShowMessage = (owner, text) => MessageBox.Show(
            owner, text, "Book", MessageBoxButtons.OK, MessageBoxIcon.Information);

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

            if (BookLogic.IsBook(item))
            {
                // Selecting a book only reads it. An unsigned book has no title or author in
                // the file; the boxes keep what the user typed.
                string title = BookLogic.ReadText(item, "title")
                    ?? (keepText ? boxTitle.Text : "");
                string author = BookLogic.ReadText(item, "author")
                    ?? (keepText ? boxAuthor.Text : "");
                page = 0;

                boxTitle.Text = title;
                boxTitle.Enabled = (item.Kind == ItemKind.WrittenBook);
                boxAuthor.Text = author;
                boxAuthor.Enabled = (item.Kind == ItemKind.WrittenBook);
                boxSigned.Checked = (item.Kind == ItemKind.WrittenBook);
                boxSigned.Enabled = true;
                boxText.Enabled = true;
                ShowPage();
                btnPrevious.Enabled = false;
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
                boxText.ReadOnly = false;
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

        /// <summary>Shows the current page. A page with formatting that plain text would
        /// lose is shown as stored and cannot be edited.</summary>
        void ShowPage()
        {
            string text;
            bool editable = BookLogic.TryReadPage(slot.Item, page, out text);
            boxText.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            boxText.ReadOnly = !editable;
            int pageCount = Math.Max(page + 1, BookLogic.PageCount(slot.Item));
            labelPage.Text = "Page " + (page + 1) + " of " + pageCount
                + (editable ? "" : " (formatted, read only)");
        }

        /// <summary>Stores the title of a signed book.</summary>
        void BoxTitleTextChanged(object sender, EventArgs e)
        {
            if (slot.Item.Kind != ItemKind.WrittenBook) return;
            BookLogic.WriteText(slot.Item, "title", boxTitle.Text);
            slot.CallChanged();
        }

        /// <summary>Stores the author of a signed book.</summary>
        void BoxAuthorTextChanged(object sender, EventArgs e)
        {
            if (slot.Item.Kind != ItemKind.WrittenBook) return;
            BookLogic.WriteText(slot.Item, "author", boxAuthor.Text);
            slot.CallChanged();
        }

        /// <summary>Signs or unsigns the book.</summary>
        void BoxSignedCheckedChanged(object sender, EventArgs e)
        {
            if (!BookLogic.SetSigned(
                    slot.Item, boxSigned.Checked, boxTitle.Text, boxAuthor.Text))
            {
                boxSigned.CheckedChanged -= BoxSignedCheckedChanged;
                boxSigned.Checked = !boxSigned.Checked;
                boxSigned.CheckedChanged += BoxSignedCheckedChanged;
                ShowMessage(this, "This book has formatted pages or damaged data, so it " +
                    "cannot be changed this way. Nothing was changed.");
                return;
            }
            boxTitle.Enabled = boxSigned.Checked;
            boxAuthor.Enabled = boxSigned.Checked;
            boxText.TextChanged -= BoxTextTextChanged;
            ShowPage();
            boxText.TextChanged += BoxTextTextChanged;
            slot.CallChanged();
        }

        /// <summary>Stores the text of the shown page.</summary>
        void BoxTextTextChanged(object sender, EventArgs e)
        {
            if (BookLogic.WritePage(slot.Item, page, boxText.Text.Replace("\r\n", "\n")))
                slot.CallChanged();
        }

        /// <summary>Shows the previous page.</summary>
        void BtnPreviousClick(object sender, EventArgs e)
        {
            Turn(-1);
        }

        /// <summary>Shows the next page.</summary>
        void BtnNextClick(object sender, EventArgs e)
        {
            Turn(1);
        }

        /// <summary>Moves to another page without changing the book.</summary>
        void Turn(int step)
        {
            page = Math.Max(page + step, 0);
            btnPrevious.Enabled = page > 0;
            boxText.TextChanged -= BoxTextTextChanged;
            ShowPage();
            boxText.TextChanged += BoxTextTextChanged;
        }
    }
}
