namespace Grimoire.UI
{
    partial class DropUi
    {
        private System.ComponentModel.IContainer components = null;

        private System.Windows.Forms.ListView listView;
        private System.Windows.Forms.Panel pnlBottom;
        private System.Windows.Forms.TableLayoutPanel tblBottom;
        private System.Windows.Forms.Label lblCount;
        private System.Windows.Forms.CheckBox cbRejectDrop;
        private DarkUI.Controls.DarkButton btnTakedrop;
        private DarkUI.Controls.DarkButton btnTakeAcDrop;
        private DarkUI.Controls.DarkButton darkButton1;
        private DarkUI.Controls.DarkButton darkButton2;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(DropUi));
            this.listView = new System.Windows.Forms.ListView();
            this.pnlBottom = new System.Windows.Forms.Panel();
            this.tblBottom = new System.Windows.Forms.TableLayoutPanel();
            this.lblCount = new System.Windows.Forms.Label();
            this.cbRejectDrop = new System.Windows.Forms.CheckBox();
            this.btnTakedrop = new DarkUI.Controls.DarkButton();
            this.btnTakeAcDrop = new DarkUI.Controls.DarkButton();
            this.darkButton1 = new DarkUI.Controls.DarkButton();
            this.darkButton2 = new DarkUI.Controls.DarkButton();
            this.pnlBottom.SuspendLayout();
            this.tblBottom.SuspendLayout();
            this.SuspendLayout();
            // 
            // listView
            // 
            this.listView.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(24)))), ((int)(((byte)(24)))), ((int)(((byte)(30)))));
            this.listView.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.listView.Dock = System.Windows.Forms.DockStyle.Fill;
            this.listView.ForeColor = System.Drawing.Color.White;
            this.listView.FullRowSelect = true;
            this.listView.GridLines = false;
            this.listView.HideSelection = false;
            this.listView.Location = new System.Drawing.Point(0, 0);
            this.listView.Name = "listView";
            this.listView.Size = new System.Drawing.Size(500, 260);
            this.listView.TabIndex = 0;
            this.listView.UseCompatibleStateImageBehavior = false;
            // 
            // pnlBottom
            // 
            this.pnlBottom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(28)))), ((int)(((byte)(28)))), ((int)(((byte)(36)))));
            this.pnlBottom.Controls.Add(this.tblBottom);
            this.pnlBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlBottom.Name = "pnlBottom";
            this.pnlBottom.Padding = new System.Windows.Forms.Padding(10, 8, 10, 8);
            this.pnlBottom.Size = new System.Drawing.Size(500, 80);
            this.pnlBottom.TabIndex = 1;
            // 
            // tblBottom
            // 
            this.tblBottom.BackColor = System.Drawing.Color.Transparent;
            this.tblBottom.ColumnCount = 3;
            this.tblBottom.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 145F));
            this.tblBottom.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tblBottom.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 130F));
            this.tblBottom.Controls.Add(this.darkButton1, 0, 0);
            this.tblBottom.Controls.Add(this.cbRejectDrop, 1, 0);
            this.tblBottom.Controls.Add(this.btnTakedrop, 2, 0);
            this.tblBottom.Controls.Add(this.darkButton2, 0, 1);
            this.tblBottom.Controls.Add(this.btnTakeAcDrop, 1, 1);
            this.tblBottom.Controls.Add(this.lblCount, 2, 1);
            this.tblBottom.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tblBottom.Name = "tblBottom";
            this.tblBottom.RowCount = 2;
            this.tblBottom.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblBottom.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.tblBottom.TabIndex = 0;
            // 
            // darkButton1
            // 
            this.darkButton1.Checked = false;
            this.darkButton1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.darkButton1.Margin = new System.Windows.Forms.Padding(0, 0, 6, 4);
            this.darkButton1.Name = "darkButton1";
            this.darkButton1.TabIndex = 1;
            this.darkButton1.Text = "Reject & Blacklist";
            this.darkButton1.Click += new System.EventHandler(this.btnRejectBlacklist_Click);
            // 
            // cbRejectDrop
            // 
            this.cbRejectDrop.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.cbRejectDrop.AutoSize = true;
            this.cbRejectDrop.BackColor = System.Drawing.Color.Transparent;
            this.cbRejectDrop.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.cbRejectDrop.Margin = new System.Windows.Forms.Padding(4, 0, 6, 4);
            this.cbRejectDrop.Name = "cbRejectDrop";
            this.cbRejectDrop.TabIndex = 2;
            this.cbRejectDrop.Text = "Reject Ingame Non-AC";
            this.cbRejectDrop.UseVisualStyleBackColor = false;
            this.cbRejectDrop.CheckedChanged += new System.EventHandler(this.RejectIngameDrop_Checkedchanged);
            // 
            // btnTakedrop
            // 
            this.btnTakedrop.Checked = false;
            this.btnTakedrop.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnTakedrop.Margin = new System.Windows.Forms.Padding(6, 0, 0, 4);
            this.btnTakedrop.Name = "btnTakedrop";
            this.btnTakedrop.TabIndex = 3;
            this.btnTakedrop.Text = "Take Selected";
            this.btnTakedrop.Click += new System.EventHandler(this.btnTakeDrop_Click);
            // 
            // darkButton2
            // 
            this.darkButton2.Checked = false;
            this.darkButton2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.darkButton2.Margin = new System.Windows.Forms.Padding(0, 4, 6, 0);
            this.darkButton2.Name = "darkButton2";
            this.darkButton2.TabIndex = 4;
            this.darkButton2.Text = "Clear";
            this.darkButton2.Click += new System.EventHandler(this.btnClear_Click);
            // 
            // btnTakeAcDrop
            // 
            this.btnTakeAcDrop.Checked = false;
            this.btnTakeAcDrop.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnTakeAcDrop.Margin = new System.Windows.Forms.Padding(4, 4, 6, 0);
            this.btnTakeAcDrop.Name = "btnTakeAcDrop";
            this.btnTakeAcDrop.TabIndex = 5;
            this.btnTakeAcDrop.Text = "Take All AC Drop";
            this.btnTakeAcDrop.Click += new System.EventHandler(this.btnTakeAcDrop_Click);
            // 
            // lblCount
            // 
            this.lblCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblCount.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
            this.lblCount.Margin = new System.Windows.Forms.Padding(6, 4, 0, 0);
            this.lblCount.Name = "lblCount";
            this.lblCount.TabIndex = 6;
            this.lblCount.Text = "Drop count : 0";
            this.lblCount.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // DropUi
            // 
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(28)))), ((int)(((byte)(28)))), ((int)(((byte)(36)))));
            this.ClientSize = new System.Drawing.Size(500, 340);
            this.Controls.Add(this.listView);
            this.Controls.Add(this.pnlBottom);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "DropUi";
            this.Text = "DropList";
            this.TopMost = true;
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.DropUi_FormClosing);
            this.pnlBottom.ResumeLayout(false);
            this.tblBottom.ResumeLayout(false);
            this.tblBottom.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
