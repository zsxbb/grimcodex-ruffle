using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace Grimoire.UI
{
    internal sealed class SkuaOptionsForm : GrimDarkForm
    {
        private readonly JArray fields;
        private readonly List<Control> inputs = new List<Control>();
        private readonly Label note = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        internal string[] Values { get; private set; }

        internal SkuaOptionsForm(string title, JArray fields)
        {
            this.fields = fields;
            Text = "Skua  ·  Script options";
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true;
            MinimizeBox = false;
            MinimumSize = new Size(460, 340);
            ClientSize = new Size(590, Math.Min(580, 162 + fields.Count * 47));
            var outer = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 36, 0, 58, 40 })
                outer.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            outer.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = fields.Count };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
            scroll.Controls.Add(grid);
            outer.Controls.Add(scroll, 0, 1);
            outer.Controls.Add(note, 0, 2);
            for (int i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                string label = (string)field["label"];
                if (string.IsNullOrWhiteSpace(label)) label = (string)field["key"];
                string value = (string)field["value"] ?? "";
                string hint = (string)field["hint"] ?? label;
                var caption = new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true, UseMnemonic = false };
                Control input;
                if (field["choices"] is JArray choices)
                {
                    var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
                    box.Items.AddRange(choices.Values<string>().ToArray());
                    box.SelectedItem = value;
                    input = box;
                }
                else if ((string)field["kind"] == "Boolean")
                    input = new CheckBox { Checked = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase), AutoSize = true };
                else input = new TextBox { Text = value };
                input.AccessibleName = label;
                input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                input.BackColor = Color.FromArgb(44, 45, 50);
                input.ForeColor = Color.WhiteSmoke;
                input.Enter += (s,e) => note.Text = hint;
                input.MouseEnter += (s,e) => note.Text = hint;
                caption.MouseEnter += (s,e) => note.Text = hint;
                caption.Click += (s,e) => input.Focus();
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
                grid.Controls.Add(caption, 0, i);
                grid.Controls.Add(input, 1, i);
                inputs.Add(input);
            }
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false };
            var start = new Button { Text = "Start", Size = new Size(100, 28) };
            var cancel = new Button { Text = "Cancel", Size = start.Size, DialogResult = DialogResult.Cancel };
            start.Click += (s,e) => Confirm();
            buttons.Controls.AddRange(new Control[] { start, cancel });
            outer.Controls.Add(buttons, 0, 3);
            Controls.Add(outer);
            AcceptButton = start;
            CancelButton = cancel;
        }

        private void Confirm()
        {
            var values = new string[inputs.Count];
            bool forge = false, selected = false;
            for (int i = 0; i < inputs.Count; i++)
            {
                var input = inputs[i];
                string value = input is CheckBox check ? check.Checked.ToString() : input.Text;
                if ((input is ComboBox combo && combo.SelectedIndex < 0) ||
                    ((string)fields[i]["kind"] == "Int32" && !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
                {
                    input.Focus();
                    note.Text = "Choose a valid value for " + input.AccessibleName;
                    return;
                }
                if (((string)fields[i]["key"]).StartsWith("ForgeQuest", StringComparison.Ordinal))
                {
                    forge = true;
                    selected |= value != "None";
                }
                values[i] = value;
            }
            if (forge && !selected) { note.Text = "Choose at least one Weapon, Cape or Helm enhancement."; return; }
            Values = values;
            DialogResult = DialogResult.OK;
        }
    }
}
