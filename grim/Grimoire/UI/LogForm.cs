using DarkUI.Controls;
using DarkUI.Forms;
using Grimoire.Botting;
using Grimoire.Tools;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Grimoire.UI
{
	public class LogForm : GrimDarkForm
	{
		public class DebugLogger : TraceListener
		{
			private LogForm log;
			public bool IsEnabled { get; set; }

			public DebugLogger(LogForm log)
			{
				this.log = log;
				IsEnabled = false;
			}

			public override void Write(string message)
			{
				if (IsEnabled)
					log.AppendDebug(message);
			}

			public override void WriteLine(string message)
			{
				if (IsEnabled)
					log.AppendDebug(message);
			}
		}

		public static DebugLogger logRec;

		private IContainer components;

		public TextBox iable;

		private DarkButton btnClear;

		private DarkButton btnSave;

		private DarkButton btnStart;

		private DarkButton btnStop;

		private FlatTabControl.FlatTabControl tabLogs;

		private TabPage tabLogDebug;

		private TabPage tabLogScript;

		public DarkTextBox txtLogDebug;

		public DarkTextBox txtLogScript;

		private TabPage tabLogDrops;

		private TabPage tabLogChat;

		private DarkTextBox txtLogDrops;

		private ContextMenuStrip contextMenuStrip1;

		private ToolStripMenuItem changeFontToolStripMenuItem;

		private ToolStripMenuItem changeColorToolStripMenuItem;

		private ColorDialog colorDialog1;
        private TableLayoutPanel tableLayoutPanel1;
        public DarkTextBox txtLogChat;

		public bool IsDebugLoggingEnabled { get; set; }

		public TextBox SelectedLog
		{
			get
			{
				if (tabLogs.SelectedIndex == 0)
				{
					return txtLogDebug;
				}
				else if (tabLogs.SelectedIndex == 1)
				{
					return txtLogScript;
				}
				else
				{
					return txtLogChat;
				}
			}
		}

		private static LogForm _instance;

		public static LogForm ExistingInstance => (_instance != null && !_instance.IsDisposed) ? _instance : null;

		public static LogForm Instance
		{
			get
			{
				if (_instance != null && !_instance.IsDisposed)
					return _instance;

				Root root = Root.Instance;
				if (root != null && !root.IsDisposed && root.IsHandleCreated && root.InvokeRequired)
				{
					return (LogForm)root.Invoke(new Func<LogForm>(() =>
						(_instance == null || _instance.IsDisposed) ? (_instance = new LogForm()) : _instance));
				}

				return _instance = new LogForm();
			}
		}

		public LogForm()
		{
			_instance = this;
			InitializeComponent();
			logRec = new DebugLogger(this);
			// default: not logging
			try
			{
				if (btnStart != null && btnStop != null)
				{
					btnStart.Enabled = true;
					btnStop.Enabled = false;
				}
			}
			catch { }
		}

		private void LogForm_Load(object sender, EventArgs e)
		{
			FormClosing -= LogForm_FormClosing;
			FormClosing += LogForm_FormClosing;
			Config cfg = Config.Load(Application.StartupPath + "\\config.cfg");
			string font = cfg.Get("font");
			float fontSize = float.Parse(cfg.Get("fontSize") ?? "8.25", System.Globalization.CultureInfo.InvariantCulture.NumberFormat);
			if (font != null)
			{
				this.Font = new Font(font, fontSize, FontStyle.Regular, GraphicsUnit.Point, 0);
			}
			FlushPendingLogs();
		}

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (Visible && IsHandleCreated)
			{
				FlushPendingLogs();
			}
			else if (!Visible && _flushTimer != null)
			{
				_flushTimer.Stop();
				System.Threading.Interlocked.Exchange(ref _flushScheduled, 0);
			}
		}

		private void LogForm_FormClosing(object sender, FormClosingEventArgs e)
		{
			Hide();
			e.Cancel = true;
		}

		//
		// Append Debug
		//
		public void devDebug(string msg) 
		{
			if (ClientConfig.GetValue(ClientConfig.C_LOG_DEBUG_SWF) == "true")
			{
				Console.WriteLine(msg);
				AppendDebug(msg,true,true);
			}
        }
		public void AppendDebug(string text)
		{
			AppendDebug(text, true, false);
		}

		public void AppendDebug(string text, bool ignoreInvoke)
		{
			AppendDebug(text, ignoreInvoke, false);
		}

		private const int MaxLogTextLength = 200000;
		private readonly object _pendingLogsLock = new object();
		private readonly Dictionary<TextBox, StringBuilder> _pendingLogs = new Dictionary<TextBox, StringBuilder>();
		private readonly HashSet<TextBox> _pendingClears = new HashSet<TextBox>();
		private System.Windows.Forms.Timer _flushTimer;
		private int _flushScheduled;

		private void BufferPendingLog(TextBox box, string text)
		{
			lock (_pendingLogsLock)
			{
				if (!_pendingLogs.TryGetValue(box, out StringBuilder sb))
				{
					sb = new StringBuilder();
					_pendingLogs[box] = sb;
				}
				if (text.Contains("{CLEAR}"))
				{
					sb.Clear();
					_pendingClears.Add(box);
				}
				sb.Append(text);
				sb.Append("\r\n");
				if (sb.Length > MaxLogTextLength)
				{
					string current = sb.ToString();
					int cut = current.Length / 2;
					int nl = current.IndexOf('\n', cut);
					sb.Clear();
					if (nl >= 0 && nl + 1 < current.Length)
						sb.Append(current, nl + 1, current.Length - (nl + 1));
				}
			}
		}

		private void ScheduleUiFlush()
		{
			if (IsDisposed || !IsHandleCreated || !Visible)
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
					_flushTimer.Tick += (s, e) =>
					{
						_flushTimer.Stop();
						System.Threading.Interlocked.Exchange(ref _flushScheduled, 0);
						FlushPendingLogs();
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

		private static void AppendRawOnUiThread(TextBox box, string chunk)
		{
			if (box == null || box.IsDisposed || string.IsNullOrEmpty(chunk))
				return;

			if (box.TextLength + chunk.Length > MaxLogTextLength)
			{
				string combined = box.Text + chunk;
				if (combined.Length > MaxLogTextLength)
				{
					int cut = combined.Length / 2;
					int nl = combined.IndexOf('\n', cut);
					box.Text = nl >= 0 && nl + 1 < combined.Length ? combined.Substring(nl + 1) : string.Empty;
					box.SelectionStart = box.TextLength;
					return;
				}
			}
			box.AppendText(chunk);
		}

		private void FlushPendingBox(TextBox box)
		{
			if (box == null || box.IsDisposed)
				return;

			string pending = null;
			bool shouldClear = false;
			lock (_pendingLogsLock)
			{
				shouldClear = _pendingClears.Remove(box);
				if (_pendingLogs.TryGetValue(box, out StringBuilder sb) && sb.Length > 0)
				{
					pending = sb.ToString();
					sb.Clear();
				}
			}

			if (shouldClear)
				box.Clear();

			if (!string.IsNullOrEmpty(pending))
			{
				AppendRawOnUiThread(box, pending);
			}
		}

		private void FlushPendingLogs()
		{
			if (IsDisposed || !IsHandleCreated)
				return;

			FlushPendingBox(txtLogDebug);
			FlushPendingBox(txtLogScript);
			FlushPendingBox(txtLogChat);
			FlushPendingBox(txtLogDrops);
		}

		public void ClearDebug()
		{
			lock (_pendingLogsLock)
			{
				if (txtLogDebug != null)
				{
					_pendingClears.Remove(txtLogDebug);
					if (_pendingLogs.TryGetValue(txtLogDebug, out StringBuilder sb))
						sb.Clear();
				}
			}

			if (IsDisposed || !IsHandleCreated || txtLogDebug == null || txtLogDebug.IsDisposed)
				return;

			if (InvokeRequired)
			{
				try { BeginInvoke((Action)(() => { if (!txtLogDebug.IsDisposed) txtLogDebug.Clear(); })); } catch { }
			}
			else
			{
				txtLogDebug.Clear();
			}
		}

		private void AppendToLogBox(TextBox box, string text)
		{
			if (box == null || box.IsDisposed || IsDisposed || string.IsNullOrEmpty(text))
				return;

			BufferPendingLog(box, text);

			// WinForms Control.InvokeRequired returns false before any handle is created,
			// and when hidden we keep entries buffered safely until VisibleChanged flushes them.
			if (!IsHandleCreated || !Visible)
				return;

			ScheduleUiFlush();
		}

		public void AppendDebug(string text, bool ignoreInvoke = true, bool doAnyway = false)
		{
			if (!IsDebugLoggingEnabled && !doAnyway)
				return;

			if (Visible || ignoreInvoke)
				AppendToLogBox(txtLogDebug, text);
		}

		//
		// Append Drops
		//
		public void AppendDrops(string text, bool ignoreInvoke = true)
		{
			if (Visible || ignoreInvoke)
				AppendToLogBox(txtLogDrops, text);
		}

		//
		// Append Chat
		//
		public void AppendChat(string text, bool ignoreInvoke = true)
		{
			if (Visible || ignoreInvoke)
				AppendToLogBox(txtLogChat, text);
		}

		//
		// Append Script
		//
		public void AppendScript(string text, bool ignoreInvoke = true)
		{
			if (Visible || ignoreInvoke)
				AppendToLogBox(txtLogScript, text);
		}

		private void btnClear_Click(object sender, EventArgs e)
		{
			TextBox box = SelectedLog;
			lock (_pendingLogsLock)
			{
				_pendingClears.Remove(box);
				if (_pendingLogs.TryGetValue(box, out StringBuilder sb))
					sb.Clear();
			}
			box.Clear();
		}

		private void btnSave_Click(object sender, EventArgs e)
		{
			TextBox box = SelectedLog;
			FlushPendingBox(box);
			using (SaveFileDialog saveFileDialog = new SaveFileDialog())
			{
				if (saveFileDialog.ShowDialog() == DialogResult.OK)
				{
					File.WriteAllText(saveFileDialog.FileName, box.Text);
				}
			}
		}

		private void btnStart_Click(object sender, EventArgs e)
		{
			try
			{
				IsDebugLoggingEnabled = true;
				if (logRec != null)
				{
					logRec.IsEnabled = true;
					if (!Trace.Listeners.Contains(logRec))
						Trace.Listeners.Add(logRec);
				}
				btnStart.Enabled = false;
				btnStop.Enabled = true;
			}
			catch { }
		}

		private void btnStop_Click(object sender, EventArgs e)
		{
			try
			{
				IsDebugLoggingEnabled = false;
				if (logRec != null)
				{
					logRec.IsEnabled = false;
					if (Trace.Listeners.Contains(logRec))
						Trace.Listeners.Remove(logRec);
				}
				FlushPendingBox(txtLogDebug);
				btnStart.Enabled = true;
				btnStop.Enabled = false;
			}
			catch { }
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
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
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(LogForm));
            this.txtLogDebug = new DarkUI.Controls.DarkTextBox();
            this.btnClear = new DarkUI.Controls.DarkButton();
            this.btnSave = new DarkUI.Controls.DarkButton();
            this.btnStart = new DarkUI.Controls.DarkButton();
            this.btnStop = new DarkUI.Controls.DarkButton();
            this.tabLogs = new ThemedTabControl();
            this.contextMenuStrip1 = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.changeFontToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.changeColorToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.tabLogDebug = new System.Windows.Forms.TabPage();
            this.tabLogScript = new System.Windows.Forms.TabPage();
            this.txtLogScript = new DarkUI.Controls.DarkTextBox();
            this.tabLogChat = new System.Windows.Forms.TabPage();
            this.txtLogChat = new DarkUI.Controls.DarkTextBox();
            this.tabLogDrops = new System.Windows.Forms.TabPage();
            this.txtLogDrops = new DarkUI.Controls.DarkTextBox();
            this.colorDialog1 = new System.Windows.Forms.ColorDialog();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.tabLogs.SuspendLayout();
            this.contextMenuStrip1.SuspendLayout();
            this.tabLogDebug.SuspendLayout();
            this.tabLogScript.SuspendLayout();
            this.tabLogChat.SuspendLayout();
            this.tabLogDrops.SuspendLayout();
            this.tableLayoutPanel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // txtLogDebug
            // 
            this.txtLogDebug.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtLogDebug.Location = new System.Drawing.Point(3, 3);
            this.txtLogDebug.Multiline = true;
            this.txtLogDebug.Name = "txtLogDebug";
            this.txtLogDebug.ReadOnly = true;
            this.txtLogDebug.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtLogDebug.Size = new System.Drawing.Size(426, 211);
            this.txtLogDebug.TabIndex = 0;
            // 
            // btnClear
            // 
            this.btnClear.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.btnClear.Checked = false;
            this.btnClear.Location = new System.Drawing.Point(3, 4);
            this.btnClear.Name = "btnClear";
            this.btnClear.Size = new System.Drawing.Size(104, 23);
            this.btnClear.TabIndex = 1;
            this.btnClear.Text = "Clear";
            this.btnClear.Click += new System.EventHandler(this.btnClear_Click);
            // 
            // btnSave
            // 
            this.btnSave.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.btnSave.Checked = false;
            this.btnSave.Location = new System.Drawing.Point(113, 4);
            this.btnSave.Name = "btnSave";
            this.btnSave.Size = new System.Drawing.Size(104, 23);
            this.btnSave.TabIndex = 2;
            this.btnSave.Text = "Save";
            this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
            // 
            // btnStart
            // 
            this.btnStart.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.btnStart.Checked = false;
            this.btnStart.Location = new System.Drawing.Point(223, 4);
            this.btnStart.Name = "btnStart";
            this.btnStart.Size = new System.Drawing.Size(104, 23);
            this.btnStart.TabIndex = 3;
            this.btnStart.Text = "Start";
            this.btnStart.Click += new System.EventHandler(this.btnStart_Click);
            // 
            // btnStop
            // 
            this.btnStop.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.btnStop.Checked = false;
            this.btnStop.Enabled = false;
            this.btnStop.Location = new System.Drawing.Point(333, 4);
            this.btnStop.Name = "btnStop";
            this.btnStop.Size = new System.Drawing.Size(104, 23);
            this.btnStop.TabIndex = 4;
            this.btnStop.Text = "Stop";
            this.btnStop.Click += new System.EventHandler(this.btnStop_Click);
            // 
            // tabLogs
            // 
            this.tabLogs.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) 
            | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.tabLogs.ContextMenuStrip = this.contextMenuStrip1;
            this.tabLogs.Controls.Add(this.tabLogDebug);
            this.tabLogs.Controls.Add(this.tabLogScript);
            this.tabLogs.Controls.Add(this.tabLogChat);
            this.tabLogs.Location = new System.Drawing.Point(0, 0);
            this.tabLogs.myBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.tabLogs.Name = "tabLogs";
            this.tabLogs.SelectedIndex = 0;
            this.tabLogs.Size = new System.Drawing.Size(440, 249);
            this.tabLogs.TabIndex = 3;
            // 
            // contextMenuStrip1
            // 
            this.contextMenuStrip1.ImageScalingSize = new System.Drawing.Size(24, 24);
            this.contextMenuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.changeFontToolStripMenuItem,
            this.changeColorToolStripMenuItem});
            this.contextMenuStrip1.Name = "contextMenuStrip1";
            this.contextMenuStrip1.Size = new System.Drawing.Size(148, 48);
            // 
            // changeFontToolStripMenuItem
            // 
            this.changeFontToolStripMenuItem.Name = "changeFontToolStripMenuItem";
            this.changeFontToolStripMenuItem.Size = new System.Drawing.Size(147, 22);
            this.changeFontToolStripMenuItem.Text = "Change Font";
            this.changeFontToolStripMenuItem.Click += new System.EventHandler(this.changeFontToolStripMenuItem_Click);
            // 
            // changeColorToolStripMenuItem
            // 
            this.changeColorToolStripMenuItem.Name = "changeColorToolStripMenuItem";
            this.changeColorToolStripMenuItem.Size = new System.Drawing.Size(147, 22);
            this.changeColorToolStripMenuItem.Text = "Change Color";
            this.changeColorToolStripMenuItem.Click += new System.EventHandler(this.changeColorToolStripMenuItem_Click);
            // 
            // tabLogDebug
            // 
            this.tabLogDebug.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.tabLogDebug.Controls.Add(this.txtLogDebug);
            this.tabLogDebug.ForeColor = System.Drawing.Color.Gainsboro;
            this.tabLogDebug.Location = new System.Drawing.Point(4, 28);
            this.tabLogDebug.Name = "tabLogDebug";
            this.tabLogDebug.Padding = new System.Windows.Forms.Padding(3);
            this.tabLogDebug.Size = new System.Drawing.Size(432, 217);
            this.tabLogDebug.TabIndex = 0;
            this.tabLogDebug.Text = "Debug";
            // 
            // tabLogScript
            // 
            this.tabLogScript.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.tabLogScript.Controls.Add(this.txtLogScript);
            this.tabLogScript.ForeColor = System.Drawing.Color.Gainsboro;
            this.tabLogScript.Location = new System.Drawing.Point(4, 28);
            this.tabLogScript.Name = "tabLogScript";
            this.tabLogScript.Padding = new System.Windows.Forms.Padding(3);
            this.tabLogScript.Size = new System.Drawing.Size(432, 211);
            this.tabLogScript.TabIndex = 1;
            this.tabLogScript.Text = "Script";
            // 
            // txtLogScript
            // 
            this.txtLogScript.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtLogScript.Location = new System.Drawing.Point(3, 3);
            this.txtLogScript.Multiline = true;
            this.txtLogScript.Name = "txtLogScript";
            this.txtLogScript.ReadOnly = true;
            this.txtLogScript.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtLogScript.Size = new System.Drawing.Size(426, 205);
            this.txtLogScript.TabIndex = 1;
            // 
            // tabLogChat
            // 
            this.tabLogChat.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(36)))), ((int)(((byte)(36)))), ((int)(((byte)(46)))));
            this.tabLogChat.Controls.Add(this.txtLogChat);
            this.tabLogChat.ForeColor = System.Drawing.Color.Gainsboro;
            this.tabLogChat.Location = new System.Drawing.Point(4, 28);
            this.tabLogChat.Margin = new System.Windows.Forms.Padding(2);
            this.tabLogChat.Name = "tabLogChat";
            this.tabLogChat.Padding = new System.Windows.Forms.Padding(2);
            this.tabLogChat.Size = new System.Drawing.Size(432, 211);
            this.tabLogChat.TabIndex = 3;
            this.tabLogChat.Text = "Chat";
            // 
            // txtLogChat
            // 
            this.txtLogChat.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtLogChat.Location = new System.Drawing.Point(2, 2);
            this.txtLogChat.Margin = new System.Windows.Forms.Padding(2);
            this.txtLogChat.Multiline = true;
            this.txtLogChat.Name = "txtLogChat";
            this.txtLogChat.ReadOnly = true;
            this.txtLogChat.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtLogChat.Size = new System.Drawing.Size(428, 207);
            this.txtLogChat.TabIndex = 2;
            // 
            // tabLogDrops
            // 
            this.tabLogDrops.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(63)))), ((int)(((byte)(65)))));
            this.tabLogDrops.Controls.Add(this.txtLogDrops);
            this.tabLogDrops.ForeColor = System.Drawing.Color.Gainsboro;
            this.tabLogDrops.Location = new System.Drawing.Point(4, 25);
            this.tabLogDrops.Name = "tabLogDrops";
            this.tabLogDrops.Padding = new System.Windows.Forms.Padding(3);
            this.tabLogDrops.Size = new System.Drawing.Size(420, 214);
            this.tabLogDrops.TabIndex = 2;
            this.tabLogDrops.Text = "Drops";
            // 
            // txtLogDrops
            // 
            this.txtLogDrops.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtLogDrops.Location = new System.Drawing.Point(3, 3);
            this.txtLogDrops.Multiline = true;
            this.txtLogDrops.Name = "txtLogDrops";
            this.txtLogDrops.ReadOnly = true;
            this.txtLogDrops.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtLogDrops.Size = new System.Drawing.Size(414, 208);
            this.txtLogDrops.TabIndex = 2;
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
            this.tableLayoutPanel1.Controls.Add(this.btnStart, 2, 0);
            this.tableLayoutPanel1.Controls.Add(this.btnSave, 1, 0);
            this.tableLayoutPanel1.Controls.Add(this.btnStop, 3, 0);
            this.tableLayoutPanel1.Location = new System.Drawing.Point(0, 251);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 1;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(440, 30);
            this.tableLayoutPanel1.TabIndex = 5;
            // 
            // LogForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(440, 284);
            this.ContextMenuStrip = this.contextMenuStrip1;
            this.Controls.Add(this.tableLayoutPanel1);
            this.Controls.Add(this.tabLogs);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "LogForm";
            this.Text = "Debug Log";
            this.TopMost = true;
            this.Load += new System.EventHandler(this.LogForm_Load);
            this.tabLogs.ResumeLayout(false);
            this.contextMenuStrip1.ResumeLayout(false);
            this.tabLogDebug.ResumeLayout(false);
            this.tabLogDebug.PerformLayout();
            this.tabLogScript.ResumeLayout(false);
            this.tabLogScript.PerformLayout();
            this.tabLogChat.ResumeLayout(false);
            this.tabLogChat.PerformLayout();
            this.tabLogDrops.ResumeLayout(false);
            this.tabLogDrops.PerformLayout();
            this.tableLayoutPanel1.ResumeLayout(false);
            this.ResumeLayout(false);

		}

		private void changeColorToolStripMenuItem_Click(object sender, EventArgs e)
		{
			ColorDialog cdlg = new ColorDialog();
			cdlg.ShowDialog();
			this.ForeColor = cdlg.Color;
		}

		private void changeFontToolStripMenuItem_Click(object sender, EventArgs e)
		{
			FontDialog fdlg = new FontDialog();
			fdlg.ShowDialog();
			this.Font = fdlg.Font;
		}
	}
}