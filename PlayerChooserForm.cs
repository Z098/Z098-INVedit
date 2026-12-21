using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Asks which player file to edit, for a world whose level.dat has no player.
    /// </summary>
    internal sealed class PlayerChooserForm : Form
    {
        /// <summary>The listed players.</summary>
        readonly ListBox list = new ListBox();

        /// <summary>The files, in the order listed.</summary>
        readonly string[] files;

        /// <summary>Lists the player files, the most recently played first.</summary>
        /// <param name="playerFiles">Full paths of the player files.</param>
        public PlayerChooserForm(IList<string> playerFiles)
        {
            files = playerFiles.OrderByDescending(File.GetLastWriteTime).ToArray();

            Text = "Choose a player";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 230);

            Controls.Add(new Label
            {
                Text = "This world has no player in level.dat. Choose a player file:",
                Location = new Point(9, 9), Size = new Size(402, 18)
            });
            list.Location = new Point(12, 30);
            list.Size = new Size(396, 160);
            list.IntegralHeight = false;
            foreach (string file in files)
                list.Items.Add(Path.GetFileName(Path.GetDirectoryName(file)) + "\\"
                    + Path.GetFileName(file) + "   (" + File.GetLastWriteTime(file) + ")");
            list.SelectedIndex = files.Length > 0 ? 0 : -1;
            list.DoubleClick += delegate
            {
                if (list.SelectedIndex >= 0) DialogResult = DialogResult.OK;
            };
            Controls.Add(list);

            var ok = new Button
            {
                Text = "Open", DialogResult = DialogResult.OK,
                Location = new Point(252, 198), Size = new Size(75, 23)
            };
            var cancel = new Button
            {
                Text = "Cancel", DialogResult = DialogResult.Cancel,
                Location = new Point(333, 198), Size = new Size(75, 23)
            };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            UiScaler.Attach(this);
        }

        /// <summary>The chosen file, or null.</summary>
        public string SelectedFile
        {
            get { return list.SelectedIndex < 0 ? null : files[list.SelectedIndex]; }
        }
    }
}
