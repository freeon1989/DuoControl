using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Dark {
	public static readonly Color Bg = Color.FromArgb(17, 18, 21);
	public static readonly Color Card = Color.FromArgb(32, 34, 39);
	public static readonly Color Soft = Color.FromArgb(181, 185, 196);
	public static readonly Color Orange = Color.FromArgb(255, 83, 12);
	public static readonly Color Line = Color.FromArgb(50, 53, 60);

	const int DwmwaUseImmersiveDarkMode = 20;
	const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
	const int DwmwaBorderColor = 34;
	const int DwmwaCaptionColor = 35;
	const int DwmwaTextColor = 36;

	[DllImport("dwmapi.dll")]
	static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

	public static int ColorRef(Color c) {
		return c.R | (c.G << 8) | (c.B << 16);
	}

	public static void Apply(IntPtr hwnd) {
		if (hwnd == IntPtr.Zero) return;
		try {
			int on = 1;
			if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref on, 4) != 0)
				DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref on, 4);
			int caption = ColorRef(Bg);
			int text = ColorRef(Color.White);
			DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref caption, 4);
			DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref caption, 4);
			DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref text, 4);
		} catch (Exception) { }
		try { SetWindowTheme(hwnd, "DarkMode_Explorer", null); } catch (Exception) { }
	}

	public static void Attach(Form form) {
		if (form == null) return;
		form.HandleCreated += delegate { Apply(form.Handle); };
		form.Shown += delegate { Apply(form.Handle); };
		if (form.IsHandleCreated) Apply(form.Handle);
	}

	public static void StyleMenu(ContextMenuStrip menu) {
		if (menu == null) return;
		menu.Renderer = new DarkMenuRenderer();
		menu.BackColor = Bg;
		menu.ForeColor = Color.White;
		menu.ShowImageMargin = false;
		menu.RenderMode = ToolStripRenderMode.Professional;
		foreach (ToolStripItem item in menu.Items) {
			item.BackColor = Bg;
			item.ForeColor = Color.White;
		}
		menu.HandleCreated += delegate { Apply(menu.Handle); };
	}

	public static void Alert(IWin32Window owner, string text, string caption) {
		Show(owner, text, caption, false);
	}

	public static bool Confirm(IWin32Window owner, string text, string caption) {
		return Show(owner, text, caption, true) == DialogResult.Yes;
	}

	static DialogResult Show(IWin32Window owner, string text, string caption, bool yesNo) {
		using (var f = new Form {
			Text = caption,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false,
			BackColor = Bg,
			ForeColor = Color.White,
			Font = new Font("Segoe UI", 10, FontStyle.Regular, GraphicsUnit.Point),
			ClientSize = new Size(520, 210)
		}) {
			Attach(f);
			var body = new Label {
				Text = text,
				Bounds = new Rectangle(22, 22, 476, 120),
				ForeColor = Color.White,
				BackColor = Color.Transparent
			};
			f.Controls.Add(body);
			if (yesNo) {
				f.Controls.Add(DlgBtn("Нет", 292, 156, 100, DialogResult.No, Card));
				f.Controls.Add(DlgBtn("Да", 400, 156, 98, DialogResult.Yes, Color.FromArgb(207, 61, 0)));
				f.CancelButton = (Button)f.Controls[f.Controls.Count - 2];
			} else {
				f.Controls.Add(DlgBtn("OK", 400, 156, 98, DialogResult.OK, Color.FromArgb(207, 61, 0)));
				f.AcceptButton = (Button)f.Controls[f.Controls.Count - 1];
			}
			return owner == null ? f.ShowDialog() : f.ShowDialog(owner);
		}
	}

	static Button DlgBtn(string text, int x, int y, int w, DialogResult result, Color back) {
		var b = new Button {
			Text = text,
			Bounds = new Rectangle(x, y, w, 34),
			DialogResult = result,
			FlatStyle = FlatStyle.Flat,
			BackColor = back,
			ForeColor = Color.White,
			Cursor = Cursors.Hand
		};
		b.FlatAppearance.BorderSize = 0;
		return b;
	}
}

sealed class DarkCheck : CheckBox {
	public DarkCheck() {
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		FlatStyle = FlatStyle.Flat;
		ForeColor = Color.White;
		BackColor = Color.FromArgb(28, 30, 34);
		Cursor = Cursors.Hand;
	}

	protected override void OnPaint(PaintEventArgs e) {
		e.Graphics.Clear(BackColor);
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int box = 16;
		int y = Math.Max(0, (Height - box) / 2);
		var rect = new Rectangle(1, y, box, box);
		using (var fill = new SolidBrush(Color.FromArgb(40, 42, 48))) e.Graphics.FillRectangle(fill, rect);
		using (var pen = new Pen(Dark.Soft)) e.Graphics.DrawRectangle(pen, rect);
		if (Checked) {
			using (var mark = new SolidBrush(Dark.Orange)) e.Graphics.FillRectangle(mark, rect.X + 4, rect.Y + 4, 9, 9);
		}
		TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(24, 0, Width - 24, Height), ForeColor,
			TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
	}
}

sealed class DarkMenuRenderer : ToolStripProfessionalRenderer {
	public DarkMenuRenderer() : base(new DarkMenuColors()) { }

	protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
		e.TextColor = e.Item.Selected ? Color.White : Color.FromArgb(230, 232, 236);
		base.OnRenderItemText(e);
	}

	protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
		using (var pen = new Pen(Dark.Line))
			e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
	}
}

sealed class DarkMenuColors : ProfessionalColorTable {
	public override Color MenuBorder { get { return Dark.Line; } }
	public override Color MenuItemBorder { get { return Dark.Line; } }
	public override Color MenuItemSelected { get { return Color.FromArgb(50, 53, 60); } }
	public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(50, 53, 60); } }
	public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(50, 53, 60); } }
	public override Color MenuItemPressedGradientBegin { get { return Dark.Card; } }
	public override Color MenuItemPressedGradientEnd { get { return Dark.Card; } }
	public override Color ToolStripDropDownBackground { get { return Dark.Bg; } }
	public override Color ImageMarginGradientBegin { get { return Dark.Bg; } }
	public override Color ImageMarginGradientMiddle { get { return Dark.Bg; } }
	public override Color ImageMarginGradientEnd { get { return Dark.Bg; } }
	public override Color SeparatorDark { get { return Dark.Line; } }
	public override Color SeparatorLight { get { return Dark.Line; } }
	public override Color CheckBackground { get { return Dark.Orange; } }
	public override Color CheckSelectedBackground { get { return Dark.Orange; } }
}
