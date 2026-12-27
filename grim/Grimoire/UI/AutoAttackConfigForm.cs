using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DarkUI.Controls;
using Grimoire.Game;
using Grimoire.Game.Data;
using Grimoire.Tools;

namespace Grimoire.UI
{
    public class AutoAttackConfigForm : GrimDarkForm
    {
        public static AutoAttackConfigForm Instance { get; } = new AutoAttackConfigForm();

        private DarkTextBox txtClass;
        private DarkButton btnDetect;
        private DarkButton btnEditPreset;
        private DarkComboBox cmbKey;
        private DarkComboBox cmbCondition;
        private DarkNumericUpDown numSafePct;
        private DarkButton btnAdd;
        private ListBox lstRotation;
        private DarkButton btnUp;
        private DarkButton btnDown;
        private DarkButton btnRemove;
        private DarkButton btnClear;
        private DarkCheckBox chkWaitCd;
        private DarkTextBox txtPreview;
        private DarkLabel lblClass;
        private DarkLabel lblPreview;
        private DarkLabel lblStatus;
        private DarkButton btnSave;

        private readonly List<PresetSkillItem> _items = new List<PresetSkillItem>();
        private readonly Dictionary<int, string> _liveSkillNames = new Dictionary<int, string>();
        private string _liveSkillClass = string.Empty;
        private bool _suppressClassChange;
        private bool _layoutInitialized;

        public sealed class PresetSkillItem
        {
            public int GrimIndex { get; set; }
            public Skill.SkillType Type { get; set; }
            public bool IsSafeMp { get; set; }
            public Skill.SafeType SType { get; set; }
            public int SafeValue { get; set; }

            public string ToConfigToken()
            {
                if (Type == Skill.SkillType.Safe)
                {
                    string prefix = IsSafeMp ? "SM" : "SH";
                    string op = SType == Skill.SafeType.GreaterThan ? ">" : "<";
                    return $"{GrimIndex}:{prefix}{op}{SafeValue}";
                }
                return GrimIndex.ToString();
            }

            public Skill ToRuntimeSkill(bool waitCd)
            {
                if (Type == Skill.SkillType.Safe)
                {
                    return new Skill
                    {
                        Type = Skill.SkillType.Safe,
                        SType = SType,
                        SafeValue = SafeValue,
                        IsSafeMp = IsSafeMp,
                        Index = GrimIndex.ToString()
                    };
                }
                return new Skill
                {
                    Type = Skill.SkillType.Normal,
                    Index = GrimIndex.ToString(),
                    waitCd = waitCd
                };
            }

            public string FormatDisplay(int orderNumber, string liveSkillName)
            {
                int key = GrimIndex + 1;
                string keyLabel = !string.IsNullOrWhiteSpace(liveSkillName)
                    ? $"Skill {key} - {liveSkillName}"
                    : $"Skill {key}";

                if (Type == Skill.SkillType.Safe)
                {
                    string stat = IsSafeMp ? "MP" : "HP";
                    string op = SType == Skill.SafeType.GreaterThan ? ">" : "<";
                    return $"{orderNumber}. {keyLabel}   [{stat} {op} {SafeValue}%]";
                }
                return $"{orderNumber}. {keyLabel}";
            }
        }

        private sealed class KeyChoice
        {
            public int GrimIndex { get; }
            public string Display { get; }

            public KeyChoice(int grimIndex, string display)
            {
                GrimIndex = grimIndex;
                Display = display;
            }

            public override string ToString() => Display;
        }

        private AutoAttackConfigForm()
        {
            InitializeControls();
            TopMost = true;
        }

