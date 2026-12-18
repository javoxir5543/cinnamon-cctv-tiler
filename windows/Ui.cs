using System;
using System.Drawing;
using System.Windows.Forms;

namespace CctvTiler
{
    internal static class Ui
    {
        public static readonly Color Green = Color.FromArgb(46, 125, 50);
        public static readonly Color GreenHover = Color.FromArgb(56, 142, 60);
        public static readonly Color Red = Color.FromArgb(198, 40, 40);
        public static readonly Color GrayText = Color.FromArgb(105, 110, 118);
        public static readonly Color DarkText = Color.FromArgb(32, 36, 42);
        public static readonly Color CardBack = Color.FromArgb(244, 246, 248);
        public static readonly Color ButtonOff = Color.FromArgb(222, 226, 231);
        public static readonly Color ButtonOffHover = Color.FromArgb(208, 213, 219);

        public static Button FlatButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            b.TabStop = true;
            return b;
        }

        public static void StyleOnOff(Button b, bool on, bool big)
        {
            b.BackColor = on ? Green : ButtonOff;
            b.ForeColor = on ? Color.White : DarkText;
            b.FlatAppearance.MouseOverBackColor = on ? GreenHover : ButtonOffHover;
            b.FlatAppearance.MouseDownBackColor = on ? Color.FromArgb(27, 94, 32) : Color.FromArgb(190, 196, 202);
            if (big && (Math.Abs(b.Font.Size - 11f) > 0.01f || !b.Font.Bold))
                b.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        }

        public static Label MakeLabel(string text, float size, bool bold, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            return l;
        }

        public static int MeasureHeight(string text, Font font, int width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Size sz = TextRenderer.MeasureText(text, font, new Size(Math.Max(20, width), 10000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            return sz.Height + 2;
        }

        public static Icon LoadAppIcon()
        {
            try
            {
                System.IO.Stream s = typeof(Ui).Assembly.GetManifestResourceStream("cctv-tiler.ico");
                if (s != null) return new Icon(s);
            }
            catch
            {
                // fall back to the system icon below
            }
            return SystemIcons.Application;
        }
    }
}
