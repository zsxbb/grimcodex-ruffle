using DarkUI.Controls;
using Grimoire.Botting;
using Grimoire.Botting.Commands;
using Grimoire.Botting.Commands.Combat;
using Grimoire.Botting.Commands.Item;
using Grimoire.Botting.Commands.Map;
using Grimoire.Botting.Commands.Misc;
using Grimoire.Botting.Commands.Quest;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Grimoire.UI
{
    public partial class BotManager
    {
        private sealed class EditPreviewPanel : Panel
        {
            public EditPreviewPanel()
            {
                this.DoubleBuffered = true;
                this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }
        }

        private TabPage tabEdit;
        private ToolTip editToolTip;

        // Styled Text & Color controls
        private DarkGroupBox grpEditTextColor;
        private DarkTextBox txtEditText;
        private Panel pnlEditColorSwatch;
        private DarkButton btnEditPickColor;
        private DarkCheckBox chkEditRainbow;
        private DarkCheckBox chkEditAlignLeft;
        private DarkNumericUpDown numEditAlpha;
        private DarkTextBox txtEditHex;
        private EditPreviewPanel pnlEditPreview;
        private DarkButton btnEditAddText;
        private DarkButton btnEditUpdateText;
        private DarkButton btnEditDivSection;
        private DarkButton btnEditDivLine;
        private DarkButton btnEditDivBlank;
        private Label lblEditTextHint;

        // Appearance controls
        private DarkGroupBox grpEditAppearance;
        private DarkButton btnEditCmdColors;
        private DarkButton btnEditFont;
        private DarkCheckBox chkEditColorful;

        // Find & Replace controls
        private DarkGroupBox grpEditFindReplace;
        private DarkTextBox txtEditFind;
        private DarkTextBox txtEditReplace;
        private DarkCheckBox chkEditMatchCase;
        private DarkCheckBox chkEditSelectedOnly;
        private DarkButton btnEditFindNext;
        private DarkButton btnEditReplaceAll;
        private Label lblEditFindStatus;

        // Batch Tools controls
        private DarkGroupBox grpEditBatch;
        private DarkTextBox txtEditRoom;
        private DarkButton btnEditSetRooms;
        private DarkNumericUpDown numEditDelay;
        private DarkButton btnEditSetDelays;
        private DarkTextBox txtEditOldLabel;
        private DarkTextBox txtEditNewLabel;
        private DarkButton btnEditRenameLabel;
        private DarkButton btnEditSyncDrops;
        private DarkButton btnEditValidate;

        // Command Actions controls
        private DarkGroupBox grpEditActions;
        private DarkButton btnEditUndo;
        private DarkButton btnEditRedo;
        private DarkButton btnEditDuplicate;
        private DarkButton btnEditToggleDisable;
        private DarkButton btnEditFriendly;
        private DarkButton btnEditRawJson;
        private DarkButton btnEditMoveTop;
        private DarkButton btnEditMoveEnd;
        private DarkNumericUpDown numEditMoveIdx;
        private DarkButton btnEditMoveIdx;
        private DarkButton btnEditCopyJson;
        private DarkButton btnEditPasteJson;
        private DarkButton btnEditCopyText;
        private DarkCheckBox chkEditMultiSelect;

        // Edit tab state
        private Color _editSelectedColor = Color.FromArgb(255, 209, 102);
        private bool _updatingEditHex = false;
        private bool _syncingEditChecks = false;
        private int _editFindLastIndex = -1;

        // Undo / Redo history for lstCommands
        private const int MaxUndoHistory = 40;
        private readonly List<string> _cmdUndoStack = new List<string>();
        private readonly List<string> _cmdRedoStack = new List<string>();
        private bool _suppressUndoSnapshot = false;

        private static readonly Tuple<string, Color>[] QuickColorPresets = new[]
        {
            new Tuple<string, Color>("White", Color.FromArgb(240, 240, 245)),
            new Tuple<string, Color>("Gold (Header)", Color.FromArgb(255, 209, 102)),
            new Tuple<string, Color>("Red (Warning)", Color.FromArgb(255, 92, 114)),
            new Tuple<string, Color>("Green (Step)", Color.FromArgb(76, 224, 138)),
            new Tuple<string, Color>("Cyan (Info)", Color.FromArgb(56, 189, 248)),
            new Tuple<string, Color>("Pink (Accent)", Color.FromArgb(244, 114, 182)),
            new Tuple<string, Color>("Purple (Note)", Color.FromArgb(192, 132, 252))
        };

        private void InitializeEditTab()
        {
            editToolTip = new ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 400,
                ReshowDelay = 150
            };

            tabEdit = new TabPage
            {
                BackColor = Color.FromArgb(36, 36, 46),
                ForeColor = Color.Gainsboro,
                Location = new Point(4, 26),
                Margin = new Padding(0),
                Name = "tabEdit",
                Padding = new Padding(3),
                Size = new Size(544, 298),
                TabIndex = 11,
                Text = "Edit"
            };

            BuildStyledTextGroup();
            BuildAppearanceGroup();
            BuildFindReplaceGroup();
            BuildBatchToolsGroup();
            BuildActionsGroup();

            tabEdit.Controls.Add(grpEditTextColor);
            tabEdit.Controls.Add(grpEditAppearance);
            tabEdit.Controls.Add(grpEditFindReplace);
            tabEdit.Controls.Add(grpEditBatch);
            tabEdit.Controls.Add(grpEditActions);

            mainTabControl.Padding = new Point(5, 2);
            mainTabControl.Controls.Add(tabEdit);

            // Sync events with existing BotManager controls
            lstCommands.SelectedIndexChanged += LstCommands_EditTabSelectionChanged;
            if (colorfulCommands != null)
            {
                chkEditColorful.Checked = colorfulCommands.Checked;
                colorfulCommands.CheckedChanged += (s, e) =>
                {
                    if (_syncingEditChecks) return;
                    _syncingEditChecks = true;
                    try { chkEditColorful.Checked = colorfulCommands.Checked; }
                    finally { _syncingEditChecks = false; }
                };
            }

            SyncEditMultiSelectCheckbox();
            UpdateUndoRedoButtons();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
        private const int TCM_SETMINTABWIDTH = 0x1331;

        private void ApplyEditTabCueBanners()
        {
            ApplyCompactTabStripWidth();
            SetCueBanner(txtEditText, "Text / section label...");
            SetCueBanner(txtEditFind, "Find text...");
            SetCueBanner(txtEditReplace, "Replace with...");
            SetCueBanner(txtEditRoom, "1e99 (empty=pub)");
            SetCueBanner(txtEditOldLabel, "Old label");
            SetCueBanner(txtEditNewLabel, "New label");
        }

        private void ApplyCompactTabStripWidth()
        {
            if (mainTabControl == null) return;
            Action apply = () =>
            {
                try
                {
                    if (mainTabControl.IsHandleCreated)
                    {
                        float scale = CodexThemeEngine.GetDpiScale(this);
                        int minTabWidth = (int)Math.Round(38 * scale);
                        SendMessage(mainTabControl.Handle, TCM_SETMINTABWIDTH, IntPtr.Zero, (IntPtr)minTabWidth);
                        mainTabControl.Invalidate();
                    }
                }
                catch { }
            };
            mainTabControl.HandleCreated += (s, e) => apply();
            apply();
        }

        private void SetCueBanner(TextBox tb, string placeholder)
        {
            if (tb == null) return;
            Action apply = () =>
            {
                try
                {
                    if (tb.IsHandleCreated)
                        SendMessage(tb.Handle, EM_SETCUEBANNER, 1, placeholder);
                }
                catch { }
            };
            tb.HandleCreated += (s, e) => apply();
            apply();
        }

        private void BuildStyledTextGroup()
        {
            grpEditTextColor = new DarkGroupBox
            {
                Location = new Point(6, 6),
                Name = "grpEditTextColor",
                Size = new Size(186, 222),
                TabStop = false,
                Text = "Styled Text & Color"
            };

            txtEditText = new DarkTextBox
            {
                Location = new Point(8, 19),
                Name = "txtEditText",
                Size = new Size(170, 20),
                Text = ""
            };
            txtEditText.TextChanged += (s, e) => pnlEditPreview.Invalidate();
            txtEditText.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddStyledTextCommand((ModifierKeys & Keys.Control) == Keys.Control);
                }
            };

            pnlEditColorSwatch = new Panel
            {
                BackColor = _editSelectedColor,
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand,
                Location = new Point(8, 44),
                Name = "pnlEditColorSwatch",
                Size = new Size(22, 20)
            };
            pnlEditColorSwatch.Click += (s, e) => OpenEditColorPicker();
            editToolTip.SetToolTip(pnlEditColorSwatch, "Click to pick a custom color");

            btnEditPickColor = new DarkButton
            {
                Checked = false,
                Location = new Point(33, 43),
                Name = "btnEditPickColor",
                Size = new Size(46, 22),
                Text = "Color"
            };
            btnEditPickColor.Click += (s, e) => OpenEditColorPicker();

            chkEditRainbow = new DarkCheckBox
            {
                AutoSize = true,
                Location = new Point(84, 46),
                Name = "chkEditRainbow",
                Text = "RGB"
            };
            chkEditRainbow.CheckedChanged += (s, e) => pnlEditPreview.Invalidate();
            editToolTip.SetToolTip(chkEditRainbow, "Rainbow gradient text ([RGB])");

            chkEditAlignLeft = new DarkCheckBox
            {
                AutoSize = true,
                Location = new Point(132, 46),
                Name = "chkEditAlignLeft",
                Text = "Left"
            };
            chkEditAlignLeft.CheckedChanged += (s, e) => pnlEditPreview.Invalidate();
            editToolTip.SetToolTip(chkEditAlignLeft, "Align text to left instead of center");

            // 7 Quick color preset chips
            for (int i = 0; i < QuickColorPresets.Length; i++)
            {
                Tuple<string, Color> preset = QuickColorPresets[i];
                Color chipColor = preset.Item2;
                Panel chip = new Panel
                {
                    BackColor = chipColor,
                    BorderStyle = BorderStyle.FixedSingle,
                    Cursor = Cursors.Hand,
                    Location = new Point(8 + i * 25, 69),
                    Name = "pnlEditSwatch" + i,
                    Size = new Size(20, 15),
                    Tag = "NoSkin"
                };
                chip.Click += (s, e) =>
                {
                    chkEditRainbow.Checked = false;
                    SetEditSelectedColor(chipColor);
                };
                editToolTip.SetToolTip(chip, preset.Item1);
                grpEditTextColor.Controls.Add(chip);
            }

            Label lblAlpha = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 208),
                Location = new Point(7, 92),
                Name = "lblEditAlpha",
                Text = "Alpha"
            };

            numEditAlpha = new DarkNumericUpDown
            {
                Location = new Point(40, 89),
                Maximum = new decimal(255),
                Minimum = new decimal(1),
                Name = "numEditAlpha",
                Size = new Size(51, 20),
                Value = new decimal(255)
            };
            numEditAlpha.ValueChanged += (s, e) => pnlEditPreview.Invalidate();

            Label lblHex = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 208),
                Location = new Point(95, 92),
                Name = "lblEditHex",
                Text = "Hex"
            };

            txtEditHex = new DarkTextBox
            {
                Location = new Point(120, 89),
                MaxLength = 7,
                Name = "txtEditHex",
                Size = new Size(58, 20),
                Text = ColorToHex(_editSelectedColor)
            };
            txtEditHex.TextChanged += TxtEditHex_TextChanged;

            pnlEditPreview = new EditPreviewPanel
            {
                BackColor = UISkinManager.PermanentDarkBackground,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(8, 113),
                Name = "pnlEditPreview",
                Size = new Size(170, 24)
            };
            pnlEditPreview.Paint += PnlEditPreview_Paint;

            btnEditAddText = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 142),
                Name = "btnEditAddText",
                Size = new Size(83, 22),
                Text = "Add Text"
            };
            btnEditAddText.Click += (s, e) => AddStyledTextCommand((ModifierKeys & Keys.Control) == Keys.Control);
            editToolTip.SetToolTip(btnEditAddText, "Add styled text (Ctrl+Click to insert above selected)");

            btnEditUpdateText = new DarkButton
            {
                Checked = false,
                Location = new Point(95, 142),
                Name = "btnEditUpdateText",
                Size = new Size(83, 22),
                Text = "Update Sel"
            };
            btnEditUpdateText.Click += (s, e) => UpdateSelectedStyledText();
            editToolTip.SetToolTip(btnEditUpdateText, "Update the currently selected text/blank command");

            btnEditDivSection = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 169),
                Name = "btnEditDivSection",
                Size = new Size(62, 21),
                Text = "= Section"
            };
            btnEditDivSection.Click += (s, e) => AddDividerPreset("section", (ModifierKeys & Keys.Control) == Keys.Control);
            editToolTip.SetToolTip(btnEditDivSection, "Insert section header (uses text box if filled; Ctrl+Click to insert)");

            btnEditDivLine = new DarkButton
            {
                Checked = false,
                Location = new Point(73, 169),
                Name = "btnEditDivLine",
                Size = new Size(54, 21),
                Text = "- Step"
            };
            btnEditDivLine.Click += (s, e) => AddDividerPreset("line", (ModifierKeys & Keys.Control) == Keys.Control);
            editToolTip.SetToolTip(btnEditDivLine, "Insert step divider line (Ctrl+Click to insert)");

            btnEditDivBlank = new DarkButton
            {
                Checked = false,
                Location = new Point(130, 169),
                Name = "btnEditDivBlank",
                Size = new Size(48, 21),
                Text = "Blank"
            };
            btnEditDivBlank.Click += (s, e) => AddDividerPreset("blank", (ModifierKeys & Keys.Control) == Keys.Control);
            editToolTip.SetToolTip(btnEditDivBlank, "Insert empty spacer line (Ctrl+Click to insert)");

            lblEditTextHint = new Label
            {
                AutoEllipsis = true,
                ForeColor = Color.FromArgb(155, 155, 165),
                Location = new Point(8, 196),
                Name = "lblEditTextHint",
                Size = new Size(170, 18),
                Text = "Ctrl+Click adds above selected"
            };

            grpEditTextColor.Controls.Add(txtEditText);
            grpEditTextColor.Controls.Add(pnlEditColorSwatch);
            grpEditTextColor.Controls.Add(btnEditPickColor);
            grpEditTextColor.Controls.Add(chkEditRainbow);
            grpEditTextColor.Controls.Add(chkEditAlignLeft);
            grpEditTextColor.Controls.Add(lblAlpha);
            grpEditTextColor.Controls.Add(numEditAlpha);
            grpEditTextColor.Controls.Add(lblHex);
            grpEditTextColor.Controls.Add(txtEditHex);
            grpEditTextColor.Controls.Add(pnlEditPreview);
            grpEditTextColor.Controls.Add(btnEditAddText);
            grpEditTextColor.Controls.Add(btnEditUpdateText);
            grpEditTextColor.Controls.Add(btnEditDivSection);
            grpEditTextColor.Controls.Add(btnEditDivLine);
            grpEditTextColor.Controls.Add(btnEditDivBlank);
            grpEditTextColor.Controls.Add(lblEditTextHint);
        }

        private void BuildAppearanceGroup()
        {
            grpEditAppearance = new DarkGroupBox
            {
                Location = new Point(6, 232),
                Name = "grpEditAppearance",
                Size = new Size(186, 60),
                TabStop = false,
                Text = "Appearance"
            };

            btnEditCmdColors = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 17),
                Name = "btnEditCmdColors",
                Size = new Size(84, 21),
                Text = "Cmd Colors"
            };
            btnEditCmdColors.Click += (s, e) => Root.Instance.ShowForm(CommandColorForm.Instance);
            editToolTip.SetToolTip(btnEditCmdColors, "Customize syntax colors and command list size");

            btnEditFont = new DarkButton
            {
                Checked = false,
                Location = new Point(95, 17),
                Name = "btnEditFont",
                Size = new Size(83, 21),
                Text = "List Font"
            };
            btnEditFont.Click += (s, e) => changeFontsToolStripMenuItem_Click(s, e);

            chkEditColorful = new DarkCheckBox
            {
                AutoSize = true,
                Checked = true,
                Location = new Point(8, 40),
                Name = "chkEditColorful",
                Text = "Colorful commands"
            };
            chkEditColorful.CheckedChanged += (s, e) =>
            {
                if (_syncingEditChecks) return;
                _syncingEditChecks = true;
                try
                {
                    if (colorfulCommands != null)
                        colorfulCommands.Checked = chkEditColorful.Checked;
                    lstCommands.Invalidate();
                }
                finally { _syncingEditChecks = false; }
            };

            grpEditAppearance.Controls.Add(btnEditCmdColors);
            grpEditAppearance.Controls.Add(btnEditFont);
            grpEditAppearance.Controls.Add(chkEditColorful);
        }

        private void BuildFindReplaceGroup()
        {
            grpEditFindReplace = new DarkGroupBox
            {
                Location = new Point(198, 6),
                Name = "grpEditFindReplace",
                Size = new Size(180, 132),
                TabStop = false,
                Text = "Find & Replace"
            };

            txtEditFind = new DarkTextBox
            {
                Location = new Point(8, 18),
                Name = "txtEditFind",
                Size = new Size(164, 20),
                Text = ""
            };
            txtEditFind.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    EditFindNext();
                }
            };

            txtEditReplace = new DarkTextBox
            {
                Location = new Point(8, 42),
                Name = "txtEditReplace",
                Size = new Size(164, 20),
                Text = ""
            };

            chkEditMatchCase = new DarkCheckBox
            {
                AutoSize = true,
                Location = new Point(8, 66),
                Name = "chkEditMatchCase",
                Text = "Case"
            };

            chkEditSelectedOnly = new DarkCheckBox
            {
                AutoSize = true,
                Location = new Point(66, 66),
                Name = "chkEditSelectedOnly",
                Text = "Selected only"
            };

            btnEditFindNext = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 86),
                Name = "btnEditFindNext",
                Size = new Size(80, 22),
                Text = "Find Next"
            };
            btnEditFindNext.Click += (s, e) => EditFindNext();

            btnEditReplaceAll = new DarkButton
            {
                Checked = false,
                Location = new Point(92, 86),
                Name = "btnEditReplaceAll",
                Size = new Size(80, 22),
                Text = "Replace All"
            };
            btnEditReplaceAll.Click += (s, e) => EditReplaceAll();

            lblEditFindStatus = new Label
            {
                AutoEllipsis = true,
                ForeColor = Color.FromArgb(155, 155, 165),
                Location = new Point(8, 112),
                Name = "lblEditFindStatus",
                Size = new Size(164, 15),
                Text = ""
            };

            grpEditFindReplace.Controls.Add(txtEditFind);
            grpEditFindReplace.Controls.Add(txtEditReplace);
            grpEditFindReplace.Controls.Add(chkEditMatchCase);
            grpEditFindReplace.Controls.Add(chkEditSelectedOnly);
            grpEditFindReplace.Controls.Add(btnEditFindNext);
            grpEditFindReplace.Controls.Add(btnEditReplaceAll);
            grpEditFindReplace.Controls.Add(lblEditFindStatus);
        }

        private void BuildBatchToolsGroup()
        {
            grpEditBatch = new DarkGroupBox
            {
                Location = new Point(198, 142),
                Name = "grpEditBatch",
                Size = new Size(180, 150),
                TabStop = false,
                Text = "Batch Tools"
            };

            Label lblRoom = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 208),
                Location = new Point(7, 21),
                Name = "lblEditRoom",
                Text = "Room #"
            };

            txtEditRoom = new DarkTextBox
            {
                Location = new Point(54, 18),
                Name = "txtEditRoom",
                Size = new Size(66, 20),
                Text = ""
            };
            editToolTip.SetToolTip(txtEditRoom, "Room number for all Join commands (leave empty for public room)");

            btnEditSetRooms = new DarkButton
            {
                Checked = false,
                Location = new Point(123, 17),
                Name = "btnEditSetRooms",
                Size = new Size(49, 22),
                Text = "Apply"
            };
            btnEditSetRooms.Click += (s, e) => BatchSetRoomNumbers();

            Label lblDelay = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 208),
                Location = new Point(7, 47),
                Name = "lblEditDelay",
                Text = "Delay"
            };

            numEditDelay = new DarkNumericUpDown
            {
                Increment = new decimal(100),
                Location = new Point(54, 44),
                Maximum = new decimal(60000),
                Minimum = new decimal(0),
                Name = "numEditDelay",
                Size = new Size(66, 20),
                Value = new decimal(500)
            };

            btnEditSetDelays = new DarkButton
            {
                Checked = false,
                Location = new Point(123, 43),
                Name = "btnEditSetDelays",
                Size = new Size(49, 22),
                Text = "Apply"
            };
            btnEditSetDelays.Click += (s, e) => BatchSetDelays();

            txtEditOldLabel = new DarkTextBox
            {
                Location = new Point(8, 70),
                Name = "txtEditOldLabel",
                Size = new Size(60, 20),
                Text = ""
            };
            editToolTip.SetToolTip(txtEditOldLabel, "Existing label name to rename");

            txtEditNewLabel = new DarkTextBox
            {
                Location = new Point(71, 70),
                Name = "txtEditNewLabel",
                Size = new Size(60, 20),
                Text = ""
            };
            editToolTip.SetToolTip(txtEditNewLabel, "New label name (updates Label + GotoLabel)");

            btnEditRenameLabel = new DarkButton
            {
                Checked = false,
                Location = new Point(134, 69),
                Name = "btnEditRenameLabel",
                Size = new Size(38, 22),
                Text = "Ren"
            };
            btnEditRenameLabel.Click += (s, e) => BatchRenameLabel();
            editToolTip.SetToolTip(btnEditRenameLabel, "Rename Label and all matching GotoLabel commands");

            btnEditSyncDrops = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 96),
                Name = "btnEditSyncDrops",
                Size = new Size(164, 22),
                Text = "Sync Drops Whitelist"
            };
            btnEditSyncDrops.Click += (s, e) => BatchSyncDropsWhitelist();
            editToolTip.SetToolTip(btnEditSyncDrops, "Scan KillFor / GetDrop / Whitelist commands and add missing items to Drops");

            btnEditValidate = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 122),
                Name = "btnEditValidate",
                Size = new Size(164, 22),
                Text = "Validate / Check Bot"
            };
            btnEditValidate.Click += (s, e) => ValidateBotCommands();
            editToolTip.SetToolTip(btnEditValidate, "Check for broken GotoLabel targets, duplicate labels, and out-of-range jumps");

            grpEditBatch.Controls.Add(lblRoom);
            grpEditBatch.Controls.Add(txtEditRoom);
            grpEditBatch.Controls.Add(btnEditSetRooms);
            grpEditBatch.Controls.Add(lblDelay);
            grpEditBatch.Controls.Add(numEditDelay);
            grpEditBatch.Controls.Add(btnEditSetDelays);
            grpEditBatch.Controls.Add(txtEditOldLabel);
            grpEditBatch.Controls.Add(txtEditNewLabel);
            grpEditBatch.Controls.Add(btnEditRenameLabel);
            grpEditBatch.Controls.Add(btnEditSyncDrops);
            grpEditBatch.Controls.Add(btnEditValidate);
        }

        private void BuildActionsGroup()
        {
            grpEditActions = new DarkGroupBox
            {
                Location = new Point(384, 6),
                Name = "grpEditActions",
                Size = new Size(154, 286),
                TabStop = false,
                Text = "Command Actions"
            };

            btnEditUndo = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 19),
                Name = "btnEditUndo",
                Size = new Size(67, 22),
                Text = "Undo"
            };
            btnEditUndo.Click += (s, e) => UndoCommands();
            editToolTip.SetToolTip(btnEditUndo, "Undo last command list change (Ctrl+Z)");

            btnEditRedo = new DarkButton
            {
                Checked = false,
                Location = new Point(79, 19),
                Name = "btnEditRedo",
                Size = new Size(67, 22),
                Text = "Redo"
            };
            btnEditRedo.Click += (s, e) => RedoCommands();
            editToolTip.SetToolTip(btnEditRedo, "Redo undone change (Ctrl+Y)");

            btnEditDuplicate = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 45),
                Name = "btnEditDuplicate",
                Size = new Size(138, 22),
                Text = "Duplicate Selected"
            };
            btnEditDuplicate.Click += (s, e) => DuplicateSelectedCommands();
            editToolTip.SetToolTip(btnEditDuplicate, "Deep-clone selected command(s) below selection (Ctrl+D)");

            btnEditToggleDisable = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 71),
                Name = "btnEditToggleDisable",
                Size = new Size(138, 22),
                Text = "Disable / Enable"
            };
            btnEditToggleDisable.Click += (s, e) => ToggleDisableSelectedCommands();
            editToolTip.SetToolTip(btnEditToggleDisable, "Temporarily skip/unskip selected command(s) without deleting them");

            btnEditFriendly = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 99),
                Name = "btnEditFriendly",
                Size = new Size(138, 22),
                Text = "Edit (Friendly)"
            };
            btnEditFriendly.Click += (s, e) =>
            {
                if (lstCommands.SelectedIndex > -1)
                    showCmdEditor();
            };

            btnEditRawJson = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 125),
                Name = "btnEditRawJson",
                Size = new Size(138, 22),
                Text = "Edit (Raw JSON)"
            };
            btnEditRawJson.Click += (s, e) => EditSelectedCommandRawJson();

            btnEditMoveTop = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 153),
                Name = "btnEditMoveTop",
                Size = new Size(67, 22),
                Text = "Move Top"
            };
            btnEditMoveTop.Click += (s, e) => MoveSelectedCommandsToIndex(0);

            btnEditMoveEnd = new DarkButton
            {
                Checked = false,
                Location = new Point(79, 153),
                Name = "btnEditMoveEnd",
                Size = new Size(67, 22),
                Text = "Move End"
            };
            btnEditMoveEnd.Click += (s, e) => MoveSelectedCommandsToIndex(lstCommands.Items.Count);

            Label lblMoveIdx = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 208),
                Location = new Point(7, 184),
                Name = "lblEditMoveIdx",
                Text = "To #"
            };

            numEditMoveIdx = new DarkNumericUpDown
            {
                Location = new Point(44, 181),
                Maximum = new decimal(99999),
                Minimum = new decimal(0),
                Name = "numEditMoveIdx",
                Size = new Size(56, 20),
                Value = new decimal(0)
            };

            btnEditMoveIdx = new DarkButton
            {
                Checked = false,
                Location = new Point(104, 180),
                Name = "btnEditMoveIdx",
                Size = new Size(42, 22),
                Text = "Go"
            };
            btnEditMoveIdx.Click += (s, e) => MoveSelectedCommandsToIndex((int)numEditMoveIdx.Value);
            editToolTip.SetToolTip(btnEditMoveIdx, "Move selected command(s) to target 0-based index");

            btnEditCopyJson = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 207),
                Name = "btnEditCopyJson",
                Size = new Size(67, 22),
                Text = "Copy"
            };
            btnEditCopyJson.Click += (s, e) => CopySelectedCommandsJson();
            editToolTip.SetToolTip(btnEditCopyJson, "Copy selected command(s) as JSON (Ctrl+C)");

            btnEditPasteJson = new DarkButton
            {
                Checked = false,
                Location = new Point(79, 207),
                Name = "btnEditPasteJson",
                Size = new Size(67, 22),
                Text = "Paste"
            };
            btnEditPasteJson.Click += (s, e) => PasteCommandsFromClipboard();
            editToolTip.SetToolTip(btnEditPasteJson, "Paste command(s) from clipboard (Ctrl+V)");

            btnEditCopyText = new DarkButton
            {
                Checked = false,
                Location = new Point(8, 233),
                Name = "btnEditCopyText",
                Size = new Size(138, 22),
                Text = "Copy as Text"
            };
            btnEditCopyText.Click += (s, e) => CopySelectedCommandsText();
            editToolTip.SetToolTip(btnEditCopyText, "Copy selected command(s) as plain readable text (Ctrl+Shift+C)");

            chkEditMultiSelect = new DarkCheckBox
            {
                AutoSize = true,
                Location = new Point(8, 260),
                Name = "chkEditMultiSelect",
                Text = "Multi-Select Mode"
            };
            chkEditMultiSelect.CheckedChanged += (s, e) =>
            {
                if (_syncingEditChecks) return;
                bool wantMulti = chkEditMultiSelect.Checked;
                bool isMulti = lstCommands.SelectionMode == SelectionMode.MultiExtended;
                if (wantMulti != isMulti)
                    MultiMode();
            };

            grpEditActions.Controls.Add(btnEditUndo);
            grpEditActions.Controls.Add(btnEditRedo);
            grpEditActions.Controls.Add(btnEditDuplicate);
            grpEditActions.Controls.Add(btnEditToggleDisable);
            grpEditActions.Controls.Add(btnEditFriendly);
            grpEditActions.Controls.Add(btnEditRawJson);
            grpEditActions.Controls.Add(btnEditMoveTop);
            grpEditActions.Controls.Add(btnEditMoveEnd);
            grpEditActions.Controls.Add(lblMoveIdx);
            grpEditActions.Controls.Add(numEditMoveIdx);
            grpEditActions.Controls.Add(btnEditMoveIdx);
            grpEditActions.Controls.Add(btnEditCopyJson);
            grpEditActions.Controls.Add(btnEditPasteJson);
            grpEditActions.Controls.Add(btnEditCopyText);
            grpEditActions.Controls.Add(chkEditMultiSelect);
        }

        private void SyncEditMultiSelectCheckbox()
        {
            if (chkEditMultiSelect == null) return;
            _syncingEditChecks = true;
            try
            {
                chkEditMultiSelect.Checked = lstCommands.SelectionMode == SelectionMode.MultiExtended;
            }
            finally
            {
                _syncingEditChecks = false;
            }
        }

        // ============================================================
        // Styled Text & Color Logic
        // ============================================================

        private static string ColorToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private void SetEditSelectedColor(Color c)
        {
            _editSelectedColor = Color.FromArgb(255, c.R, c.G, c.B);
            if (pnlEditColorSwatch != null)
                pnlEditColorSwatch.BackColor = _editSelectedColor;

            if (txtEditHex != null && !_updatingEditHex)
            {
                _updatingEditHex = true;
                try { txtEditHex.Text = ColorToHex(_editSelectedColor); }
                finally { _updatingEditHex = false; }
            }

            if (pnlEditPreview != null)
                pnlEditPreview.Invalidate();
        }

        private void OpenEditColorPicker()
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = _editSelectedColor;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    chkEditRainbow.Checked = false;
                    SetEditSelectedColor(dlg.Color);
                }
            }
        }

        private void TxtEditHex_TextChanged(object sender, EventArgs e)
        {
            if (_updatingEditHex) return;
            string raw = (txtEditHex.Text ?? "").Trim().TrimStart('#');
            if (raw.Length != 6) return;

            int rgb;
            if (int.TryParse(raw, System.Globalization.NumberStyles.HexNumber, null, out rgb))
            {
                Color parsed = Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                _updatingEditHex = true;
                try
                {
                    _editSelectedColor = parsed;
                    pnlEditColorSwatch.BackColor = parsed;
                    chkEditRainbow.Checked = false;
                    pnlEditPreview.Invalidate();
                }
                finally
                {
                    _updatingEditHex = false;
                }
            }
        }

        private void PnlEditPreview_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Rectangle rect = pnlEditPreview.ClientRectangle;

            using (SolidBrush bg = new SolidBrush(UISkinManager.PermanentDarkBackground))
            {
                g.FillRectangle(bg, rect);
            }

            string text = string.IsNullOrEmpty(txtEditText.Text) ? "Preview Text" : txtEditText.Text;
            bool alignLeft = chkEditAlignLeft.Checked;
            RectangleF drawRect = new RectangleF(rect.X + 4, rect.Y, Math.Max(1, rect.Width - 8), rect.Height);

            using (StringFormat fmt = new StringFormat
            {
                Alignment = alignLeft ? StringAlignment.Near : StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            using (Font previewFont = new Font("Arial", 10f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                if (chkEditRainbow.Checked)
                {
                    using (LinearGradientBrush rainbow = CreateRainbowBrush(rect))
                    {
                        g.DrawString(text, previewFont, rainbow, drawRect, fmt);
                    }
                }
                else
                {
                    int alpha = (int)numEditAlpha.Value;
                    Color c = Color.FromArgb(alpha, _editSelectedColor.R, _editSelectedColor.G, _editSelectedColor.B);
                    using (SolidBrush brush = new SolidBrush(c))
                    {
                        g.DrawString(text, previewFont, brush, drawRect, fmt);
                    }
                }
            }
        }

        internal static LinearGradientBrush CreateRainbowBrush(Rectangle bounds)
        {
            int w = Math.Max(10, bounds.Width);
            LinearGradientBrush brush = new LinearGradientBrush(
                new Point(bounds.Left, bounds.Top),
                new Point(bounds.Left + w, bounds.Top),
                Color.Red,
                Color.Violet);

            Color[] colors = new Color[]
            {
                Color.FromArgb(255, 85, 85),
                Color.FromArgb(255, 165, 64),
                Color.FromArgb(255, 235, 85),
                Color.FromArgb(80, 235, 130),
                Color.FromArgb(65, 210, 255),
                Color.FromArgb(140, 130, 255),
                Color.FromArgb(235, 110, 235)
            };
            float[] positions = new float[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                positions[i] = i / (float)(colors.Length - 1);

            brush.InterpolationColors = new ColorBlend
            {
                Colors = colors,
                Positions = positions
            };
            return brush;
        }

        private IBotCommand BuildStyledTextCommand(string text)
        {
            if (chkEditRainbow.Checked)
            {
                string prefix = chkEditAlignLeft.Checked ? "[RGB](LEFT)" : "[RGB]";
                return new CmdBlank2 { Text = prefix + text };
            }

            return new CmdBlank3
            {
                Text = text,
                Alpha = (int)numEditAlpha.Value,
                R = _editSelectedColor.R,
                G = _editSelectedColor.G,
                B = _editSelectedColor.B,
                AlignLeft = chkEditAlignLeft.Checked
            };
        }

        private void AddStyledTextCommand(bool insertAbove)
        {
            string text = txtEditText.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                lblEditTextHint.Text = "Enter text first (or click Blank)";
                return;
            }

            IBotCommand cmd = BuildStyledTextCommand(text);
            AddCommand(cmd, insertAbove);
            lblEditTextHint.Text = insertAbove ? "Inserted styled text" : "Added styled text";
        }

        private void UpdateSelectedStyledText()
        {
            int idx = lstCommands.SelectedIndex;
            if (idx < 0 || idx >= lstCommands.Items.Count)
            {
                lblEditTextHint.Text = "Select a text/blank line first";
                return;
            }

            object current = lstCommands.Items[idx];
            CmdBlank3 existing3 = current as CmdBlank3;
            bool isEditableText = (current is CmdBlank) || (current is CmdBlank2) || (existing3 != null && !existing3.IsDisabledCommand);
            if (!isEditableText)
            {
                lblEditTextHint.Text = "Selected line is not a text banner";
                return;
            }

            string text = txtEditText.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                lblEditTextHint.Text = "Enter text to update";
                return;
            }

            PushUndoSnapshot();
            IBotCommand updated = BuildStyledTextCommand(text);
            lstCommands.Items[idx] = updated;
            lstCommands.SelectedIndex = idx;
            lstCommands.Invalidate();
            lblEditTextHint.Text = "Updated line [" + idx + "]";
        }

        private void AddDividerPreset(string kind, bool insertAbove)
        {
            string raw = (txtEditText.Text ?? "").Trim();
            IBotCommand cmd;
            if (kind == "blank")
            {
                cmd = new CmdBlank();
            }
            else if (kind == "section")
            {
                string label = string.IsNullOrEmpty(raw)
                    ? "════════ SECTION ════════"
                    : "════ " + raw.ToUpperInvariant() + " ════";
                cmd = BuildStyledTextCommand(label);
            }
            else
            {
                string label = string.IsNullOrEmpty(raw)
                    ? "────────────────────────"
                    : "── " + raw + " ──";
                cmd = BuildStyledTextCommand(label);
            }

            AddCommand(cmd, insertAbove);
            lblEditTextHint.Text = "Inserted " + kind + " divider";
        }

        private void LstCommands_EditTabSelectionChanged(object sender, EventArgs e)
        {
            if (lstCommands.SelectedIndex < 0 || lstCommands.SelectedIndex >= lstCommands.Items.Count)
            {
                if (btnEditToggleDisable != null)
                    btnEditToggleDisable.Text = "Disable / Enable";
                return;
            }

            // Update Disable/Enable button label based on selection
            if (btnEditToggleDisable != null)
            {
                int disabledCount = 0;
                int totalCount = lstCommands.SelectedItems.Count;
                for (int i = 0; i < totalCount; i++)
                {
                    CmdBlank3 b3 = lstCommands.SelectedItems[i] as CmdBlank3;
                    if (b3 != null && b3.IsDisabledCommand)
                        disabledCount++;
                }

                if (totalCount > 0 && disabledCount == totalCount)
                    btnEditToggleDisable.Text = "Enable Selected";
                else if (totalCount > 0 && disabledCount == 0)
                    btnEditToggleDisable.Text = "Disable Selected";
                else
                    btnEditToggleDisable.Text = "Disable / Enable";
            }

            object sel = lstCommands.Items[lstCommands.SelectedIndex];
            CmdBlank3 blank3 = sel as CmdBlank3;
            if (blank3 != null && !blank3.IsDisabledCommand)
            {
                txtEditText.Text = blank3.Text ?? "";
                chkEditRainbow.Checked = false;
                chkEditAlignLeft.Checked = blank3.AlignLeft;
                int a = blank3.Alpha < 1 ? 1 : (blank3.Alpha > 255 ? 255 : blank3.Alpha);
                numEditAlpha.Value = a;
                SetEditSelectedColor(Color.FromArgb(255,
                    Math.Max(0, Math.Min(255, blank3.R)),
                    Math.Max(0, Math.Min(255, blank3.G)),
                    Math.Max(0, Math.Min(255, blank3.B))));
                return;
            }

            CmdBlank2 blank2 = sel as CmdBlank2;
            if (blank2 != null)
            {
                string raw = blank2.Text ?? "";
                if (raw.Contains("[RGB]"))
                {
                    chkEditRainbow.Checked = true;
                    chkEditAlignLeft.Checked = raw.Contains("(LEFT)");
                    txtEditText.Text = raw.Replace("[RGB]", "").Replace("(LEFT)", "");
                }
                else if (raw.StartsWith("["))
                {
                    chkEditRainbow.Checked = false;
                    chkEditAlignLeft.Checked = raw.Contains("(TROLL)");
                    try
                    {
                        string[] parts = raw.Replace("[", "").Split(']')[0].Split(',');
                        if (parts.Length == 3)
                        {
                            numEditAlpha.Value = 255;
                            SetEditSelectedColor(Color.FromArgb(255, int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2])));
                        }
                        else if (parts.Length == 4)
                        {
                            int a = Math.Max(1, Math.Min(255, int.Parse(parts[0])));
                            numEditAlpha.Value = a;
                            SetEditSelectedColor(Color.FromArgb(255, int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3])));
                        }
                    }
                    catch { }
                    txtEditText.Text = Regex.Replace(raw, @"\[.*?\]", "").Replace("(TROLL)", "");
                }
                else
                {
                    chkEditRainbow.Checked = false;
                    chkEditAlignLeft.Checked = raw.Contains("(TROLL)");
                    txtEditText.Text = raw.Replace("(TROLL)", "");
                }
                return;
            }

            // Auto-fill old label when selecting a label or goto-label
            CmdLabel lbl = sel as CmdLabel;
            if (lbl != null && !string.IsNullOrEmpty(lbl.Name))
            {
                txtEditOldLabel.Text = lbl.Name;
                return;
            }
            CmdGotoLabel gotoLbl = sel as CmdGotoLabel;
            if (gotoLbl != null && !string.IsNullOrEmpty(gotoLbl.Label))
            {
                txtEditOldLabel.Text = gotoLbl.Label;
            }
        }

        // ============================================================
        // Find & Replace
        // ============================================================

        private void EditFindNext()
        {
            string query = txtEditFind.Text;
            if (string.IsNullOrEmpty(query) || lstCommands.Items.Count == 0)
            {
                lblEditFindStatus.Text = lstCommands.Items.Count == 0 ? "List is empty" : "Enter search text";
                return;
            }

            StringComparison cmp = chkEditMatchCase.Checked
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;

            int count = lstCommands.Items.Count;
            int totalMatches = 0;
            for (int i = 0; i < count; i++)
            {
                string s = lstCommands.Items[i].ToString();
                if (s != null && s.IndexOf(query, cmp) >= 0)
                    totalMatches++;
            }

            if (totalMatches == 0)
            {
                lblEditFindStatus.Text = "No matches found";
                return;
            }

            int start = lstCommands.SelectedIndex >= 0 ? lstCommands.SelectedIndex + 1 : _editFindLastIndex + 1;
            for (int offset = 0; offset < count; offset++)
            {
                int idx = (start + offset) % count;
                string s = lstCommands.Items[idx].ToString();
                if (s != null && s.IndexOf(query, cmp) >= 0)
                {
                    lstCommands.ClearSelected();
                    lstCommands.SelectedIndex = idx;
                    lstCommands.TopIndex = Math.Max(0, idx - 3);
                    _editFindLastIndex = idx;
                    lblEditFindStatus.Text = string.Format("Match at [{0}] ({1} total)", idx, totalMatches);
                    return;
                }
            }
        }

        private void EditReplaceAll()
        {
            string find = txtEditFind.Text;
            string replace = txtEditReplace.Text ?? "";
            if (string.IsNullOrEmpty(find))
            {
                lblEditFindStatus.Text = "Enter text to find";
                return;
            }

            List<int> targetIndices = GetBatchTargetIndices(chkEditSelectedOnly.Checked);
            if (targetIndices.Count == 0)
            {
                lblEditFindStatus.Text = chkEditSelectedOnly.Checked ? "No commands selected" : "Command list is empty";
                return;
            }

            Regex regex = new Regex(
                Regex.Escape(find),
                chkEditMatchCase.Checked ? RegexOptions.None : RegexOptions.IgnoreCase);

            int replacedCommands = 0;
            int replacedOccurrences = 0;
            bool snapshotTaken = false;
            bool labelsTouched = false;

            lstCommands.BeginUpdate();
            try
            {
                foreach (int idx in targetIndices)
                {
                    object item = lstCommands.Items[idx];
                    if (item == null) continue;

                    PropertyInfo[] props = item.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
                    bool itemChanged = false;
                    foreach (PropertyInfo prop in props)
                    {
                        if (prop.PropertyType != typeof(string) || !prop.CanRead || !prop.CanWrite)
                            continue;
                        if (prop.Name == "DisabledCommandJson")
                            continue;

                        string val = prop.GetValue(item, null) as string;
                        if (string.IsNullOrEmpty(val))
                            continue;

                        MatchCollection matches = regex.Matches(val);
                        if (matches.Count > 0)
                        {
                            if (!snapshotTaken)
                            {
                                PushUndoSnapshot();
                                snapshotTaken = true;
                            }
                            prop.SetValue(item, regex.Replace(val, replace), null);
                            replacedOccurrences += matches.Count;
                            itemChanged = true;
                        }
                    }

                    if (itemChanged)
                    {
                        replacedCommands++;
                        if (item is CmdLabel)
                            labelsTouched = true;
                    }
                }
            }
            finally
            {
                lstCommands.EndUpdate();
                lstCommands.Invalidate();
            }

            if (labelsTouched)
                GetAllCommands<CmdLabel>(lbLabels);

            lblEditFindStatus.Text = replacedOccurrences > 0
                ? string.Format("Replaced {0}x in {1} cmd(s)", replacedOccurrences, replacedCommands)
                : "No matches replaced";
        }

        private List<int> GetBatchTargetIndices(bool selectedOnly)
        {
            List<int> indices = new List<int>();
            if (selectedOnly)
            {
                for (int i = 0; i < lstCommands.SelectedIndices.Count; i++)
                    indices.Add(lstCommands.SelectedIndices[i]);
            }
            else
            {
                for (int i = 0; i < lstCommands.Items.Count; i++)
                    indices.Add(i);
            }
            return indices;
        }

        // ============================================================
        // Batch Tools
        // ============================================================

        private void BatchSetRoomNumbers()
        {
            string room = (txtEditRoom.Text ?? "").Trim().TrimStart('-');
            bool useSelected = chkEditSelectedOnly.Checked && lstCommands.SelectedIndices.Count > 0;
            List<int> indices = GetBatchTargetIndices(useSelected);

            int updated = 0;
            bool snapshotTaken = false;

            lstCommands.BeginUpdate();
            try
            {
                foreach (int idx in indices)
                {
                    CmdJoin join = lstCommands.Items[idx] as CmdJoin;
                    if (join == null || string.IsNullOrWhiteSpace(join.Map))
                        continue;

                    string mapRaw = join.Map.Trim();
                    string baseMap = mapRaw.Contains("-") ? mapRaw.Split('-')[0].Trim() : mapRaw;
                    if (string.IsNullOrEmpty(baseMap))
                        continue;

                    string newMap = string.IsNullOrEmpty(room) ? baseMap : (baseMap + "-" + room);
                    if (!string.Equals(join.Map, newMap, StringComparison.Ordinal))
                    {
                        if (!snapshotTaken)
                        {
                            PushUndoSnapshot();
                            snapshotTaken = true;
                        }
                        join.Map = newMap;
                        updated++;
                    }
                }
            }
            finally
            {
                lstCommands.EndUpdate();
                lstCommands.Invalidate();
            }

            string mode = string.IsNullOrEmpty(room) ? "public" : ("-" + room);
            lblEditFindStatus.Text = updated > 0
                ? string.Format("Updated {0} Join room -> {1}", updated, mode)
                : "No Join commands updated";
        }

        private void BatchSetDelays()
        {
            int targetDelay = (int)numEditDelay.Value;
            bool useSelected = chkEditSelectedOnly.Checked && lstCommands.SelectedIndices.Count > 0;
            List<int> indices = GetBatchTargetIndices(useSelected);

            int updated = 0;
            bool snapshotTaken = false;

            lstCommands.BeginUpdate();
            try
            {
                foreach (int idx in indices)
                {
                    CmdDelay d = lstCommands.Items[idx] as CmdDelay;
                    if (d == null) continue;
                    if (d.Delay != targetDelay)
                    {
                        if (!snapshotTaken)
                        {
                            PushUndoSnapshot();
                            snapshotTaken = true;
                        }
                        d.Delay = targetDelay;
                        updated++;
                    }
                }
            }
            finally
            {
                lstCommands.EndUpdate();
                lstCommands.Invalidate();
            }

            lblEditFindStatus.Text = updated > 0
                ? string.Format("Set {0} Delay cmd(s) -> {1}ms", updated, targetDelay)
                : "No Delay commands updated";
        }

        private void BatchRenameLabel()
        {
            string oldName = (txtEditOldLabel.Text ?? "").Trim();
            string newName = (txtEditNewLabel.Text ?? "").Trim();
            if (string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName))
            {
                lblEditFindStatus.Text = "Fill Old & New label names";
                return;
            }

            int labelHits = 0;
            int gotoHits = 0;
            bool snapshotTaken = false;

            lstCommands.BeginUpdate();
            try
            {
                for (int i = 0; i < lstCommands.Items.Count; i++)
                {
                    CmdLabel lbl = lstCommands.Items[i] as CmdLabel;
                    if (lbl != null && string.Equals(lbl.Name, oldName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!snapshotTaken) { PushUndoSnapshot(); snapshotTaken = true; }
                        lbl.Name = newName;
                        labelHits++;
                        continue;
                    }

                    CmdGotoLabel g = lstCommands.Items[i] as CmdGotoLabel;
                    if (g != null && string.Equals(g.Label, oldName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!snapshotTaken) { PushUndoSnapshot(); snapshotTaken = true; }
                        g.Label = newName;
                        gotoHits++;
                    }
                }
            }
            finally
            {
                lstCommands.EndUpdate();
                lstCommands.Invalidate();
            }

            if (labelHits > 0)
            {
                GetAllCommands<CmdLabel>(lbLabels);
                txtEditOldLabel.Text = newName;
            }

            lblEditFindStatus.Text = (labelHits + gotoHits) > 0
                ? string.Format("Renamed {0} Label, {1} Goto", labelHits, gotoHits)
                : "Label not found";
        }

        private void BatchSyncDropsWhitelist()
        {
            HashSet<string> existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lstDrops.Items.Count; i++)
            {
                string d = lstDrops.Items[i] != null ? lstDrops.Items[i].ToString().Trim() : "";
                if (!string.IsNullOrEmpty(d))
                    existing.Add(d);
            }

            List<string> discovered = new List<string>();
            for (int i = 0; i < lstCommands.Items.Count; i++)
            {
                object cmd = lstCommands.Items[i];
                CmdKillFor kf = cmd as CmdKillFor;
                if (kf != null && kf.ItemType == ItemType.Items && !string.IsNullOrWhiteSpace(kf.ItemName))
                {
                    string[] parts = kf.ItemName.Split(',');
                    foreach (string part in parts)
                    {
                        string trimmed = part.Trim();
                        if (!string.IsNullOrEmpty(trimmed) && !IsDynamicVariableToken(trimmed))
                            discovered.Add(trimmed);
                    }
                    continue;
                }

                CmdGetDrop gd = cmd as CmdGetDrop;
                if (gd != null && !string.IsNullOrWhiteSpace(gd.ItemName))
                {
                    string trimmed = gd.ItemName.Trim();
                    if (!IsDynamicVariableToken(trimmed))
                        discovered.Add(trimmed);
                    continue;
                }

                CmdWhitelist wl = cmd as CmdWhitelist;
                if (wl != null && wl.state == CmdWhitelist.State.Add && !string.IsNullOrWhiteSpace(wl.ItemName))
                {
                    string trimmed = wl.ItemName.Trim();
                    if (!IsDynamicVariableToken(trimmed))
                        discovered.Add(trimmed);
                }
            }

            int added = 0;
            int already = 0;
            foreach (string item in discovered)
            {
                if (existing.Add(item))
                {
                    lstDrops.Items.Add(item);
                    added++;
                }
                else
                {
                    already++;
                }
            }

            string msg = added > 0
                ? string.Format("Added {0} item(s) to Drops whitelist ({1} already present).", added, already)
                : (discovered.Count == 0
                    ? "No drop items found in command list."
                    : string.Format("All {0} discovered item(s) are already in Drops whitelist.", already));

            lblEditFindStatus.Text = added > 0 ? string.Format("Synced +{0} drop(s)", added) : "Drops already in sync";
            MessageBox.Show(this, msg, "Sync Drops Whitelist", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static bool IsDynamicVariableToken(string s)
        {
            return s.StartsWith("[") && s.EndsWith("]");
        }

        private void ValidateBotCommands()
        {
            int count = lstCommands.Items.Count;
            if (count == 0)
            {
                MessageBox.Show(this, "Command list is empty.", "Bot Validator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Dictionary<string, List<int>> labels = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < count; i++)
            {
                CmdLabel lbl = lstCommands.Items[i] as CmdLabel;
                if (lbl != null)
                {
                    string name = (lbl.Name ?? "").Trim();
                    if (!labels.ContainsKey(name))
                        labels[name] = new List<int>();
                    labels[name].Add(i);
                }
            }

            List<string> issues = new List<string>();
            int firstProblemIndex = -1;
            int disabledCount = 0;

            foreach (KeyValuePair<string, List<int>> kv in labels)
            {
                if (string.IsNullOrEmpty(kv.Key))
                {
                    issues.Add(string.Format("[{0}] Empty Label name.", kv.Value[0]));
                    if (firstProblemIndex < 0) firstProblemIndex = kv.Value[0];
                }
                else if (kv.Value.Count > 1)
                {
                    issues.Add(string.Format("Duplicate Label '{0}' at indices: {1}.", kv.Key, string.Join(", ", kv.Value)));
                    if (firstProblemIndex < 0) firstProblemIndex = kv.Value[1];
                }
            }

            for (int i = 0; i < count; i++)
            {
                object cmd = lstCommands.Items[i];
                CmdBlank3 b3 = cmd as CmdBlank3;
                if (b3 != null && b3.IsDisabledCommand)
                {
                    disabledCount++;
                    continue;
                }

                CmdGotoLabel g = cmd as CmdGotoLabel;
                if (g != null)
                {
                    string target = (g.Label ?? "").Trim();
                    if (string.IsNullOrEmpty(target))
                    {
                        issues.Add(string.Format("[{0}] GotoLabel has an empty target.", i));
                        if (firstProblemIndex < 0) firstProblemIndex = i;
                    }
                    else if (!IsDynamicVariableToken(target) && !labels.ContainsKey(target))
                    {
                        issues.Add(string.Format("[{0}] GotoLabel '{1}' does not match any Label.", i, target));
                        if (firstProblemIndex < 0) firstProblemIndex = i;
                    }
                    continue;
                }

                CmdIndex idxCmd = cmd as CmdIndex;
                if (idxCmd != null && string.IsNullOrEmpty(idxCmd.IndexString))
                {
                    if (idxCmd.Type == CmdIndex.IndexCommand.Goto && (idxCmd.Index < 0 || idxCmd.Index >= count))
                    {
                        issues.Add(string.Format("[{0}] Goto Index {1} is out of range (0..{2}).", i, idxCmd.Index, count - 1));
                        if (firstProblemIndex < 0) firstProblemIndex = i;
                    }
                    else if (idxCmd.Type == CmdIndex.IndexCommand.Up && (i - idxCmd.Index) < 0)
                    {
                        issues.Add(string.Format("[{0}] Index Up ({1}) jumps before index 0.", i, idxCmd.Index));
                        if (firstProblemIndex < 0) firstProblemIndex = i;
                    }
                    else if (idxCmd.Type == CmdIndex.IndexCommand.Down && (i + idxCmd.Index) >= count)
                    {
                        issues.Add(string.Format("[{0}] Index Down ({1}) jumps past end of list.", i, idxCmd.Index));
                        if (firstProblemIndex < 0) firstProblemIndex = i;
                    }
                    continue;
                }

                CmdJoin join = cmd as CmdJoin;
                if (join != null && string.IsNullOrWhiteSpace(join.Map))
                {
                    issues.Add(string.Format("[{0}] Join command has an empty Map.", i));
                    if (firstProblemIndex < 0) firstProblemIndex = i;
                    continue;
                }

                CmdKillFor kf = cmd as CmdKillFor;
                if (kf != null && string.IsNullOrWhiteSpace(kf.ItemName) && string.IsNullOrWhiteSpace(kf.QuestId))
                {
                    issues.Add(string.Format("[{0}] KillFor has neither ItemName nor QuestId.", i));
                    if (firstProblemIndex < 0) firstProblemIndex = i;
                    continue;
                }

                CmdAcceptQuest aq = cmd as CmdAcceptQuest;
                if (aq != null && (aq.Quest == null || aq.Quest.Id <= 0))
                {
                    issues.Add(string.Format("[{0}] AcceptQuest has an invalid Quest ID.", i));
                    if (firstProblemIndex < 0) firstProblemIndex = i;
                    continue;
                }

                CmdCompleteQuest cq = cmd as CmdCompleteQuest;
                if (cq != null && (cq.Quest == null || cq.Quest.Id <= 0))
                {
                    issues.Add(string.Format("[{0}] CompleteQuest has an invalid Quest ID.", i));
                    if (firstProblemIndex < 0) firstProblemIndex = i;
                }
            }

            if (issues.Count == 0)
            {
                string okMsg = string.Format("No issues found across {0} command(s)!", count);
                if (disabledCount > 0)
                    okMsg += string.Format("\n({0} command(s) currently disabled/skipped.)", disabledCount);
                lblEditFindStatus.Text = "Bot OK (" + count + " cmds)";
                MessageBox.Show(this, okMsg, "Bot Validator", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                if (firstProblemIndex >= 0 && firstProblemIndex < lstCommands.Items.Count)
                {
                    lstCommands.ClearSelected();
                    lstCommands.SelectedIndex = firstProblemIndex;
                    lstCommands.TopIndex = Math.Max(0, firstProblemIndex - 3);
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendFormat("Found {0} issue(s):\n\n", issues.Count);
                int showMax = Math.Min(15, issues.Count);
                for (int i = 0; i < showMax; i++)
                    sb.AppendLine("• " + issues[i]);
                if (issues.Count > showMax)
                    sb.AppendFormat("\n...and {0} more.", issues.Count - showMax);
                if (disabledCount > 0)
                    sb.AppendFormat("\n\n({0} command(s) currently disabled.)", disabledCount);

                lblEditFindStatus.Text = string.Format("{0} issue(s) found", issues.Count);
                MessageBox.Show(this, sb.ToString(), "Bot Validator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ============================================================
        // Undo / Redo & Command Actions
        // ============================================================

        private string CaptureCommandsSnapshot()
        {
            List<IBotCommand> cmds = lstCommands.Items.Cast<IBotCommand>().ToList();
            return JsonConvert.SerializeObject(cmds, _saveSerializerSettings);
        }

        private void PushUndoSnapshot()
        {
            if (_suppressUndoSnapshot) return;
            try
            {
                string snap = CaptureCommandsSnapshot();
                if (_cmdUndoStack.Count > 0 && _cmdUndoStack[_cmdUndoStack.Count - 1] == snap)
                    return;

                _cmdUndoStack.Add(snap);
                if (_cmdUndoStack.Count > MaxUndoHistory)
                    _cmdUndoStack.RemoveAt(0);
                _cmdRedoStack.Clear();
                UpdateUndoRedoButtons();
            }
            catch { }
        }

        private void ClearUndoHistory()
        {
            _cmdUndoStack.Clear();
            _cmdRedoStack.Clear();
            UpdateUndoRedoButtons();
        }

        private void RestoreCommandsSnapshot(string snapshotJson)
        {
            List<IBotCommand> restored = JsonConvert.DeserializeObject<List<IBotCommand>>(snapshotJson, _saveSerializerSettings);
            if (restored == null) return;

            _suppressUndoSnapshot = true;
            lstCommands.BeginUpdate();
            try
            {
                lstCommands.Items.Clear();
                if (restored.Count > 0)
                    lstCommands.Items.AddRange(restored.ToArray());
            }
            finally
            {
                lstCommands.EndUpdate();
                _suppressUndoSnapshot = false;
            }
            GetAllCommands<CmdLabel>(lbLabels);
            lstCommands.Invalidate();
        }

        private void UndoCommands()
        {
            if (_cmdUndoStack.Count == 0) return;
            try
            {
                string current = CaptureCommandsSnapshot();
                string prev = _cmdUndoStack[_cmdUndoStack.Count - 1];
                _cmdUndoStack.RemoveAt(_cmdUndoStack.Count - 1);

                _cmdRedoStack.Add(current);
                if (_cmdRedoStack.Count > MaxUndoHistory)
                    _cmdRedoStack.RemoveAt(0);

                RestoreCommandsSnapshot(prev);
                UpdateUndoRedoButtons();
                lblEditFindStatus.Text = "Undone";
            }
            catch { }
        }

        private void RedoCommands()
        {
            if (_cmdRedoStack.Count == 0) return;
            try
            {
                string current = CaptureCommandsSnapshot();
                string next = _cmdRedoStack[_cmdRedoStack.Count - 1];
                _cmdRedoStack.RemoveAt(_cmdRedoStack.Count - 1);

                _cmdUndoStack.Add(current);
                if (_cmdUndoStack.Count > MaxUndoHistory)
                    _cmdUndoStack.RemoveAt(0);

                RestoreCommandsSnapshot(next);
                UpdateUndoRedoButtons();
                lblEditFindStatus.Text = "Redone";
            }
            catch { }
        }

        private void UpdateUndoRedoButtons()
        {
            if (btnEditUndo != null)
            {
                btnEditUndo.Enabled = _cmdUndoStack.Count > 0;
                btnEditUndo.Text = _cmdUndoStack.Count > 0 ? ("Undo (" + _cmdUndoStack.Count + ")") : "Undo";
            }
            if (btnEditRedo != null)
            {
                btnEditRedo.Enabled = _cmdRedoStack.Count > 0;
                btnEditRedo.Text = _cmdRedoStack.Count > 0 ? ("Redo (" + _cmdRedoStack.Count + ")") : "Redo";
            }
        }

        private IBotCommand DeepCloneCommand(IBotCommand cmd)
        {
            if (cmd == null) return null;
            string json = JsonConvert.SerializeObject(cmd, _saveSerializerSettings);
            return (IBotCommand)JsonConvert.DeserializeObject(json, cmd.GetType(), _saveSerializerSettings);
        }

        private void DuplicateSelectedCommands()
        {
            if (lstCommands.SelectedIndices.Count == 0) return;

            List<int> indices = new List<int>();
            for (int i = 0; i < lstCommands.SelectedIndices.Count; i++)
                indices.Add(lstCommands.SelectedIndices[i]);
            indices.Sort();

            PushUndoSnapshot();

            int insertAt = indices[indices.Count - 1] + 1;
            List<IBotCommand> clones = new List<IBotCommand>();
            foreach (int idx in indices)
            {
                IBotCommand orig = lstCommands.Items[idx] as IBotCommand;
                if (orig != null)
                    clones.Add(DeepCloneCommand(orig));
            }

            lstCommands.BeginUpdate();
            try
            {
                lstCommands.ClearSelected();
                for (int i = 0; i < clones.Count; i++)
                {
                    lstCommands.Items.Insert(insertAt + i, clones[i]);
                    lstCommands.SetSelected(insertAt + i, true);
                }
            }
            finally
            {
                lstCommands.EndUpdate();
            }
            GetAllCommands<CmdLabel>(lbLabels);
        }

        private void ToggleDisableSelectedCommands()
        {
            if (lstCommands.SelectedIndices.Count == 0) return;

            List<int> indices = new List<int>();
            for (int i = 0; i < lstCommands.SelectedIndices.Count; i++)
                indices.Add(lstCommands.SelectedIndices[i]);

            PushUndoSnapshot();

            lstCommands.BeginUpdate();
            try
            {
                foreach (int idx in indices)
                {
                    IBotCommand cmd = lstCommands.Items[idx] as IBotCommand;
                    if (cmd == null) continue;

                    CmdBlank3 disabled = cmd as CmdBlank3;
                    if (disabled != null && disabled.IsDisabledCommand)
                    {
                        // Re-enable original command
                        try
                        {
                            IBotCommand restored = JsonConvert.DeserializeObject<IBotCommand>(disabled.DisabledCommandJson, _saveSerializerSettings);
                            if (restored != null)
                                lstCommands.Items[idx] = restored;
                        }
                        catch { }
                    }
                    else
                    {
                        // Disable command losslessly
                        string rawJson = JsonConvert.SerializeObject(cmd, _saveSerializerSettings);
                        string preview = cmd.ToString();
                        if (string.IsNullOrWhiteSpace(preview))
                            preview = cmd.GetType().Name.Replace("Cmd", "");

                        lstCommands.Items[idx] = new CmdBlank3
                        {
                            Text = "// " + preview,
                            Alpha = 180,
                            R = 135,
                            G = 138,
                            B = 152,
                            AlignLeft = true,
                            DisabledCommandJson = rawJson
                        };
                    }
                }

                lstCommands.ClearSelected();
                foreach (int idx in indices)
                {
                    if (idx >= 0 && idx < lstCommands.Items.Count)
                        lstCommands.SetSelected(idx, true);
                }
            }
            finally
            {
                lstCommands.EndUpdate();
                lstCommands.Invalidate();
            }

            GetAllCommands<CmdLabel>(lbLabels);
            LstCommands_EditTabSelectionChanged(lstCommands, EventArgs.Empty);
        }

        private void EditSelectedCommandRawJson()
        {
            int idx = lstCommands.SelectedIndex;
            if (idx < 0 || idx >= lstCommands.Items.Count) return;

            object obj = lstCommands.Items[idx];
            string json = JsonConvert.SerializeObject(obj, Formatting.Indented, _saveSerializerSettings);
            string modified = RawCommandEditor.Show(json);
            if (modified == null) return;

            try
            {
                IBotCommand item = (IBotCommand)JsonConvert.DeserializeObject(modified, obj.GetType(), _saveSerializerSettings);
                if (item == null) return;

                PushUndoSnapshot();
                lstCommands.Items[idx] = item;
                lstCommands.SelectedIndex = idx;
                GetAllCommands<CmdLabel>(lbLabels);
                lstCommands.Invalidate();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Invalid JSON: " + ex.Message, "Raw JSON Editor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MoveSelectedCommandsToIndex(int targetIndex)
        {
            if (lstCommands.SelectedIndices.Count == 0 || lstCommands.Items.Count <= 1) return;

            List<int> selectedIndices = new List<int>();
            for (int i = 0; i < lstCommands.SelectedIndices.Count; i++)
                selectedIndices.Add(lstCommands.SelectedIndices[i]);
            selectedIndices.Sort();

            List<object> moving = new List<object>();
            foreach (int idx in selectedIndices)
                moving.Add(lstCommands.Items[idx]);

            int remainingCount = lstCommands.Items.Count - moving.Count;
            int clampedTarget = targetIndex < 0 ? 0 : (targetIndex > remainingCount ? remainingCount : targetIndex);

            PushUndoSnapshot();

            lstCommands.BeginUpdate();
            try
            {
                for (int i = selectedIndices.Count - 1; i >= 0; i--)
                    lstCommands.Items.RemoveAt(selectedIndices[i]);

                lstCommands.ClearSelected();
                for (int i = 0; i < moving.Count; i++)
                {
                    lstCommands.Items.Insert(clampedTarget + i, moving[i]);
                    lstCommands.SetSelected(clampedTarget + i, true);
                }
                lstCommands.TopIndex = Math.Max(0, clampedTarget - 3);
            }
            finally
            {
                lstCommands.EndUpdate();
            }
        }

        private void CopySelectedCommandsJson()
        {
            if (lstCommands.SelectedIndices.Count == 0) return;
            try
            {
                Configuration items = new Configuration
                {
                    Commands = lstCommands.SelectedItems.Cast<IBotCommand>().ToList()
                };
                Clipboard.SetText(JsonConvert.SerializeObject(items, Formatting.Indented, _saveSerializerSettings));
                lblEditFindStatus.Text = string.Format("Copied {0} cmd(s) JSON", items.Commands.Count);
            }
            catch { }
        }

        private void CopySelectedCommandsText()
        {
            if (lstCommands.SelectedIndices.Count == 0) return;
            try
            {
                List<string> lines = new List<string>();
                for (int i = 0; i < lstCommands.SelectedItems.Count; i++)
                    lines.Add(lstCommands.SelectedItems[i].ToString());
                Clipboard.SetText(string.Join(Environment.NewLine, lines));
                lblEditFindStatus.Text = string.Format("Copied {0} line(s) text", lines.Count);
            }
            catch { }
        }

        private void PasteCommandsFromClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText()) return;
                string raw = Clipboard.GetText();
                Configuration config = JsonConvert.DeserializeObject<Configuration>(raw, _saveSerializerSettings);
                if (config == null || config.Commands == null || config.Commands.Count == 0)
                {
                    lblEditFindStatus.Text = "Clipboard has no commands";
                    return;
                }

                PushUndoSnapshot();

                int insertIndex = lstCommands.SelectedIndex >= 0 ? lstCommands.SelectedIndex + 1 : lstCommands.Items.Count;
                lstCommands.BeginUpdate();
                try
                {
                    lstCommands.ClearSelected();
                    for (int i = 0; i < config.Commands.Count; i++)
                    {
                        lstCommands.Items.Insert(insertIndex + i, config.Commands[i]);
                        lstCommands.SetSelected(insertIndex + i, true);
                    }
                }
                finally
                {
                    lstCommands.EndUpdate();
                }

                GetAllCommands<CmdLabel>(lbLabels);
                lblEditFindStatus.Text = string.Format("Pasted {0} cmd(s)", config.Commands.Count);
            }
            catch
            {
                lblEditFindStatus.Text = "Invalid command clipboard";
            }
        }
    }
}
