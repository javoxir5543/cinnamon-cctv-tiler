using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CctvTiler
{
    /// <summary>"New preset…" dialog: name plus one stacks row for window counts 2–9.</summary>
    internal sealed class NewPresetDialog : Form
    {
        public string PresetName { get; private set; }
        public Dictionary<int, string> RuleTexts { get; private set; }

        private readonly TextBox _name;
        private readonly Dictionary<int, TextBox> _rows = new Dictionary<int, TextBox>();
        private readonly Label _error;
        private readonly Button _create;

        public NewPresetDialog()
        {
            Text = L.T("New preset");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(540, 430);
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;

            Label nameLabel = new Label();
            nameLabel.Text = L.T("Preset name");
            nameLabel.AutoSize = true;
            nameLabel.Location = new Point(16, 14);
            nameLabel.ForeColor = Ui.DarkText;
            Controls.Add(nameLabel);

            _name = new TextBox();
            _name.Location = new Point(16, 38);
            _name.Size = new Size(508, 26);
            _name.HandleCreated += delegate { Win32.SetCueBanner(_name.Handle, L.T("for example: Grid 3 x 2")); };
            Controls.Add(_name);

            Label hint = new Label();
            hint.Text = L.T("Columns: how many windows stack in each column, e.g. 1, 2");
            hint.Font = new Font("Segoe UI", 8.5f);
            hint.ForeColor = Ui.GrayText;
            hint.Location = new Point(16, 68);
            hint.Size = new Size(508, 20);
            Controls.Add(hint);

            Preset defaults = TilerCore.EqualGridPreset();
            Dictionary<int, string> defaultTexts = new Dictionary<int, string>();
            foreach (Rule r in defaults.Rules)
                defaultTexts[r.Min] = string.Join(", ", r.Stacks);

            int y = 96;
            for (int count = 2; count <= 9; count++)
            {
                Label rowLabel = new Label();
                rowLabel.Text = L.F("%d windows", count);
                rowLabel.AutoSize = true;
                rowLabel.Location = new Point(16, y + 4);
                rowLabel.ForeColor = Ui.DarkText;
                Controls.Add(rowLabel);

                TextBox tb = new TextBox();
                tb.Location = new Point(112, y);
                tb.Size = new Size(412, 26);
                string def;
                if (defaultTexts.TryGetValue(count, out def)) tb.Text = def;
                _rows[count] = tb;
                Controls.Add(tb);
                y += 29;
            }

            _error = new Label();
            _error.Text = "";
            _error.ForeColor = Ui.Red;
            _error.Font = new Font("Segoe UI", 8.5f);
            _error.Location = new Point(16, 336);
            _error.Size = new Size(508, 34);
            Controls.Add(_error);

            Button cancel = Ui.FlatButton(L.T("Cancel"));
            cancel.BackColor = Ui.ButtonOff;
            cancel.ForeColor = Ui.DarkText;
            cancel.FlatAppearance.MouseOverBackColor = Ui.ButtonOffHover;
            cancel.Size = new Size(106, 32);
            cancel.Location = new Point(302, 384);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            _create = Ui.FlatButton(L.T("Create"));
            _create.BackColor = Ui.Green;
            _create.ForeColor = Color.White;
            _create.FlatAppearance.MouseOverBackColor = Ui.GreenHover;
            _create.Size = new Size(106, 32);
            _create.Location = new Point(418, 384);
            _create.Click += OnCreate;
            Controls.Add(_create);

            AcceptButton = _create;
            CancelButton = cancel;
            Shown += delegate { _name.Focus(); };
        }

        private void OnCreate(object sender, EventArgs e)
        {
            Dictionary<int, string> texts = new Dictionary<int, string>();
            foreach (KeyValuePair<int, TextBox> kv in _rows) texts[kv.Key] = kv.Value.Text;
            string code;
            if (!TilerCore.ValidateNewPreset(_name.Text, texts, out code))
            {
                if (code == "name") _error.Text = L.T("Enter a preset name.");
                else if (code == "row") _error.Text = L.T("Each row needs numbers from 1 to 4, e.g. 2, 2 (at most 20 columns).");
                else if (code == "rules") _error.Text = L.T("The 2-window row is required.");
                else _error.Text = L.T("Preset settings are corrupt; they were not changed.");
                return;
            }
            PresetName = _name.Text.Trim();
            RuleTexts = texts;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