        private void InitializeControls()
        {
            Text = "Auto Attack Config";
            Name = "AutoAttackConfigForm";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            lblClass = new DarkLabel { Text = "Class", AutoSize = true };
            txtClass = new DarkTextBox
            {
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.CustomSource
            };
            btnDetect = new DarkButton { Text = "Detect" };
            btnEditPreset = new DarkButton { Text = "Edit Preset" };

            cmbKey = new DarkComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCondition = new DarkComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCondition.Items.AddRange(new object[] { "Always", "HP <", "HP >", "MP <", "MP >" });
            cmbCondition.SelectedIndex = 0;

            numSafePct = new DarkNumericUpDown
            {
                Minimum = 0,
                Maximum = 100,
                Value = 60,
                Enabled = false
            };

            btnAdd = new DarkButton { Text = "Add" };

            lstRotation = new ListBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                IntegralHeight = false,
                BackColor = Color.FromArgb(24, 24, 30),
                ForeColor = Color.FromArgb(225, 228, 234),
                SelectionMode = SelectionMode.One
            };

            btnUp = new DarkButton { Text = "Up" };
            btnDown = new DarkButton { Text = "Down" };
            btnRemove = new DarkButton { Text = "Remove" };
            btnClear = new DarkButton { Text = "Clear" };

            chkWaitCd = new DarkCheckBox { Text = "Wait Cooldown (wait)", AutoSize = true };
            lblPreview = new DarkLabel { Text = "Config Preview", AutoSize = true };
            txtPreview = new DarkTextBox { ReadOnly = true };
            lblStatus = new DarkLabel { Text = "", AutoSize = false };
            btnSave = new DarkButton { Text = "Save" };

            Controls.AddRange(new Control[]
            {
                lblClass, txtClass, btnDetect, btnEditPreset,
                cmbKey, cmbCondition, numSafePct, btnAdd,
                lstRotation, btnUp, btnDown, btnRemove, btnClear,
                chkWaitCd, lblPreview, txtPreview, lblStatus, btnSave
            });

            txtClass.TextChanged += (s, e) => OnClassTextEdited();
            btnDetect.Click += (s, e) => DetectCurrentClassAndRefresh();
            btnEditPreset.Click += (s, e) => OpenEditPresetDialog();
            cmbCondition.SelectedIndexChanged += (s, e) =>
            {
                numSafePct.Enabled = cmbCondition.SelectedIndex > 0;
            };
            btnAdd.Click += (s, e) => AddSelectedSkill();
            btnUp.Click += (s, e) => MoveSelected(-1);
            btnDown.Click += (s, e) => MoveSelected(1);
            btnRemove.Click += (s, e) => RemoveSelected();
            btnClear.Click += (s, e) => ClearRotation();
            lstRotation.DoubleClick += (s, e) => LoadSelectedToBuilder();
            chkWaitCd.CheckedChanged += (s, e) => UpdatePreview();
            btnSave.Click += (s, e) => SaveCurrentPreset();

            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
        }

