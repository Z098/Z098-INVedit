namespace INVedit
{
    partial class SettingsForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.table = new System.Windows.Forms.TableLayoutPanel();
            this.labelFont = new System.Windows.Forms.Label();
            this.boxFontSize = new System.Windows.Forms.NumericUpDown();
            this.labelScale = new System.Windows.Forms.Label();
            this.boxScale = new System.Windows.Forms.ComboBox();
            this.checkFront = new System.Windows.Forms.CheckBox();
            this.labelFolder = new System.Windows.Forms.Label();
            this.boxFolder = new System.Windows.Forms.TextBox();
            this.btnBrowse = new System.Windows.Forms.Button();
            this.labelLimit = new System.Windows.Forms.Label();
            this.buttons = new System.Windows.Forms.FlowLayoutPanel();
            this.btnCancel = new System.Windows.Forms.Button();
            this.btnOk = new System.Windows.Forms.Button();
            this.btnReset = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)(this.boxFontSize)).BeginInit();
            this.table.SuspendLayout();
            this.buttons.SuspendLayout();
            this.SuspendLayout();
            //
            // table
            //
            this.table.AutoSize = true;
            this.table.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.table.ColumnCount = 3;
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle());
            this.table.Controls.Add(this.labelFont, 0, 0);
            this.table.Controls.Add(this.boxFontSize, 1, 0);
            this.table.Controls.Add(this.labelScale, 0, 1);
            this.table.Controls.Add(this.boxScale, 1, 1);
            this.table.Controls.Add(this.checkFront, 0, 2);
            this.table.Controls.Add(this.labelFolder, 0, 3);
            this.table.Controls.Add(this.boxFolder, 1, 3);
            this.table.Controls.Add(this.btnBrowse, 2, 3);
            this.table.Controls.Add(this.labelLimit, 0, 4);
            this.table.Controls.Add(this.buttons, 0, 5);
            this.table.Dock = System.Windows.Forms.DockStyle.Fill;
            this.table.Location = new System.Drawing.Point(12, 12);
            this.table.Name = "table";
            this.table.RowCount = 6;
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle());
            this.table.Size = new System.Drawing.Size(300, 120);
            this.table.TabIndex = 0;
            //
            // labelFont
            //
            this.labelFont.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.labelFont.AutoSize = true;
            this.labelFont.Margin = new System.Windows.Forms.Padding(3, 6, 12, 6);
            this.labelFont.Name = "labelFont";
            this.labelFont.TabIndex = 0;
            this.labelFont.Text = "Font size (points):";
            //
            // boxFontSize
            //
            this.boxFontSize.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.boxFontSize.Margin = new System.Windows.Forms.Padding(3, 6, 3, 6);
            this.boxFontSize.Maximum = new decimal(new int[] { 32, 0, 0, 0 });
            this.boxFontSize.Minimum = new decimal(new int[] { 8, 0, 0, 0 });
            this.boxFontSize.Name = "boxFontSize";
            this.boxFontSize.TabIndex = 1;
            this.table.SetColumnSpan(this.boxFontSize, 2);
            this.boxFontSize.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.boxFontSize.Value = new decimal(new int[] { 12, 0, 0, 0 });
            //
            // labelScale
            //
            this.labelScale.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.labelScale.AutoSize = true;
            this.labelScale.Margin = new System.Windows.Forms.Padding(3, 6, 12, 6);
            this.labelScale.Name = "labelScale";
            this.labelScale.TabIndex = 2;
            this.labelScale.Text = "UI scale:";
            //
            // boxScale
            //
            this.boxScale.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.boxScale.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.boxScale.FormattingEnabled = true;
            this.boxScale.Margin = new System.Windows.Forms.Padding(3, 6, 3, 6);
            this.boxScale.Name = "boxScale";
            this.boxScale.TabIndex = 3;
            this.table.SetColumnSpan(this.boxScale, 2);
            //
            // checkFront
            //
            this.checkFront.AutoSize = true;
            this.table.SetColumnSpan(this.checkFront, 3);
            this.checkFront.Margin = new System.Windows.Forms.Padding(3, 6, 3, 6);
            this.checkFront.Name = "checkFront";
            this.checkFront.TabIndex = 4;
            this.checkFront.Text = "Keep INVedit in front of other programs";
            this.checkFront.UseVisualStyleBackColor = true;
            //
            // labelFolder
            //
            this.labelFolder.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.labelFolder.AutoSize = true;
            this.labelFolder.Margin = new System.Windows.Forms.Padding(3, 6, 12, 6);
            this.labelFolder.Name = "labelFolder";
            this.labelFolder.TabIndex = 5;
            this.labelFolder.Text = "Worlds folder:";
            //
            // boxFolder
            //
            this.boxFolder.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.boxFolder.Margin = new System.Windows.Forms.Padding(3, 6, 3, 6);
            this.boxFolder.Name = "boxFolder";
            this.boxFolder.TabIndex = 6;
            //
            // btnBrowse
            //
            this.btnBrowse.AutoSize = true;
            this.btnBrowse.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.btnBrowse.Margin = new System.Windows.Forms.Padding(3, 4, 3, 4);
            this.btnBrowse.Name = "btnBrowse";
            this.btnBrowse.Padding = new System.Windows.Forms.Padding(8, 2, 8, 2);
            this.btnBrowse.TabIndex = 7;
            this.btnBrowse.Text = "Browse...";
            this.btnBrowse.UseVisualStyleBackColor = true;
            this.btnBrowse.Click += new System.EventHandler(this.BtnBrowseClick);
            //
            // labelLimit
            //
            this.labelLimit.AutoSize = true;
            this.table.SetColumnSpan(this.labelLimit, 3);
            this.labelLimit.Margin = new System.Windows.Forms.Padding(3, 6, 3, 0);
            this.labelLimit.Name = "labelLimit";
            this.labelLimit.TabIndex = 8;
            this.labelLimit.Visible = false;
            //
            // buttons
            //
            this.buttons.AutoSize = true;
            this.buttons.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.table.SetColumnSpan(this.buttons, 3);
            this.buttons.Controls.Add(this.btnCancel);
            this.buttons.Controls.Add(this.btnOk);
            this.buttons.Controls.Add(this.btnReset);
            this.buttons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.buttons.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft;
            this.buttons.Margin = new System.Windows.Forms.Padding(0, 12, 0, 0);
            this.buttons.Name = "buttons";
            this.buttons.TabIndex = 9;
            //
            // btnCancel
            //
            this.btnCancel.AutoSize = true;
            this.btnCancel.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.Padding = new System.Windows.Forms.Padding(8, 2, 8, 2);
            this.btnCancel.TabIndex = 2;
            this.btnCancel.Text = "Cancel";
            this.btnCancel.UseVisualStyleBackColor = true;
            //
            // btnOk
            //
            this.btnOk.AutoSize = true;
            this.btnOk.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.btnOk.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.btnOk.Name = "btnOk";
            this.btnOk.Padding = new System.Windows.Forms.Padding(8, 2, 8, 2);
            this.btnOk.TabIndex = 1;
            this.btnOk.Text = "OK";
            this.btnOk.UseVisualStyleBackColor = true;
            //
            // btnReset
            //
            this.btnReset.AutoSize = true;
            this.btnReset.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.btnReset.Name = "btnReset";
            this.btnReset.Padding = new System.Windows.Forms.Padding(8, 2, 8, 2);
            this.btnReset.TabIndex = 0;
            this.btnReset.Text = "Reset to defaults";
            this.btnReset.UseVisualStyleBackColor = true;
            this.btnReset.Click += new System.EventHandler(this.BtnResetClick);
            //
            // SettingsForm
            //
            this.AcceptButton = this.btnOk;
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.AutoSize = true;
            this.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.CancelButton = this.btnCancel;
            this.ClientSize = new System.Drawing.Size(324, 144);
            this.Controls.Add(this.table);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "SettingsForm";
            this.Padding = new System.Windows.Forms.Padding(12);
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Settings";
            ((System.ComponentModel.ISupportInitialize)(this.boxFontSize)).EndInit();
            this.table.ResumeLayout(false);
            this.table.PerformLayout();
            this.buttons.ResumeLayout(false);
            this.buttons.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel table;
        private System.Windows.Forms.Label labelFont;
        private System.Windows.Forms.NumericUpDown boxFontSize;
        private System.Windows.Forms.Label labelScale;
        private System.Windows.Forms.ComboBox boxScale;
        private System.Windows.Forms.Label labelLimit;
        private System.Windows.Forms.CheckBox checkFront;
        private System.Windows.Forms.Label labelFolder;
        private System.Windows.Forms.TextBox boxFolder;
        private System.Windows.Forms.Button btnBrowse;
        private System.Windows.Forms.FlowLayoutPanel buttons;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.Button btnOk;
        private System.Windows.Forms.Button btnReset;
    }
}
