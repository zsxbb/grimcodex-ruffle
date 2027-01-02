using DarkUI.Controls;
using DarkUI.Forms;
using Grimoire.Networking;
using Grimoire.Tools;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Grimoire.UI
{
    public class PacketLogger : GrimDarkForm
    {
        private IContainer components;

        private DarkTextBox txtPackets;

        private DarkButton btnStart;

        private DarkButton btnStop;

        private DarkButton btnCopy;
        private TableLayoutPanel tableLayoutPanel1;
        private Label x;
        private DarkButton btnSpam;
        private DarkButton btnSendOnce;
        private DarkTextBox textToSend;
        private DarkNumericUpDown numSpamTimes;
        private DarkNumericUpDown numSpamDelay;
        private Label label1;
        private Label label2;
        private DarkButton btnClear;

        public static PacketLogger Instance
        {
            get;
        } = new PacketLogger();

        private PacketLogger()
        {
            InitializeComponent();
        }

        private readonly object _packetBufLock = new object();
        private readonly System.Text.StringBuilder _pendingPackets = new System.Text.StringBuilder();
        private System.Windows.Forms.Timer _flushTimer;
        private int _flushScheduled;

        private void btnClear_Click(object sender, EventArgs e)
        {
            lock (_packetBufLock)
                _pendingPackets.Clear();
            txtPackets.Clear();
        }

        private void btnCopy_Click(object sender, EventArgs e)
        {
            FlushPendingPackets();
            if (txtPackets.Text.Length > 0)
            {
                Clipboard.SetText(txtPackets.Text);
            }
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            //Proxy.Instance.ReceivedFromClient -= PacketCaptured;
            btnStart.Enabled = true;
            Flash.FlashCall -= FlashUtil_FlashCall;
            FlushPendingPackets();
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            //Proxy.Instance.ReceivedFromClient += PacketCaptured;
            btnStart.Enabled = false;
            PacketTamperer.EnableSfcDebug();
            Flash.FlashCall -= FlashUtil_FlashCall;
            Flash.FlashCall += FlashUtil_FlashCall;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            Flash.FlashCall -= FlashUtil_FlashCall;
            if (Visible && btnStart?.Enabled == false && !Disposing)
                Flash.FlashCall += FlashUtil_FlashCall;
            if (Visible && IsHandleCreated)
                FlushPendingPackets();
            else if (!Visible && _flushTimer != null)
            {
                _flushTimer.Stop();
                System.Threading.Interlocked.Exchange(ref _flushScheduled, 0);
            }
        }

        private const int MaxPacketTextLength = 200000;

        private void EnqueuePacket(string packet)
        {
            if (string.IsNullOrEmpty(packet) || IsDisposed)
                return;

            lock (_packetBufLock)
            {
                _pendingPackets.Append(packet);
                _pendingPackets.Append(Environment.NewLine);
                if (_pendingPackets.Length > MaxPacketTextLength)
                {
                    string cur = _pendingPackets.ToString();
                    int cut = cur.Length / 2;
                    int nl = cur.IndexOf('\n', cut);
                    _pendingPackets.Clear();
                    if (nl >= 0 && nl + 1 < cur.Length)
                        _pendingPackets.Append(cur, nl + 1, cur.Length - (nl + 1));
                }
            }

            if (!IsHandleCreated || !Visible)
                return;

            if (System.Threading.Interlocked.CompareExchange(ref _flushScheduled, 1, 0) != 0)
                return;

            Action startTimer = () =>
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    System.Threading.Interlocked.Exchange(ref _flushScheduled, 0);
                    return;
                }
                if (_flushTimer == null)
                {
                    _flushTimer = new System.Windows.Forms.Timer { Interval = 40 };
                    _flushTimer.Tick += (s, ev) =>
                    {
                        _flushTimer.Stop();
                        System.Threading.Interlocked.Exchange(ref _flushScheduled, 0);
                        FlushPendingPackets();
                    };
                }
                if (!_flushTimer.Enabled)
                    _flushTimer.Start();
            };

            if (InvokeRequired)
            {
                try { BeginInvoke(startTimer); }
                catch { System.Threading.Interlocked.Exchange(ref _flushScheduled, 0); }
            }
            else
            {
                startTimer();
            }
        }

        private void FlushPendingPackets()
        {
            if (txtPackets == null || txtPackets.IsDisposed)
                return;

            string chunk = null;
            lock (_packetBufLock)
            {
                if (_pendingPackets.Length > 0)
                {
                    chunk = _pendingPackets.ToString();
                    _pendingPackets.Clear();
                }
            }

            if (string.IsNullOrEmpty(chunk))
                return;

            if (txtPackets.TextLength + chunk.Length > MaxPacketTextLength)
            {
                string combined = txtPackets.Text + chunk;
                int cut = combined.Length / 2;
                int nl = combined.IndexOf('\n', cut);
                txtPackets.Text = nl >= 0 && nl + 1 < combined.Length ? combined.Substring(nl + 1) : string.Empty;
                txtPackets.SelectionStart = txtPackets.TextLength;
                return;
            }

            txtPackets.AppendText(chunk);
        }

        private void FlashUtil_FlashCall(object flash, string function, params object[] args)
        {
            if (args == null || args.Length == 0 || args[0] == null)
                return;

            if (function == "packetFromClient")
            {
                EnqueuePacket(args[0].ToString());
            }
        }

        private void PacketCaptured(Networking.Message msg)
        {
            if (msg.RawContent != null && msg.RawContent.Contains("%xt%zm%"))
            {
                EnqueuePacket(msg.RawContent);
            }
        }

        private void PacketLogger_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Flash.FlashCall -= FlashUtil_FlashCall;
                if (_flushTimer != null)
                {
                    _flushTimer.Stop();
                    _flushTimer.Dispose();
                    _flushTimer = null;
                }
                if (components != null)
                {
                    components.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
			this.txtPackets = new DarkUI.Controls.DarkTextBox();
			this.btnStart = new DarkUI.Controls.DarkButton();
			this.btnStop = new DarkUI.Controls.DarkButton();
			this.btnCopy = new DarkUI.Controls.DarkButton();
			this.btnClear = new DarkUI.Controls.DarkButton();
			this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
			this.x = new System.Windows.Forms.Label();
			this.btnSpam = new DarkUI.Controls.DarkButton();
			this.btnSendOnce = new DarkUI.Controls.DarkButton();
			this.textToSend = new DarkUI.Controls.DarkTextBox();
			this.numSpamTimes = new DarkUI.Controls.DarkNumericUpDown();
			this.numSpamDelay = new DarkUI.Controls.DarkNumericUpDown();
			this.label1 = new System.Windows.Forms.Label();
			this.label2 = new System.Windows.Forms.Label();
			this.tableLayoutPanel1.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)(this.numSpamTimes)).BeginInit();
			((System.ComponentModel.ISupportInitialize)(this.numSpamDelay)).BeginInit();
			this.SuspendLayout();
			// 
			// txtPackets
			// 
			this.txtPackets.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.txtPackets.Location = new System.Drawing.Point(12, 12);
			this.txtPackets.MaxLength = 2147483647;
			this.txtPackets.Multiline = true;
			this.txtPackets.Name = "txtPackets";
			this.txtPackets.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
			this.txtPackets.Size = new System.Drawing.Size(427, 234);
			this.txtPackets.TabIndex = 15;
			// 
			// btnStart
			// 
			this.btnStart.Checked = false;
			this.btnStart.Dock = System.Windows.Forms.DockStyle.Fill;
			this.btnStart.Location = new System.Drawing.Point(321, 3);
			this.btnStart.Name = "btnStart";
			this.btnStart.Size = new System.Drawing.Size(103, 24);
			this.btnStart.TabIndex = 16;
			this.btnStart.Text = "Start";
			this.btnStart.Click += new System.EventHandler(this.btnStart_Click);
			// 
			// btnStop
			// 
			this.btnStop.Checked = false;
			this.btnStop.Dock = System.Windows.Forms.DockStyle.Fill;
			this.btnStop.Location = new System.Drawing.Point(215, 3);
			this.btnStop.Name = "btnStop";
			this.btnStop.Size = new System.Drawing.Size(100, 24);
			this.btnStop.TabIndex = 17;
			this.btnStop.Text = "Stop";
			this.btnStop.Click += new System.EventHandler(this.btnStop_Click);
			// 
			// btnCopy
			// 
			this.btnCopy.Checked = false;
			this.btnCopy.Dock = System.Windows.Forms.DockStyle.Fill;
			this.btnCopy.Location = new System.Drawing.Point(109, 3);
			this.btnCopy.Name = "btnCopy";
			this.btnCopy.Size = new System.Drawing.Size(100, 24);
			this.btnCopy.TabIndex = 18;
			this.btnCopy.Text = "Copy";
			this.btnCopy.Click += new System.EventHandler(this.btnCopy_Click);
			// 
			// btnClear
			// 
			this.btnClear.Checked = false;
			this.btnClear.Dock = System.Windows.Forms.DockStyle.Fill;
			this.btnClear.Location = new System.Drawing.Point(3, 3);
			this.btnClear.Name = "btnClear";
			this.btnClear.Size = new System.Drawing.Size(100, 24);
			this.btnClear.TabIndex = 19;
			this.btnClear.Text = "Clear";
			this.btnClear.Click += new System.EventHandler(this.btnClear_Click);
			// 
			// tableLayoutPanel1
			// 
			this.tableLayoutPanel1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.tableLayoutPanel1.ColumnCount = 4;
			this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
			this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
			this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
			this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
			this.tableLayoutPanel1.Controls.Add(this.btnClear, 0, 0);
			this.tableLayoutPanel1.Controls.Add(this.btnStart, 3, 0);
			this.tableLayoutPanel1.Controls.Add(this.btnStop, 2, 0);
			this.tableLayoutPanel1.Controls.Add(this.btnCopy, 1, 0);
			this.tableLayoutPanel1.GrowStyle = System.Windows.Forms.TableLayoutPanelGrowStyle.FixedSize;
			this.tableLayoutPanel1.Location = new System.Drawing.Point(12, 252);
			this.tableLayoutPanel1.Name = "tableLayoutPanel1";
			this.tableLayoutPanel1.RowCount = 1;
			this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 30F));
			this.tableLayoutPanel1.Size = new System.Drawing.Size(427, 30);
			this.tableLayoutPanel1.TabIndex = 20;
			// 
			// x
			// 
			this.x.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.x.AutoSize = true;
			this.x.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
			this.x.Location = new System.Drawing.Point(255, 346);
			this.x.Name = "x";
			this.x.Size = new System.Drawing.Size(12, 13);
			this.x.TabIndex = 10;
			this.x.Text = "x";
			// 
			// btnSpam
			// 
			this.btnSpam.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.btnSpam.Checked = false;
			this.btnSpam.Location = new System.Drawing.Point(278, 339);
			this.btnSpam.Name = "btnSpam";
			this.btnSpam.Size = new System.Drawing.Size(77, 24);
			this.btnSpam.TabIndex = 17;
			this.btnSpam.Text = "Spam";
			this.btnSpam.Click += new System.EventHandler(this.btnSpam_Click);
			// 
			// btnSendOnce
			// 
			this.btnSendOnce.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.btnSendOnce.Checked = false;
			this.btnSendOnce.Location = new System.Drawing.Point(362, 339);
			this.btnSendOnce.Name = "btnSendOnce";
			this.btnSendOnce.Size = new System.Drawing.Size(77, 24);
			this.btnSendOnce.TabIndex = 18;
			this.btnSendOnce.Text = "Send Once";
			this.btnSendOnce.Click += new System.EventHandler(this.btnSendOnce_Click);
			// 
			// textToSend
			// 
			this.textToSend.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.textToSend.Location = new System.Drawing.Point(12, 315);
			this.textToSend.Name = "textToSend";
			this.textToSend.Size = new System.Drawing.Size(427, 20);
			this.textToSend.TabIndex = 31;
			// 
			// numSpamTimes
			// 
			this.numSpamTimes.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
			this.numSpamTimes.IncrementAlternate = new decimal(new int[] {
            10,
            0,
            0,
            65536});
			this.numSpamTimes.Location = new System.Drawing.Point(201, 341);
			this.numSpamTimes.LoopValues = false;
			this.numSpamTimes.Maximum = new decimal(new int[] {
            2000,
            0,
            0,
            0});
			this.numSpamTimes.Name = "numSpamTimes";
			this.numSpamTimes.Size = new System.Drawing.Size(52, 20);
			this.numSpamTimes.TabIndex = 37;
			// 
			// numSpamDelay
			// 
			this.numSpamDelay.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.numSpamDelay.IncrementAlternate = new decimal(new int[] {
            10,
            0,
            0,
            65536});
			this.numSpamDelay.Location = new System.Drawing.Point(12, 340);
			this.numSpamDelay.LoopValues = false;
			this.numSpamDelay.Maximum = new decimal(new int[] {
            2000,
            0,
            0,
            0});
			this.numSpamDelay.Name = "numSpamDelay";
			this.numSpamDelay.Size = new System.Drawing.Size(64, 20);
			this.numSpamDelay.TabIndex = 38;
			this.numSpamDelay.Value = new decimal(new int[] {
            1000,
            0,
            0,
            0});
			// 
			// label1
			// 
			this.label1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
			this.label1.AutoSize = true;
			this.label1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
			this.label1.Location = new System.Drawing.Point(78, 345);
			this.label1.Name = "label1";
			this.label1.Size = new System.Drawing.Size(20, 13);
			this.label1.TabIndex = 39;
			this.label1.Text = "ms";
			// 
			// label2
			// 
			this.label2.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
			this.label2.AutoSize = true;
			this.label2.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(224)))), ((int)(((byte)(224)))));
			this.label2.Location = new System.Drawing.Point(12, 297);
			this.label2.Name = "label2";
			this.label2.Size = new System.Drawing.Size(51, 13);
			this.label2.TabIndex = 40;
			this.label2.Text = "Spammer";
			// 
			// PacketLogger
			// 
			this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
			this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
			this.ClientSize = new System.Drawing.Size(451, 370);
			this.Controls.Add(this.label2);
			this.Controls.Add(this.label1);
			this.Controls.Add(this.numSpamDelay);
			this.Controls.Add(this.tableLayoutPanel1);
			this.Controls.Add(this.numSpamTimes);
			this.Controls.Add(this.txtPackets);
			this.Controls.Add(this.textToSend);
			this.Controls.Add(this.btnSendOnce);
			this.Controls.Add(this.x);
			this.Controls.Add(this.btnSpam);
			this.Icon = global::Properties.Resources.GrimoireIcon;
			this.MinimizeBox = false;
			this.Name = "PacketLogger";
			this.Text = "Packet logger";
			this.TopMost = true;
			this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.PacketLogger_FormClosing);
			this.tableLayoutPanel1.ResumeLayout(false);
			((System.ComponentModel.ISupportInitialize)(this.numSpamTimes)).EndInit();
			((System.ComponentModel.ISupportInitialize)(this.numSpamDelay)).EndInit();
			this.ResumeLayout(false);
			this.PerformLayout();

        }

        private void btnSendOnce_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnSendOnce_ClickAsync(sender, e), nameof(btnSendOnce_Click));

        private async System.Threading.Tasks.Task btnSendOnce_ClickAsync(object sender, EventArgs e)
        {
            if (textToSend.TextLength > 0)
            {
                btnSendOnce.Enabled = false;
                await Proxy.Instance.SendToServer(textToSend.Text);
                btnSendOnce.Enabled = true;
            }
        }

		private bool usingSpammer = true;
        private void btnSpam_Click(object sender, EventArgs e) =>
            _ = Grimoire.UI.UiTasks.Observe(btnSpam_ClickAsync(sender, e), nameof(btnSpam_Click));

        private async System.Threading.Tasks.Task btnSpam_ClickAsync(object sender, EventArgs e)
        {
            if (btnSpam.Text.Equals("Spam"))
			{
				if (textToSend.TextLength < 1) return;
				btnSpam.Text = "Stop";
                btnSendOnce.Enabled = false;
                List<string> listPackets = new List<string>();
                int spamTimes = Decimal.ToInt32(numSpamTimes.Value);
                int spamDelay = Decimal.ToInt32(numSpamDelay.Value);
                if (textToSend.TextLength > 0)
                {
                    listPackets.Add(textToSend.Text);
                    if (spamTimes > 0)
					{
						usingSpammer = false;
						int i = 1;
						while (i <= spamTimes && btnSpam.Text.Equals("Stop"))
						{
							await Proxy.Instance.SendToServer(textToSend.Text);
							await Task.Delay(spamDelay);
							i++;
						}
						btnSpam.Text = "Spam";
						btnSendOnce.Enabled = true;
					}
                    else
                    {
						usingSpammer = true;
						Spammer.Instance.Start(listPackets, spamDelay);
                    }
                }
            }
            else
			{
				btnSpam.Text = "Spam";
				btnSendOnce.Enabled = true;
				if (usingSpammer) Spammer.Instance.Stop();
			}
        }
    }
}