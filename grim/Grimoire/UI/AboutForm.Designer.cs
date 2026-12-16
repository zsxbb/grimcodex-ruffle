namespace Grimoire.UI
{
    partial class AboutForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        public static AboutForm Instance = new AboutForm();
      
        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tintedGithubIcon?.Dispose();
                _tintedGithubIcon = null;
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
			System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(AboutForm));
			this.panel1 = new System.Windows.Forms.Panel();
			this.pbKuzyph = new System.Windows.Forms.PictureBox();
			this.darkLabel4 = new DarkUI.Controls.DarkLabel();
			this.lblZee = new DarkUI.Controls.DarkLabel();
			this.pbBuyCoffee = new System.Windows.Forms.PictureBox();
			this.lblBuyCoffee = new DarkUI.Controls.DarkLabel();
			this.lblSwfInfo = new DarkUI.Controls.DarkLabel();
			this.btnLoadSWF = new DarkUI.Controls.DarkButton();
			this.tbGameSWF = new DarkUI.Controls.DarkTextBox();
			this.pbFrozttGithub = new System.Windows.Forms.PictureBox();
			this.pbZee = new System.Windows.Forms.PictureBox();
			this.darkLabel6 = new DarkUI.Controls.DarkLabel();
			this.darkLabel3 = new DarkUI.Controls.DarkLabel();
			this.lblVersion = new DarkUI.Controls.DarkLabel();
			this.rtbCredits = new System.Windows.Forms.RichTextBox();
			this.panel2 = new System.Windows.Forms.Panel();
			this.pbGrimoireBig = new System.Windows.Forms.PictureBox();
			this.appName = new DarkUI.Controls.DarkLabel();
			this.pbCatGithub = new System.Windows.Forms.PictureBox();
			this.pbsatanGithub = new System.Windows.Forms.PictureBox();
			this.lblCat = new DarkUI.Controls.DarkLabel();
			this.lblWisp = new DarkUI.Controls.DarkLabel();
			this.darkLabel1 = new DarkUI.Controls.DarkLabel();
			this.label1 = new System.Windows.Forms.Label();
			this.darkLabelCodexTeam = new DarkUI.Controls.DarkLabel();
			this.pbDiscordCodex = new System.Windows.Forms.PictureBox();
			this.lblDiscordCodex = new DarkUI.Controls.DarkLabel();
			this.pbCodexGithub = new System.Windows.Forms.PictureBox();
			this.lblCodexGithub = new DarkUI.Controls.DarkLabel();
			this.darkLabelGrimoire = new DarkUI.Controls.DarkLabel();
			this.pbGrimoireGithub = new System.Windows.Forms.PictureBox();
			this.lblGrimoireGithub = new DarkUI.Controls.DarkLabel();
			this.darkLabelRuffle = new DarkUI.Controls.DarkLabel();
			this.pbRuffleGithub = new System.Windows.Forms.PictureBox();
			this.lblRuffleGithub = new DarkUI.Controls.DarkLabel();
			this.panel1.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.pbKuzyph)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbDiscordCodex)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbBuyCoffee)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbCodexGithub)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbGrimoireGithub)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbRuffleGithub)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbFrozttGithub)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbZee)).BeginInit();
			this.panel2.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.pbGrimoireBig)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbCatGithub)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.pbsatanGithub)).BeginInit();
			this.SuspendLayout();
			// 
			// panel1
			// 
			this.panel1.Controls.Add(this.darkLabelCodexTeam);
			this.panel1.Controls.Add(this.pbDiscordCodex);
			this.panel1.Controls.Add(this.lblDiscordCodex);
			this.panel1.Controls.Add(this.pbCodexGithub);
			this.panel1.Controls.Add(this.lblCodexGithub);
			this.panel1.Controls.Add(this.darkLabelGrimoire);
			this.panel1.Controls.Add(this.pbGrimoireGithub);
			this.panel1.Controls.Add(this.lblGrimoireGithub);
			this.panel1.Controls.Add(this.darkLabelRuffle);
			this.panel1.Controls.Add(this.pbRuffleGithub);
			this.panel1.Controls.Add(this.lblRuffleGithub);
			this.panel1.Controls.Add(this.pbKuzyph);
			this.panel1.Controls.Add(this.darkLabel4);
			this.panel1.Controls.Add(this.pbZee);
			this.panel1.Controls.Add(this.lblZee);
			this.panel1.Controls.Add(this.pbBuyCoffee);
			this.panel1.Controls.Add(this.lblBuyCoffee);
			this.panel1.Controls.Add(this.lblSwfInfo);
			this.panel1.Controls.Add(this.btnLoadSWF);
			this.panel1.Controls.Add(this.tbGameSWF);
			this.panel1.Controls.Add(this.pbFrozttGithub);
			this.panel1.Controls.Add(this.darkLabel6);
			this.panel1.Controls.Add(this.darkLabel3);
			this.panel1.Controls.Add(this.lblVersion);
			this.panel1.Controls.Add(this.rtbCredits);
			this.panel1.Controls.Add(this.panel2);
			this.panel1.Controls.Add(this.appName);
			this.panel1.Controls.Add(this.pbCatGithub);
			this.panel1.Controls.Add(this.pbsatanGithub);
			this.panel1.Controls.Add(this.lblCat);
			this.panel1.Controls.Add(this.lblWisp);
			this.panel1.Controls.Add(this.darkLabel1);
			this.panel1.Controls.Add(this.label1);
			this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;
			this.panel1.Location = new System.Drawing.Point(0, 0);
			this.panel1.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.panel1.Name = "panel1";
			this.panel1.Size = new System.Drawing.Size(600, 658);
			this.panel1.TabIndex = 3;
			// 
			// darkLabelCodexTeam
			// 
			this.darkLabelCodexTeam.AutoSize = true;
			this.darkLabelCodexTeam.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabelCodexTeam.Location = new System.Drawing.Point(18, 76);
			this.darkLabelCodexTeam.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabelCodexTeam.Name = "darkLabelCodexTeam";
			this.darkLabelCodexTeam.Size = new System.Drawing.Size(107, 20);
			this.darkLabelCodexTeam.TabIndex = 31;
			this.darkLabelCodexTeam.Text = "GrimCodex Team";
			// 
			// pbDiscordCodex
			// 
			this.pbDiscordCodex.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbDiscordCodex.Image = ((System.Drawing.Image)(resources.GetObject("pbKuzyph.Image")));
			this.pbDiscordCodex.InitialImage = null;
			this.pbDiscordCodex.Location = new System.Drawing.Point(26, 100);
			this.pbDiscordCodex.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbDiscordCodex.Name = "pbDiscordCodex";
			this.pbDiscordCodex.Size = new System.Drawing.Size(22, 22);
			this.pbDiscordCodex.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbDiscordCodex.TabIndex = 32;
			this.pbDiscordCodex.TabStop = false;
			// 
			// lblDiscordCodex
			// 
			this.lblDiscordCodex.AutoSize = true;
			this.lblDiscordCodex.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblDiscordCodex.Location = new System.Drawing.Point(54, 101);
			this.lblDiscordCodex.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblDiscordCodex.Name = "lblDiscordCodex";
			this.lblDiscordCodex.Size = new System.Drawing.Size(76, 20);
			this.lblDiscordCodex.TabIndex = 33;
			this.lblDiscordCodex.Text = "omgsxbb";
			// 
			// pbBuyCoffee
			// 
			this.pbBuyCoffee.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch;
			this.pbBuyCoffee.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbBuyCoffee.Image = global::Properties.Resources.Kofipb;
			this.pbBuyCoffee.InitialImage = null;
			this.pbBuyCoffee.Location = new System.Drawing.Point(26, 126);
			this.pbBuyCoffee.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbBuyCoffee.Name = "pbBuyCoffee";
			this.pbBuyCoffee.Size = new System.Drawing.Size(22, 22);
			this.pbBuyCoffee.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbBuyCoffee.TabIndex = 24;
			this.pbBuyCoffee.TabStop = false;
			this.pbBuyCoffee.Click += new System.EventHandler(this.pbBuyCoffee_Click);
			// 
			// lblBuyCoffee
			// 
			this.lblBuyCoffee.AutoSize = true;
			this.lblBuyCoffee.Cursor = System.Windows.Forms.Cursors.Hand;
			this.lblBuyCoffee.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblBuyCoffee.Location = new System.Drawing.Point(54, 127);
			this.lblBuyCoffee.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblBuyCoffee.Name = "lblBuyCoffee";
			this.lblBuyCoffee.Size = new System.Drawing.Size(184, 20);
			this.lblBuyCoffee.TabIndex = 23;
			this.lblBuyCoffee.Text = "Click to Support CODEX";
			this.lblBuyCoffee.Click += new System.EventHandler(this.lblBuyCoffee_Click);
			// 
			// pbCodexGithub
			// 
			this.pbCodexGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbCodexGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbCodexGithub.Image = global::Properties.Resources.GitHub;
			this.pbCodexGithub.InitialImage = null;
			this.pbCodexGithub.Location = new System.Drawing.Point(26, 152);
			this.pbCodexGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbCodexGithub.Name = "pbCodexGithub";
			this.pbCodexGithub.Size = new System.Drawing.Size(22, 22);
			this.pbCodexGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbCodexGithub.TabIndex = 34;
			this.pbCodexGithub.TabStop = false;
			this.pbCodexGithub.Click += new System.EventHandler(this.pbCodexGithub_Click);
			// 
			// lblCodexGithub
			// 
			this.lblCodexGithub.AutoSize = true;
			this.lblCodexGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.lblCodexGithub.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblCodexGithub.Location = new System.Drawing.Point(54, 153);
			this.lblCodexGithub.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblCodexGithub.Name = "lblCodexGithub";
			this.lblCodexGithub.Size = new System.Drawing.Size(140, 20);
			this.lblCodexGithub.TabIndex = 35;
			this.lblCodexGithub.Text = "GitHub Releases";
			this.lblCodexGithub.Click += new System.EventHandler(this.lblCodexGithub_Click);
			// 
			// darkLabel3
			// 
			this.darkLabel3.AutoSize = true;
			this.darkLabel3.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabel3.Location = new System.Drawing.Point(18, 184);
			this.darkLabel3.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabel3.Name = "darkLabel3";
			this.darkLabel3.Size = new System.Drawing.Size(154, 20);
			this.darkLabel3.TabIndex = 15;
			this.darkLabel3.Text = "The Grimlite Li Team";
			// 
			// pbFrozttGithub
			// 
			this.pbFrozttGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbFrozttGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbFrozttGithub.Image = ((System.Drawing.Image)(resources.GetObject("pbFrozttGithub.Image")));
			this.pbFrozttGithub.InitialImage = null;
			this.pbFrozttGithub.Location = new System.Drawing.Point(26, 208);
			this.pbFrozttGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbFrozttGithub.Name = "pbFrozttGithub";
			this.pbFrozttGithub.Size = new System.Drawing.Size(22, 22);
			this.pbFrozttGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbFrozttGithub.TabIndex = 17;
			this.pbFrozttGithub.TabStop = false;
			this.pbFrozttGithub.Click += new System.EventHandler(this.pbFrozttGithub_Click);
			// 
			// darkLabel6
			// 
			this.darkLabel6.AutoSize = true;
			this.darkLabel6.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabel6.Location = new System.Drawing.Point(54, 209);
			this.darkLabel6.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabel6.Name = "darkLabel6";
			this.darkLabel6.Size = new System.Drawing.Size(69, 20);
			this.darkLabel6.TabIndex = 16;
			this.darkLabel6.Text = "Froztt13";
			// 
			// pbKuzyph
			// 
			this.pbKuzyph.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbKuzyph.Image = ((System.Drawing.Image)(resources.GetObject("pbKuzyph.Image")));
			this.pbKuzyph.InitialImage = null;
			this.pbKuzyph.Location = new System.Drawing.Point(26, 234);
			this.pbKuzyph.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbKuzyph.Name = "pbKuzyph";
			this.pbKuzyph.Size = new System.Drawing.Size(22, 22);
			this.pbKuzyph.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbKuzyph.TabIndex = 28;
			this.pbKuzyph.TabStop = false;
			this.pbKuzyph.Click += new System.EventHandler(this.pictureBox1_Click);
			// 
			// darkLabel4
			// 
			this.darkLabel4.AutoSize = true;
			this.darkLabel4.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabel4.Location = new System.Drawing.Point(54, 235);
			this.darkLabel4.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabel4.Name = "darkLabel4";
			this.darkLabel4.Size = new System.Drawing.Size(61, 20);
			this.darkLabel4.TabIndex = 27;
			this.darkLabel4.Text = "Kuzyph";
			// 
			// pbZee
			// 
			this.pbZee.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Stretch;
			this.pbZee.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbZee.Image = global::Properties.Resources.Kofipb;
			this.pbZee.InitialImage = null;
			this.pbZee.Location = new System.Drawing.Point(26, 260);
			this.pbZee.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbZee.Name = "pbZee";
			this.pbZee.Size = new System.Drawing.Size(22, 22);
			this.pbZee.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbZee.TabIndex = 29;
			this.pbZee.TabStop = false;
			this.pbZee.Visible = true;
			this.pbZee.Click += new System.EventHandler(this.pbZee_Click);
			// 
			// lblZee
			// 
			this.lblZee.AutoSize = true;
			this.lblZee.Cursor = System.Windows.Forms.Cursors.Hand;
			this.lblZee.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblZee.Location = new System.Drawing.Point(54, 261);
			this.lblZee.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblZee.Name = "lblZee";
			this.lblZee.Size = new System.Drawing.Size(34, 20);
			this.lblZee.TabIndex = 30;
			this.lblZee.Text = "Zee";
			this.lblZee.Click += new System.EventHandler(this.lblZee_Click);
			// 
			// lblSwfInfo
			// 
			this.lblSwfInfo.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.lblSwfInfo.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblSwfInfo.Location = new System.Drawing.Point(406, 556);
			this.lblSwfInfo.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblSwfInfo.Name = "lblSwfInfo";
			this.lblSwfInfo.Size = new System.Drawing.Size(176, 20);
			this.lblSwfInfo.TabIndex = 21;
			this.lblSwfInfo.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			// 
			// btnLoadSWF
			// 
			this.btnLoadSWF.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.btnLoadSWF.Checked = false;
			this.btnLoadSWF.Location = new System.Drawing.Point(406, 614);
			this.btnLoadSWF.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.btnLoadSWF.Name = "btnLoadSWF";
			this.btnLoadSWF.Size = new System.Drawing.Size(176, 30);
			this.btnLoadSWF.TabIndex = 19;
			this.btnLoadSWF.Text = "Load Game SWF";
			this.btnLoadSWF.Click += new System.EventHandler(this.btnLoadSWF_Click);
			// 
			// tbGameSWF
			// 
			this.tbGameSWF.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.tbGameSWF.Location = new System.Drawing.Point(406, 580);
			this.tbGameSWF.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.tbGameSWF.Name = "tbGameSWF";
			this.tbGameSWF.Size = new System.Drawing.Size(176, 26);
			this.tbGameSWF.TabIndex = 18;
			this.tbGameSWF.Text = "Loader/grimoire.swf";
			// 
			// lblVersion
			// 
			this.lblVersion.AutoSize = true;
			this.lblVersion.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblVersion.Location = new System.Drawing.Point(20, 46);
			this.lblVersion.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblVersion.Name = "lblVersion";
			this.lblVersion.Size = new System.Drawing.Size(59, 20);
			this.lblVersion.TabIndex = 14;
			this.lblVersion.Text = "version";
			// 
			// rtbCredits
			// 
			this.rtbCredits.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.rtbCredits.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
			this.rtbCredits.BorderStyle = System.Windows.Forms.BorderStyle.None;
			this.rtbCredits.Cursor = System.Windows.Forms.Cursors.Default;
			this.rtbCredits.ForeColor = System.Drawing.Color.Gainsboro;
			this.rtbCredits.Location = new System.Drawing.Point(18, 480);
			this.rtbCredits.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.rtbCredits.Name = "rtbCredits";
			this.rtbCredits.ReadOnly = true;
			this.rtbCredits.Size = new System.Drawing.Size(376, 166);
			this.rtbCredits.TabIndex = 13;
			this.rtbCredits.Text = resources.GetString("rtbCredits.Text");
			// 
			// panel2
			// 
			this.panel2.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
			this.panel2.Controls.Add(this.pbGrimoireBig);
			this.panel2.Location = new System.Drawing.Point(366, 18);
			this.panel2.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.panel2.Name = "panel2";
			this.panel2.Size = new System.Drawing.Size(216, 216);
			this.panel2.TabIndex = 12;
			// 
			// pbGrimoireBig
			// 
			this.pbGrimoireBig.Dock = System.Windows.Forms.DockStyle.Fill;
			this.pbGrimoireBig.Image = global::Properties.Resources.GrimoireIconBig;
			this.pbGrimoireBig.Location = new System.Drawing.Point(0, 0);
			this.pbGrimoireBig.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbGrimoireBig.Name = "pbGrimoireBig";
			this.pbGrimoireBig.Size = new System.Drawing.Size(216, 216);
			this.pbGrimoireBig.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbGrimoireBig.TabIndex = 0;
			this.pbGrimoireBig.TabStop = false;
			// 
			// appName
			// 
			this.appName.AutoSize = true;
			this.appName.Font = new System.Drawing.Font("Microsoft Sans Serif", 13.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
			this.appName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.appName.Location = new System.Drawing.Point(16, 14);
			this.appName.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.appName.Name = "appName";
			this.appName.Size = new System.Drawing.Size(149, 30);
			this.appName.TabIndex = 9;
			this.appName.Text = "GrimCodex Ruffle";
			// 
			// darkLabel1
			// 
			this.darkLabel1.AutoSize = true;
			this.darkLabel1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabel1.Location = new System.Drawing.Point(18, 290);
			this.darkLabel1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabel1.Name = "darkLabel1";
			this.darkLabel1.Size = new System.Drawing.Size(138, 20);
			this.darkLabel1.TabIndex = 5;
			this.darkLabel1.Text = "The Grimlite Team";
			// 
			// pbsatanGithub
			// 
			this.pbsatanGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbsatanGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbsatanGithub.Image = global::Properties.Resources.GitHub;
			this.pbsatanGithub.Location = new System.Drawing.Point(26, 314);
			this.pbsatanGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbsatanGithub.Name = "pbsatanGithub";
			this.pbsatanGithub.Size = new System.Drawing.Size(22, 22);
			this.pbsatanGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbsatanGithub.TabIndex = 7;
			this.pbsatanGithub.TabStop = false;
			this.pbsatanGithub.Click += new System.EventHandler(this.pbsatanGithub_Click);
			// 
			// lblWisp
			// 
			this.lblWisp.AutoSize = true;
			this.lblWisp.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblWisp.Location = new System.Drawing.Point(54, 315);
			this.lblWisp.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblWisp.Name = "lblWisp";
			this.lblWisp.Size = new System.Drawing.Size(84, 20);
			this.lblWisp.TabIndex = 6;
			this.lblWisp.Text = "wisp/satan";
			// 
			// pbCatGithub
			// 
			this.pbCatGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbCatGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbCatGithub.Image = global::Properties.Resources.GitHub;
			this.pbCatGithub.Location = new System.Drawing.Point(26, 340);
			this.pbCatGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbCatGithub.Name = "pbCatGithub";
			this.pbCatGithub.Size = new System.Drawing.Size(22, 22);
			this.pbCatGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbCatGithub.TabIndex = 7;
			this.pbCatGithub.TabStop = false;
			this.pbCatGithub.Click += new System.EventHandler(this.pbCatGithub_Click);
			// 
			// lblCat
			// 
			this.lblCat.AutoSize = true;
			this.lblCat.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblCat.Location = new System.Drawing.Point(54, 341);
			this.lblCat.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblCat.Name = "lblCat";
			this.lblCat.Size = new System.Drawing.Size(31, 20);
			this.lblCat.TabIndex = 6;
			this.lblCat.Text = "cat";
			// 
			// darkLabelGrimoire
			// 
			this.darkLabelGrimoire.AutoSize = true;
			this.darkLabelGrimoire.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabelGrimoire.Location = new System.Drawing.Point(18, 370);
			this.darkLabelGrimoire.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabelGrimoire.Name = "darkLabelGrimoire";
			this.darkLabelGrimoire.Size = new System.Drawing.Size(68, 20);
			this.darkLabelGrimoire.TabIndex = 36;
			this.darkLabelGrimoire.Text = "Grimoire";
			// 
			// pbGrimoireGithub
			// 
			this.pbGrimoireGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbGrimoireGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbGrimoireGithub.Image = global::Properties.Resources.GitHub;
			this.pbGrimoireGithub.InitialImage = null;
			this.pbGrimoireGithub.Location = new System.Drawing.Point(26, 394);
			this.pbGrimoireGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbGrimoireGithub.Name = "pbGrimoireGithub";
			this.pbGrimoireGithub.Size = new System.Drawing.Size(22, 22);
			this.pbGrimoireGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbGrimoireGithub.TabIndex = 37;
			this.pbGrimoireGithub.TabStop = false;
			this.pbGrimoireGithub.Click += new System.EventHandler(this.pbGrimoireGithub_Click);
			// 
			// lblGrimoireGithub
			// 
			this.lblGrimoireGithub.AutoSize = true;
			this.lblGrimoireGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.lblGrimoireGithub.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblGrimoireGithub.Location = new System.Drawing.Point(54, 395);
			this.lblGrimoireGithub.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblGrimoireGithub.Name = "lblGrimoireGithub";
			this.lblGrimoireGithub.Size = new System.Drawing.Size(134, 20);
			this.lblGrimoireGithub.TabIndex = 38;
			this.lblGrimoireGithub.Text = "gitgudneo/Grimoire";
			this.lblGrimoireGithub.Click += new System.EventHandler(this.lblGrimoireGithub_Click);
			// 
			// darkLabelRuffle
			// 
			this.darkLabelRuffle.AutoSize = true;
			this.darkLabelRuffle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.darkLabelRuffle.Location = new System.Drawing.Point(18, 424);
			this.darkLabelRuffle.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.darkLabelRuffle.Name = "darkLabelRuffle";
			this.darkLabelRuffle.Size = new System.Drawing.Size(52, 20);
			this.darkLabelRuffle.TabIndex = 39;
			this.darkLabelRuffle.Text = "Ruffle";
			// 
			// pbRuffleGithub
			// 
			this.pbRuffleGithub.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
			this.pbRuffleGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.pbRuffleGithub.Image = global::Properties.Resources.GitHub;
			this.pbRuffleGithub.InitialImage = null;
			this.pbRuffleGithub.Location = new System.Drawing.Point(26, 448);
			this.pbRuffleGithub.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.pbRuffleGithub.Name = "pbRuffleGithub";
			this.pbRuffleGithub.Size = new System.Drawing.Size(22, 22);
			this.pbRuffleGithub.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			this.pbRuffleGithub.TabIndex = 40;
			this.pbRuffleGithub.TabStop = false;
			this.pbRuffleGithub.Click += new System.EventHandler(this.pbRuffleGithub_Click);
			// 
			// lblRuffleGithub
			// 
			this.lblRuffleGithub.AutoSize = true;
			this.lblRuffleGithub.Cursor = System.Windows.Forms.Cursors.Hand;
			this.lblRuffleGithub.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(220)))), ((int)(((byte)(220)))));
			this.lblRuffleGithub.Location = new System.Drawing.Point(54, 449);
			this.lblRuffleGithub.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.lblRuffleGithub.Name = "lblRuffleGithub";
			this.lblRuffleGithub.Size = new System.Drawing.Size(110, 20);
			this.lblRuffleGithub.TabIndex = 41;
			this.lblRuffleGithub.Text = "ruffle-rs/ruffle";
			this.lblRuffleGithub.Click += new System.EventHandler(this.lblRuffleGithub_Click);
			// 
			// label1
			// 
			this.label1.AutoSize = true;
			this.label1.FlatStyle = System.Windows.Forms.FlatStyle.Popup;
			this.label1.ForeColor = System.Drawing.Color.Gainsboro;
			this.label1.Location = new System.Drawing.Point(50, 290);
			this.label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(0, 20);
			this.label1.TabIndex = 4;
			this.label1.TextAlign = System.Drawing.ContentAlignment.TopCenter;
			// 
			// AboutForm
			// 
			this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 20F);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
			this.ClientSize = new System.Drawing.Size(600, 658);
			this.Controls.Add(this.panel1);
			this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
			this.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
			this.MaximizeBox = false;
			this.MinimizeBox = false;
			this.MinimumSize = new System.Drawing.Size(520, 520);
			this.Name = "AboutForm";
			this.Text = "About";
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.AboutForm_FormClosing);
			this.Load += new System.EventHandler(this.AboutForm_Load);
			this.panel1.ResumeLayout(false);
			this.panel1.PerformLayout();
			((System.ComponentModel.ISupportInitialize)(this.pbKuzyph)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbDiscordCodex)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbBuyCoffee)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbCodexGithub)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbGrimoireGithub)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbRuffleGithub)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbFrozttGithub)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbZee)).EndInit();
			this.panel2.ResumeLayout(false);
			((System.ComponentModel.ISupportInitialize)(this.pbGrimoireBig)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbCatGithub)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.pbsatanGithub)).EndInit();
			this.ResumeLayout(false);

        }

        #endregion
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.PictureBox pbCatGithub;
        private System.Windows.Forms.PictureBox pbsatanGithub;
        private DarkUI.Controls.DarkLabel lblCat;
        private DarkUI.Controls.DarkLabel lblWisp;
        private DarkUI.Controls.DarkLabel darkLabel1;
        private DarkUI.Controls.DarkLabel appName;

        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.PictureBox pbGrimoireBig;
        private System.Windows.Forms.RichTextBox rtbCredits;

        private DarkUI.Controls.DarkLabel darkLabel3;
        public DarkUI.Controls.DarkLabel lblVersion;
        private DarkUI.Controls.DarkLabel darkLabel6;
		private System.Windows.Forms.PictureBox pbFrozttGithub;
		private System.Windows.Forms.PictureBox pbZee;
        private DarkUI.Controls.DarkTextBox tbGameSWF;
        private DarkUI.Controls.DarkButton btnLoadSWF;
        private DarkUI.Controls.DarkLabel lblSwfInfo;
		private System.Windows.Forms.PictureBox pbBuyCoffee;
		private DarkUI.Controls.DarkLabel lblBuyCoffee;
        private System.Windows.Forms.PictureBox pbKuzyph;
        private DarkUI.Controls.DarkLabel darkLabel4;
		private DarkUI.Controls.DarkLabel lblZee;
        private DarkUI.Controls.DarkLabel darkLabelCodexTeam;
        private System.Windows.Forms.PictureBox pbDiscordCodex;
        private DarkUI.Controls.DarkLabel lblDiscordCodex;
        private System.Windows.Forms.PictureBox pbCodexGithub;
        private DarkUI.Controls.DarkLabel lblCodexGithub;
        private DarkUI.Controls.DarkLabel darkLabelGrimoire;
        private System.Windows.Forms.PictureBox pbGrimoireGithub;
        private DarkUI.Controls.DarkLabel lblGrimoireGithub;
        private DarkUI.Controls.DarkLabel darkLabelRuffle;
        private System.Windows.Forms.PictureBox pbRuffleGithub;
        private DarkUI.Controls.DarkLabel lblRuffleGithub;
    }
}