        private int _liveSkillFetchSeq;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyResponsiveLayout(setInitialSize: !_layoutInitialized);
            _layoutInitialized = true;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                RefreshOnOpen();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_layoutInitialized)
                ApplyResponsiveLayout(setInitialSize: false);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyResponsiveLayout(setInitialSize: false);
        }

        private int ScalePx(int px, float dpi) => Math.Max(1, (int)Math.Round(px * dpi));

        private bool _arrangingControls;
        private void ApplyResponsiveLayout(bool setInitialSize)
        {
            if (_arrangingControls || IsDisposed || Disposing || WindowState == FormWindowState.Minimized) return;
            _arrangingControls = true;
            SuspendLayout();
            try { ArrangeControls(setInitialSize); }
            finally
            {
                try { ResumeLayout(true); }
                finally { _arrangingControls = false; }
            }
        }

        private void ArrangeControls(bool setInitialSize)
        {
            float dpi = CodexThemeEngine.GetDpiScale(this);
            int pad = ScalePx(12, dpi);
            int gap = ScalePx(6, dpi);
            int rowGap = ScalePx(8, dpi);
            int ctrlH = ScalePx(24, dpi);

            if (setInitialSize)
            {
                int initW = ScalePx(500, dpi);
                int initH = ScalePx(390, dpi);
                Size nonClient = Size - ClientSize;
                MinimumSize = new Size(ScalePx(430, dpi) + nonClient.Width, ScalePx(330, dpi) + nonClient.Height);
                ClientSize = new Size(initW, initH);
            }

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int contentW = Math.Max(200, w - pad * 2);

            int y = pad;

            int detectBtnW = Math.Max(ScalePx(68, dpi), TextRenderer.MeasureText(btnDetect.Text, btnDetect.Font ?? Font).Width + ScalePx(18, dpi));
            int editPresetBtnW = Math.Max(ScalePx(86, dpi), TextRenderer.MeasureText(btnEditPreset.Text, btnEditPreset.Font ?? Font).Width + ScalePx(18, dpi));

            // Row 1: Class label + textbox + Detect + Edit Preset
            lblClass.Location = new Point(pad, y + ScalePx(4, dpi));
            int classLblW = Math.Max(ScalePx(42, dpi), lblClass.PreferredWidth + gap);
            int classBoxX = pad + classLblW;
            int classBoxW = Math.Max(ScalePx(120, dpi), contentW - classLblW - detectBtnW - editPresetBtnW - (gap * 2));
            txtClass.SetBounds(classBoxX, y + ScalePx(1, dpi), classBoxW, ctrlH);
            btnDetect.SetBounds(txtClass.Right + gap, y, detectBtnW, ctrlH);
            btnEditPreset.SetBounds(btnDetect.Right + gap, y, editPresetBtnW, ctrlH);

            y += ctrlH + rowGap;

            // Row 2: Key selector + condition + % + Add
            int condW = ScalePx(76, dpi);
            int pctW = ScalePx(54, dpi);
            int addW = ScalePx(64, dpi);
            int keyW = Math.Max(ScalePx(130, dpi), contentW - condW - pctW - addW - (gap * 3));
            cmbKey.SetBounds(pad, y, keyW, ctrlH);
            cmbCondition.SetBounds(cmbKey.Right + gap, y, condW, ctrlH);
            numSafePct.SetBounds(cmbCondition.Right + gap, y + ScalePx(1, dpi), pctW, ctrlH);
            btnAdd.SetBounds(numSafePct.Right + gap, y, addW, ctrlH);

            y += ctrlH + rowGap;

            // Bottom section (measure upward from bottom)
            int saveRowY = h - pad - ctrlH;
            int saveBtnW = ScalePx(86, dpi);
            btnSave.SetBounds(w - pad - saveBtnW, saveRowY, saveBtnW, ctrlH);
            lblStatus.SetBounds(pad, saveRowY + ScalePx(4, dpi), Math.Max(80, btnSave.Left - pad - gap), ctrlH);

            int previewBoxY = saveRowY - rowGap - ctrlH;
            txtPreview.SetBounds(pad, previewBoxY, contentW, ctrlH);

            int previewLblY = previewBoxY - lblPreview.PreferredHeight - ScalePx(3, dpi);
            lblPreview.Location = new Point(pad, previewLblY);

            int waitY = previewLblY - ScalePx(22, dpi);
            chkWaitCd.Location = new Point(pad, waitY);

            // Middle: Rotation listbox + side action buttons
            int listH = Math.Max(ScalePx(90, dpi), waitY - rowGap - y);
            int sideBtnW = ScalePx(76, dpi);
            int listW = Math.Max(ScalePx(150, dpi), contentW - sideBtnW - gap);
            lstRotation.SetBounds(pad, y, listW, listH);

            int sideX = lstRotation.Right + gap;
            btnUp.SetBounds(sideX, y, sideBtnW, ctrlH);
            btnDown.SetBounds(sideX, btnUp.Bottom + gap, sideBtnW, ctrlH);
            btnRemove.SetBounds(sideX, btnDown.Bottom + gap, sideBtnW, ctrlH);
            btnClear.SetBounds(sideX, btnRemove.Bottom + gap, sideBtnW, ctrlH);
        }

        public void RefreshOnOpen()
        {
            bool isLoggedIn = Player.IsLoggedIn;
            RefreshClassAutoComplete();
            PopulateKeyChoices(isLoggedIn);
            RefreshRotationList(-1, isLoggedIn);
            UpdatePreview();
            if (string.IsNullOrWhiteSpace(txtClass.Text))
            {
                SetStatus("Type a class name or click Detect.", isError: false);
            }
        }

        private void RefreshClassAutoComplete()
        {
            var classes = ClientConfig.GetSkillPresetClasses();
            var ac = new AutoCompleteStringCollection();
            ac.AddRange(classes.ToArray());
            txtClass.AutoCompleteCustomSource = ac;
        }

        private void DetectCurrentClassAndRefresh()
        {
            if (!Player.IsLoggedIn || string.IsNullOrWhiteSpace(Player.EquippedClass))
            {
                SetStatus("Log in first to detect equipped class.", isError: true);
                return;
            }

            string equipped = Player.EquippedClass.Trim();
            _suppressClassChange = true;
            try
            {
                txtClass.Text = equipped;
            }
            finally
            {
                _suppressClassChange = false;
            }

            LoadPresetForClass(equipped);
            RefreshLiveSkillNamesAsync(equipped);
            SetStatus($"Detected: {equipped}", isError: false);
        }

        private void OnClassTextEdited()
        {
            if (_suppressClassChange)
                return;

            string typed = txtClass.Text?.Trim();
            if (!string.IsNullOrEmpty(typed))
            {
                string raw = ClientConfig.GetValue($"{ClientConfig.C_SKILL_PRESET_PREFIX}{typed.ToUpperInvariant()}");
                if (raw != null)
                {
                    LoadPresetForClass(typed);
                }
                else
                {
                    UpdatePreview();
                }
            }
            else
            {
                UpdatePreview();
            }

            PopulateKeyChoices();
            RefreshRotationList();
        }

        private void LoadPresetForClass(string className)
        {
            _items.Clear();
            chkWaitCd.Checked = false;

            string trimmed = className?.Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                string raw = ClientConfig.GetValue($"{ClientConfig.C_SKILL_PRESET_PREFIX}{trimmed.ToUpperInvariant()}");
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    ParsePreset(raw, out List<PresetSkillItem> parsed, out bool waitCd);
                    _items.AddRange(parsed);
                    chkWaitCd.Checked = waitCd;
                    SetStatus($"Loaded preset for {trimmed.ToUpperInvariant()}", isError: false);
                }
                else
                {
                    SetStatus($"No saved preset for {trimmed.ToUpperInvariant()} (using default 1-4).", isError: false);
                }
            }

            PopulateKeyChoices();
            RefreshRotationList();
            UpdatePreview();
        }

        private void RefreshLiveSkillNamesAsync(string targetClass)
        {
            int seq = System.Threading.Interlocked.Increment(ref _liveSkillFetchSeq);
            bool isLoggedIn = Player.IsLoggedIn;
            if (!isLoggedIn || string.IsNullOrWhiteSpace(targetClass))
            {
                _liveSkillClass = string.Empty;
                _liveSkillNames.Clear();
                PopulateKeyChoices(isLoggedIn);
                RefreshRotationList(-1, isLoggedIn);
                return;
            }

            string capturedClass = targetClass.Trim();
            string capturedUser = Player.Username ?? string.Empty;
            Task.Run(() =>
            {
                if (System.Threading.Volatile.Read(ref _liveSkillFetchSeq) != seq)
                    return;

                var fetched = new Dictionary<int, string>();
                for (int idx = 1; idx <= 5; idx++)
                {
                    if (System.Threading.Volatile.Read(ref _liveSkillFetchSeq) != seq)
                        return;
                    try
                    {
                        string name = Skill.GetSkillName(idx.ToString());
                        if (!string.IsNullOrWhiteSpace(name) && !name.Equals("null", StringComparison.OrdinalIgnoreCase))
                            fetched[idx] = name.Trim();
                    }
                    catch { }
                }

                if (IsDisposed || !IsHandleCreated || System.Threading.Volatile.Read(ref _liveSkillFetchSeq) != seq)
                    return;

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || System.Threading.Volatile.Read(ref _liveSkillFetchSeq) != seq)
                            return;
                        bool stillLoggedIn = Player.IsLoggedIn;
                        if (!stillLoggedIn)
                            return;
                        if (!string.IsNullOrEmpty(capturedUser) &&
                            !string.Equals(Player.Username ?? string.Empty, capturedUser, StringComparison.OrdinalIgnoreCase))
                            return;

                        string currentTxt = txtClass?.Text?.Trim();
                        if (!string.IsNullOrEmpty(currentTxt) &&
                            !string.Equals(currentTxt, capturedClass, StringComparison.OrdinalIgnoreCase))
                            return;

                        _liveSkillClass = capturedClass;
                        _liveSkillNames.Clear();
                        foreach (var kv in fetched)
                            _liveSkillNames[kv.Key] = kv.Value;
                        PopulateKeyChoices(stillLoggedIn);
                        RefreshRotationList(-1, stillLoggedIn);
                    }));
                }
                catch { }
            });
        }

        private bool ShouldShowLiveSkillNames(bool? isLoggedInOverride = null)
        {
            if (string.IsNullOrWhiteSpace(_liveSkillClass) || _liveSkillNames.Count == 0)
                return false;

            bool isLoggedIn = isLoggedInOverride ?? Player.IsLoggedIn;
            if (!isLoggedIn)
                return false;

            string selectedClass = txtClass?.Text?.Trim();
            return !string.IsNullOrWhiteSpace(selectedClass) &&
                   string.Equals(selectedClass, _liveSkillClass, StringComparison.OrdinalIgnoreCase);
        }

        private void PopulateKeyChoices(bool? isLoggedInOverride = null)
        {
            int prevIdx = cmbKey.SelectedIndex;
            cmbKey.Items.Clear();

            bool showLive = ShouldShowLiveSkillNames(isLoggedInOverride);
            for (int grimIdx = 1; grimIdx <= 5; grimIdx++)
            {
                int keyboardKey = grimIdx + 1;
                string label = showLive && _liveSkillNames.TryGetValue(grimIdx, out string skillName) && !string.IsNullOrWhiteSpace(skillName)
                    ? $"Skill {keyboardKey} - {skillName}"
                    : $"Skill {keyboardKey}";
                cmbKey.Items.Add(new KeyChoice(grimIdx, label));
            }

            cmbKey.SelectedIndex = prevIdx >= 0 && prevIdx < cmbKey.Items.Count ? prevIdx : 0;
        }

        private void AddSelectedSkill()
        {
            var choice = cmbKey.SelectedItem as KeyChoice;
            if (choice == null)
                return;

            var entry = new PresetSkillItem
            {
                GrimIndex = choice.GrimIndex
            };

            switch (cmbCondition.SelectedIndex)
            {
                case 1: // HP <
                    entry.Type = Skill.SkillType.Safe;
                    entry.IsSafeMp = false;
                    entry.SType = Skill.SafeType.LowerThan;
                    entry.SafeValue = (int)numSafePct.Value;
                    break;
                case 2: // HP >
                    entry.Type = Skill.SkillType.Safe;
                    entry.IsSafeMp = false;
                    entry.SType = Skill.SafeType.GreaterThan;
                    entry.SafeValue = (int)numSafePct.Value;
                    break;
                case 3: // MP <
                    entry.Type = Skill.SkillType.Safe;
                    entry.IsSafeMp = true;
                    entry.SType = Skill.SafeType.LowerThan;
                    entry.SafeValue = (int)numSafePct.Value;
                    break;
                case 4: // MP >
                    entry.Type = Skill.SkillType.Safe;
                    entry.IsSafeMp = true;
                    entry.SType = Skill.SafeType.GreaterThan;
                    entry.SafeValue = (int)numSafePct.Value;
                    break;
                default:
                    entry.Type = Skill.SkillType.Normal;
                    break;
            }

            _items.Add(entry);
            RefreshRotationList(_items.Count - 1);
            UpdatePreview();
        }

        private void MoveSelected(int delta)
        {
            int idx = lstRotation.SelectedIndex;
            int target = idx + delta;
            if (idx < 0 || target < 0 || target >= _items.Count)
                return;

            PresetSkillItem item = _items[idx];
            _items.RemoveAt(idx);
            _items.Insert(target, item);
            RefreshRotationList(target);
            UpdatePreview();
        }

        private void RemoveSelected()
        {
            int idx = lstRotation.SelectedIndex;
            if (idx < 0 || idx >= _items.Count)
                return;

            _items.RemoveAt(idx);
            int nextIdx = Math.Min(idx, _items.Count - 1);
            RefreshRotationList(nextIdx);
            UpdatePreview();
        }

        private void ClearRotation()
        {
            _items.Clear();
            RefreshRotationList(-1);
            UpdatePreview();
        }

        private void LoadSelectedToBuilder()
        {
            int idx = lstRotation.SelectedIndex;
            if (idx < 0 || idx >= _items.Count)
                return;

            PresetSkillItem item = _items[idx];
            for (int i = 0; i < cmbKey.Items.Count; i++)
            {
                if (cmbKey.Items[i] is KeyChoice kc && kc.GrimIndex == item.GrimIndex)
                {
                    cmbKey.SelectedIndex = i;
                    break;
                }
            }

            if (item.Type == Skill.SkillType.Safe)
            {
                if (!item.IsSafeMp && item.SType == Skill.SafeType.LowerThan)
                    cmbCondition.SelectedIndex = 1;
                else if (!item.IsSafeMp && item.SType == Skill.SafeType.GreaterThan)
                    cmbCondition.SelectedIndex = 2;
                else if (item.IsSafeMp && item.SType == Skill.SafeType.LowerThan)
                    cmbCondition.SelectedIndex = 3;
                else
                    cmbCondition.SelectedIndex = 4;

                numSafePct.Value = Math.Max(0, Math.Min(100, item.SafeValue));
            }
            else
            {
                cmbCondition.SelectedIndex = 0;
            }
        }

        private void RefreshRotationList(int selectIndex = -1, bool? isLoggedInOverride = null)
        {
            bool showLive = ShouldShowLiveSkillNames(isLoggedInOverride);
            lstRotation.BeginUpdate();
            try
            {
                lstRotation.Items.Clear();
                for (int i = 0; i < _items.Count; i++)
                {
                    PresetSkillItem item = _items[i];
                    string skillName = null;
                    if (showLive)
                        _liveSkillNames.TryGetValue(item.GrimIndex, out skillName);

                    lstRotation.Items.Add(item.FormatDisplay(i + 1, skillName));
                }

                if (selectIndex >= 0 && selectIndex < lstRotation.Items.Count)
                    lstRotation.SelectedIndex = selectIndex;
            }
            finally
            {
                lstRotation.EndUpdate();
            }
        }

        private void UpdatePreview()
        {
            string cls = txtClass.Text?.Trim().ToUpperInvariant() ?? string.Empty;
            string serialized = SerializePreset(_items, chkWaitCd.Checked);
            txtPreview.Text = string.IsNullOrEmpty(cls)
                ? serialized
                : $"{ClientConfig.C_SKILL_PRESET_PREFIX}{cls}={serialized}";
        }

        private void SaveCurrentPreset()
        {
            string cls = txtClass.Text?.Trim();
            if (string.IsNullOrWhiteSpace(cls))
            {
                SetStatus("Please enter or detect a class name.", isError: true);
                return;
            }

            if (_items.Count == 0)
            {
                SetStatus("Add at least 1 skill (or remove via Edit Preset).", isError: true);
                return;
            }

            string key = $"{ClientConfig.C_SKILL_PRESET_PREFIX}{cls.ToUpperInvariant()}";
            string serialized = SerializePreset(_items, chkWaitCd.Checked);
            ClientConfig.SetValue(key, serialized);
            RefreshClassAutoComplete();
            Root.Instance?.NotifySkillPresetChanged();

            SetStatus($"Saved preset for {cls.ToUpperInvariant()}!", isError: false);
        }

        private void OpenEditPresetDialog()
        {
            using (var dlg = new PresetManagerDialog())
            {
                DialogResult res = dlg.ShowDialog(this);
                RefreshClassAutoComplete();
                Root.Instance?.NotifySkillPresetChanged();

                if (res == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedClass))
                {
                    string selected = dlg.SelectedClass.Trim();
                    _suppressClassChange = true;
                    try
                    {
                        txtClass.Text = selected;
                    }
                    finally
                    {
                        _suppressClassChange = false;
                    }

                    LoadPresetForClass(selected);
                    if (Player.IsLoggedIn && string.Equals(selected, Player.EquippedClass?.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        RefreshLiveSkillNamesAsync(selected);
                    }
                }
                else
                {
                    string cur = txtClass.Text?.Trim();
                    if (!string.IsNullOrWhiteSpace(cur))
                    {
                        string existing = ClientConfig.GetValue($"{ClientConfig.C_SKILL_PRESET_PREFIX}{cur.ToUpperInvariant()}");
                        if (existing == null && _items.Count > 0)
                        {
                            LoadPresetForClass(cur);
                        }
                    }
                }
            }
        }

        private sealed class PresetManagerDialog : GrimDarkForm
        {
            private readonly ListBox _lstPresets;
            private readonly DarkButton _btnEdit;
            private readonly DarkButton _btnRemove;
            private readonly DarkButton _btnClose;
            private readonly List<string> _classNames = new List<string>();

            public string SelectedClass { get; private set; }

            public PresetManagerDialog()
            {
                Text = "Saved Class Presets";
                Name = "PresetManagerDialog";
                AutoScaleMode = AutoScaleMode.None;
                FormBorderStyle = FormBorderStyle.Sizable;
                MaximizeBox = false;
                MinimizeBox = false;
                ShowInTaskbar = false;
                TopMost = true;
                StartPosition = FormStartPosition.CenterParent;

                _lstPresets = new ListBox
                {
                    BorderStyle = BorderStyle.FixedSingle,
                    IntegralHeight = false,
                    BackColor = Color.FromArgb(24, 24, 30),
                    ForeColor = Color.FromArgb(225, 228, 234),
                    SelectionMode = SelectionMode.One
                };

                _btnEdit = new DarkButton { Text = "Edit" };
                _btnRemove = new DarkButton { Text = "Remove" };
                _btnClose = new DarkButton { Text = "Close" };

                Controls.AddRange(new Control[] { _lstPresets, _btnEdit, _btnRemove, _btnClose });

                _btnEdit.Click += (s, e) => ConfirmEdit();
                _lstPresets.DoubleClick += (s, e) => ConfirmEdit();
                _btnRemove.Click += (s, e) => RemoveSelectedPreset();
                _btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
                _lstPresets.SelectedIndexChanged += (s, e) => UpdateButtons();
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                float dpi = CodexThemeEngine.GetDpiScale(this);
                Size nonClient = Size - ClientSize;
                int minW = Math.Max(1, (int)Math.Round(340 * dpi));
                int minH = Math.Max(1, (int)Math.Round(240 * dpi));
                MinimumSize = new Size(minW + nonClient.Width, minH + nonClient.Height);
                ClientSize = new Size(Math.Max(1, (int)Math.Round(420 * dpi)), Math.Max(1, (int)Math.Round(300 * dpi)));
                LayoutDialog();
                LoadPresets();
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                LayoutDialog();
            }

            private void LayoutDialog()
            {
                if (_lstPresets == null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
                    return;

                float dpi = CodexThemeEngine.GetDpiScale(this);
                int pad = Math.Max(1, (int)Math.Round(12 * dpi));
                int gap = Math.Max(1, (int)Math.Round(8 * dpi));
                int btnH = Math.Max(1, (int)Math.Round(25 * dpi));
                int btnW = Math.Max(1, (int)Math.Round(78 * dpi));

                int btnY = ClientSize.Height - pad - btnH;
                _btnClose.SetBounds(ClientSize.Width - pad - btnW, btnY, btnW, btnH);
                _btnEdit.SetBounds(_btnClose.Left - gap - btnW, btnY, btnW, btnH);
                _btnRemove.SetBounds(pad, btnY, btnW, btnH);

                int listH = Math.Max(60, btnY - gap - pad);
                _lstPresets.SetBounds(pad, pad, Math.Max(100, ClientSize.Width - pad * 2), listH);
            }

            private void LoadPresets(int selectIdx = 0)
            {
                _classNames.Clear();
                _lstPresets.Items.Clear();

                List<string> classes = ClientConfig.GetSkillPresetClasses();
                foreach (string cls in classes)
                {
                    string raw = ClientConfig.GetValue($"{ClientConfig.C_SKILL_PRESET_PREFIX}{cls.ToUpperInvariant()}") ?? string.Empty;
                    _classNames.Add(cls);
                    _lstPresets.Items.Add($"{cls}   —   {raw}");
                }

                if (_lstPresets.Items.Count > 0)
                    _lstPresets.SelectedIndex = Math.Max(0, Math.Min(selectIdx, _lstPresets.Items.Count - 1));

                UpdateButtons();
            }

            private void UpdateButtons()
            {
                bool hasSel = _lstPresets.SelectedIndex >= 0 && _lstPresets.SelectedIndex < _classNames.Count;
                _btnEdit.Enabled = hasSel;
                _btnRemove.Enabled = hasSel;
            }

            private void ConfirmEdit()
            {
                int idx = _lstPresets.SelectedIndex;
                if (idx < 0 || idx >= _classNames.Count)
                    return;

                SelectedClass = _classNames[idx];
                DialogResult = DialogResult.OK;
                Close();
            }

            private void RemoveSelectedPreset()
            {
                int idx = _lstPresets.SelectedIndex;
                if (idx < 0 || idx >= _classNames.Count)
                    return;

                string cls = _classNames[idx];
                string key = $"{ClientConfig.C_SKILL_PRESET_PREFIX}{cls.ToUpperInvariant()}";
                ClientConfig.RemoveValue(key);
                LoadPresets(idx);
            }
        }

        private void SetStatus(string msg, bool isError)
        {
            lblStatus.ForeColor = isError
                ? Color.FromArgb(240, 110, 110)
                : Color.FromArgb(145, 210, 165);
            lblStatus.Text = msg;
        }

        public static void ParsePreset(string rawPreset, out List<PresetSkillItem> items, out bool waitCd)
        {
            items = new List<PresetSkillItem>();
            waitCd = false;

            if (string.IsNullOrWhiteSpace(rawPreset))
                return;

            string cleaned = rawPreset;
            if (cleaned.IndexOf("wait", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                waitCd = true;
                cleaned = System.Text.RegularExpressions.Regex.Replace(
                    cleaned, "wait", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }

            string[] tokens = cleaned.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                if (string.IsNullOrEmpty(token))
                    continue;

                int colonIdx = token.IndexOf(':');
                if (colonIdx > 0)
                {
                    string idxPart = token.Substring(0, colonIdx).Trim();
                    string condPart = token.Substring(colonIdx + 1).Trim().ToUpperInvariant();
                    if (!int.TryParse(idxPart, out int grimIdx) || grimIdx < 1 || grimIdx > 5)
                        continue;

                    if (condPart.Length >= 4 &&
                        (condPart.StartsWith("SH") || condPart.StartsWith("SM")) &&
                        (condPart[2] == '>' || condPart[2] == '<') &&
                        int.TryParse(condPart.Substring(3), out int pct))
                    {
                        items.Add(new PresetSkillItem
                        {
                            GrimIndex = grimIdx,
                            Type = Skill.SkillType.Safe,
                            IsSafeMp = condPart.StartsWith("SM"),
                            SType = condPart[2] == '>' ? Skill.SafeType.GreaterThan : Skill.SafeType.LowerThan,
                            SafeValue = Math.Max(0, Math.Min(100, pct))
                        });
                    }
                }
                else if (int.TryParse(token, out int grimIdx) && grimIdx >= 1 && grimIdx <= 5)
                {
                    items.Add(new PresetSkillItem
                    {
                        GrimIndex = grimIdx,
                        Type = Skill.SkillType.Normal
                    });
                }
            }
        }

        public static string SerializePreset(IEnumerable<PresetSkillItem> items, bool waitCd)
        {
            if (items == null)
                return string.Empty;

            var tokens = items.Select(i => i.ToConfigToken()).ToList();
            if (tokens.Count == 0)
                return string.Empty;

            string joined = string.Join(";", tokens);
            return waitCd ? joined + "wait" : joined;
        }
    }
}
