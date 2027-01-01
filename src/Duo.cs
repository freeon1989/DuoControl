using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class Enumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
	void Enum();
	void Default();
	void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out Device device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
	void Activate(ref Guid id, int ctx, IntPtr p, out Volume vol);
	void Props();
	void Id();
	void State(out int state);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume {
	void Register(VolumeCallback sink);
	void Unregister(VolumeCallback sink);
	void Count(out uint count);
	void SetDb();
	void Set(float value, ref Guid context);
	void GetDb();
	void Get(out float value);
	void ChannelDb();
	void Channel();
	void ReadDb();
	void ReadChannel();
	void SetMute(int mute, ref Guid context);
	void GetMute(out int mute);
}

[ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface VolumeCallback {
	void OnNotify(IntPtr notify);
}

[StructLayout(LayoutKind.Sequential)]
struct VolumeNotice {
	public Guid context;
	public int muted;
	public float master;
	public uint channels;
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
sealed class VolumeSink : VolumeCallback {
	readonly Duo owner;
	public VolumeSink(Duo owner) { this.owner = owner; }
	public void OnNotify(IntPtr notify) {
		try { owner.OnVolumeNotice(notify); } catch (Exception) { }
	}
}

partial class Duo : Form {
	internal static readonly Guid SelfContext = new Guid("7C2E9A41-6B18-4D55-9F0A-2E8C1B7D4A90");
	static EventWaitHandle wake;
	static string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuoControl");
	static string ini = Path.Combine(root, "level.txt");
	static string autoIni = Path.Combine(root, "autoapply.txt");
	static string logPath = Path.Combine(root, "log.txt");
	static string lockIni = Path.Combine(root, "lock.txt");
	const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
	static Color orange = Color.FromArgb(255, 83, 12), bg = Color.FromArgb(17, 18, 21), card = Color.FromArgb(32, 34, 39), soft = Color.FromArgb(181, 185, 196);
	static Image art;
	NotifyIcon tray = new NotifyIcon();
	Devices list;
	string endpointId;
	int level = -1, start = 20;
	bool muted, online, guide, drag, shotMode, autoApply = true, lockVolume, everOnline, restoring;
	int missCount, lockLevel = -1;
	DateTime absentSince;
	Button silence, help;
	DarkCheck boot, auto, hold;
	Device watchDevice;
	Volume watchVolume;
	VolumeSink sink;
	IntPtr keyHook;
	HookProc hookProc;
	Label status;
	System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

	const int UiWidth = 708;
	const int SliderLeft = 46, SliderWidth = 266, SliderY = 315;

	[STAThread]
	static void Main(string[] args) {
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(false);
		LoadArt();
		if (HasArg(args, "/screenshot")) {
			string dir = ArgValue(args, "/screenshot") ?? Path.Combine(Environment.CurrentDirectory, "docs");
			Environment.Exit(CaptureShots(dir));
			return;
		}
		bool first;
		wake = new EventWaitHandle(false, EventResetMode.AutoReset, "DuoControl_728E64F9", out first);
		if (!first) {
			if (args.Length == 0) wake.Set();
			return;
		}
		Duo f = new Duo(false);
		if (args.Length == 0) f.Show();
		Application.Run();
	}

	static bool HasArg(string[] args, string name) {
		foreach (string a in args) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
		return false;
	}

	static string ArgValue(string[] args, string name) {
		for (int i = 0; i < args.Length - 1; i++)
			if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && !args[i + 1].StartsWith("/"))
				return args[i + 1];
		return null;
	}

	static void LoadArt() {
		try {
			using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("dj-girl.jpg")) {
				if (s == null) return;
				using (Image tmp = Image.FromStream(s)) art = new Bitmap(tmp);
			}
		} catch (Exception) { art = null; }
	}

	static int CaptureShots(string dir) {
		try {
			Directory.CreateDirectory(dir);
			using (Duo f = new Duo(true)) {
				f.Show();
				f.Refresh();
				Application.DoEvents();
				Thread.Sleep(250);
				Application.DoEvents();
				SaveShot(f, Path.Combine(dir, "main.png"));
				using (Form fw = f.BuildFirmwareForm()) {
					fw.Show(f);
					fw.Refresh();
					Application.DoEvents();
					Thread.Sleep(250);
					Application.DoEvents();
					SaveShot(fw, Path.Combine(dir, "firmware.png"));
					fw.Close();
				}
				f.Close();
			}
			return 0;
		} catch (Exception ex) {
			try { File.WriteAllText(Path.Combine(dir, "screenshot-error.txt"), ex.ToString()); } catch (Exception) { }
			return 1;
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	struct RECT { public int Left, Top, Right, Bottom; }

	[DllImport("user32.dll")]
	static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

	[DllImport("user32.dll")]
	static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

	[DllImport("user32.dll")]
	static extern bool SetForegroundWindow(IntPtr hWnd);

	static void SaveShot(Form f, string path) {
		f.Activate();
		f.BringToFront();
		SetForegroundWindow(f.Handle);
		Application.DoEvents();
		Thread.Sleep(120);
		Application.DoEvents();
		RECT rect;
		if (GetWindowRect(f.Handle, out rect)) {
			int w = Math.Max(1, rect.Right - rect.Left);
			int h = Math.Max(1, rect.Bottom - rect.Top);
			using (Bitmap bmp = new Bitmap(w, h)) {
				bool printed = false;
				using (Graphics g = Graphics.FromImage(bmp)) {
					IntPtr hdc = g.GetHdc();
					try { printed = PrintWindow(f.Handle, hdc, 2); }
					finally { g.ReleaseHdc(hdc); }
				}
				if (!printed || ShotLooksBlank(bmp)) {
					using (Graphics g = Graphics.FromImage(bmp))
						g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(w, h));
				}
				if (!ShotLooksBlank(bmp)) {
					bmp.Save(path, ImageFormat.Png);
					File.WriteAllText(path + ".method.txt", printed ? "PrintWindow" : "CopyFromScreen");
					return;
				}
			}
		}
		using (Bitmap bmp = new Bitmap(Math.Max(1, f.Width), Math.Max(1, f.Height))) {
			f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
			bmp.Save(path, ImageFormat.Png);
			File.WriteAllText(path + ".method.txt", "DrawToBitmap");
		}
	}

	static bool ShotLooksBlank(Bitmap bmp) {
		int dark = 0, samples = 0;
		for (int y = 0; y < bmp.Height; y += Math.Max(1, bmp.Height / 12)) {
			for (int x = 0; x < bmp.Width; x += Math.Max(1, bmp.Width / 12)) {
				Color c = bmp.GetPixel(x, y);
				samples++;
				if (c.R < 8 && c.G < 8 && c.B < 8) dark++;
			}
		}
		return samples > 0 && dark * 10 >= samples * 9;
	}

	void OpenPanel() { Show(); WindowState = FormWindowState.Normal; Activate(); }

	Button Btn(string s, int x, int y, int width, Action action) {
		Button b = new Button {
			Text = s, Bounds = new Rectangle(x, y, width, 36),
			BackColor = Color.FromArgb(50, 53, 60), FlatStyle = FlatStyle.Flat,
			Cursor = Cursors.Hand, TabStop = true, ForeColor = Color.White
		};
		b.FlatAppearance.BorderSize = 0;
		b.Click += delegate { action(); };
		Controls.Add(b);
		return b;
	}

	public Duo() : this(false) { }

	public Duo(bool screenshot) {
		shotMode = screenshot;
		Text = "Quantum Duo  |  Управление звуком";
		try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { Icon = SystemIcons.Application; }
		AutoScaleMode = AutoScaleMode.None;
		ClientSize = new Size(1120, 630);
		StartPosition = FormStartPosition.CenterScreen;
		FormBorderStyle = FormBorderStyle.FixedSingle;
		MaximizeBox = false;
		DoubleBuffered = true;
		BackColor = bg;
		ForeColor = Color.White;
		Font = new Font("Segoe UI", 10, FontStyle.Bold, GraphicsUnit.Point);
		SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
		Dark.Attach(this);
		Directory.CreateDirectory(root);
		int n;
		if (File.Exists(ini) && int.TryParse(File.ReadAllText(ini).Trim(), out n)) start = Math.Max(0, Math.Min(100, n));
		if (File.Exists(autoIni) && File.ReadAllText(autoIni).Trim() == "0") autoApply = false;
		if (File.Exists(lockIni) && File.ReadAllText(lockIni).Trim() == "1") lockVolume = true;
		status = new Label {
			Bounds = new Rectangle(360, 22, 328, 36),
			TextAlign = ContentAlignment.MiddleRight,
			BackColor = Color.Transparent,
			ForeColor = soft
		};
		Controls.Add(status);
		silence = Btn("Выключить звук", 46, 360, 266, delegate { Audio(-2); });
		int x = 396;
		foreach (int i in new int[] { 10, 20, 35, 50 }) {
			int val = i;
			Btn(i + "%", x, 148, 65, delegate { Audio(val); });
			x += 73;
		}
		Btn("−", 396, 268, 51, delegate { Save(start - 5); });
		Btn("+", 629, 268, 51, delegate { Save(start + 5); });
		Btn("Применить сейчас", 396, 314, 284, delegate { Audio(start); }).BackColor = Color.FromArgb(207, 61, 0);
		boot = new DarkCheck {
			Text = "Запускать вместе с Windows",
			Bounds = new Rectangle(396, 362, 287, 32),
			Font = Font
		};
		boot.Checked = RunValuePresent();
		boot.CheckedChanged += delegate { SetAutostart(boot.Checked); };
		Controls.Add(boot);
		auto = new DarkCheck {
			Text = "Автогромкость при подключении",
			Bounds = new Rectangle(396, 396, 292, 32),
			Font = Font,
			Checked = autoApply
		};
		auto.CheckedChanged += delegate {
			autoApply = auto.Checked;
			try { File.WriteAllText(autoIni, autoApply ? "1" : "0"); } catch (Exception) { }
		};
		Controls.Add(auto);
		hold = new DarkCheck {
			Text = "Удерживать выбранную громкость",
			Bounds = new Rectangle(396, 430, 292, 32),
			Font = Font,
			Checked = lockVolume
		};
		hold.CheckedChanged += delegate {
			lockVolume = hold.Checked;
			if (lockVolume && level >= 0) lockLevel = level;
			try { File.WriteAllText(lockIni, lockVolume ? "1" : "0"); } catch (Exception) { }
			LogLine("lock " + (lockVolume ? "on" : "off") + " level=" + lockLevel);
		};
		Controls.Add(hold);
		help = Btn("Подсветка и сон", 24, 548, 160, Toggle);
		Btn("Микшер Windows", 192, 548, 150, delegate { OpenUri("ms-settings:apps-volume"); });
		Btn("Настройки звука", 350, 548, 150, delegate { OpenUri("ms-settings:sound"); });
		Btn("Прошивка", 508, 548, 176, Firmware).BackColor = Color.FromArgb(207, 61, 0);
		if (!shotMode) {
			tray.Icon = Icon;
			tray.Visible = true;
			tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenPanel(); };
			var menu = new ContextMenuStrip();
			menu.Items.Add("Открыть Quantum Duo", null, delegate { OpenPanel(); });
			menu.Items.Add("Звук вкл. / выкл.", null, delegate { Audio(-2); });
			menu.Items.Add("Выход", null, delegate { tray.Visible = false; tray.Dispose(); Application.Exit(); });
			Dark.StyleMenu(menu);
			tray.ContextMenuStrip = menu;
			FormClosing += delegate(object o, FormClosingEventArgs e) {
				if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
				else { tray.Visible = false; tray.Dispose(); }
			};
			timer.Interval = 600;
			timer.Tick += delegate { if (wake != null && wake.WaitOne(0)) OpenPanel(); Audio(-1); };
			timer.Start();
			StartKeyHook();
			FormClosed += delegate { StopWatch(); StopKeyHook(); };
		}
		Audio(-1);
	}

	static bool RunValuePresent() {
		try {
			using (var k = Registry.CurrentUser.OpenSubKey(run))
				return k != null && k.GetValue("DuoControl") != null;
		} catch (Exception) { return false; }
	}

	static void SetAutostart(bool enabled) {
		try {
			using (var k = Registry.CurrentUser.OpenSubKey(run, true) ?? Registry.CurrentUser.CreateSubKey(run)) {
				if (k == null) return;
				if (enabled) k.SetValue("DuoControl", "\"" + Application.ExecutablePath + "\" /tray");
				else k.DeleteValue("DuoControl", false);
			}
		} catch (Exception) { }
	}

	static void OpenUri(string uri) {
		try { Process.Start(uri); }
		catch (Exception ex) { Dark.Alert(null, ex.Message, "Quantum Duo"); }
	}

	void Toggle() {
		guide = !guide;
		foreach (Control c in Controls)
			if (c.Top >= 100 && c.Top < 520) c.Visible = !guide;
		help.Text = guide ? "←  К громкости" : "Подсветка и сон";
		Invalidate();
	}

	void Save(int n) {
		start = Math.Max(0, Math.Min(100, n));
		try { File.WriteAllText(ini, start.ToString()); } catch (Exception) { }
		Invalidate();
	}

	static string ReadProp(RegistryKey props, string name) {
		if (props == null) return "";
		object v = props.GetValue(name);
		string s = v as string;
		if (s != null) return s;
		byte[] raw = v as byte[];
		if (raw == null || raw.Length < 4) return "";
		try {
			string uni = System.Text.Encoding.Unicode.GetString(raw).TrimEnd('\0');
			if (uni.IndexOf('\0') < 0 && uni.Length > 0) return uni;
		} catch (Exception) { }
		return "";
	}

	static int ReadState(RegistryKey dev) {
		object st = dev.GetValue("DeviceState");
		if (st is int) return (int)st;
		if (st is uint) return unchecked((int)(uint)st);
		return 0;
	}

	static bool EndpointListed(string id) {
		if (string.IsNullOrEmpty(id)) return false;
		int dot = id.LastIndexOf('.');
		if (dot < 0 || dot + 1 >= id.Length) return false;
		try {
			using (var dev = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + id.Substring(dot + 1)))
				return dev != null;
		} catch (Exception) { return false; }
	}

	static string FindEndpointId() {
		try {
			using (var render = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render")) {
				if (render == null) return null;
				string best = null;
				int bestScore = int.MinValue;
				foreach (string guid in render.GetSubKeyNames()) {
					using (var dev = render.OpenSubKey(guid)) {
						if (dev == null) continue;
						string name;
						using (var props = dev.OpenSubKey("Properties")) {
							name = ReadProp(props, "{a45c254e-df1c-4efd-8020-67d146a850e0},2") + " "
								+ ReadProp(props, "{a45c254e-df1c-4efd-8020-67d146a850e0},14") + " "
								+ ReadProp(props, "{b3f8fa53-0004-438e-9003-51a46e139bfc},6");
						}
						if (name.IndexOf("Quantum Duo", StringComparison.OrdinalIgnoreCase) < 0) continue;
						int state = ReadState(dev);
						int score = (state & 1) != 0 ? 100 : 0;
						if (name.IndexOf("Speaker", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Динамик", StringComparison.OrdinalIgnoreCase) >= 0)
							score += 20;
						if (score > bestScore) {
							bestScore = score;
							best = "{0.0.0.00000000}." + guid;
						}
					}
				}
				return best;
			}
		} catch (Exception) { return null; }
	}

	static readonly object logLock = new object();

	static void LogLine(string text) {
		try {
			lock (logLock) {
				Directory.CreateDirectory(root);
				File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + text + Environment.NewLine);
				var info = new FileInfo(logPath);
				if (info.Exists && info.Length > 256 * 1024) {
					string[] lines = File.ReadAllLines(logPath);
					int keep = Math.Min(lines.Length, 400);
					string[] tail = new string[keep];
					Array.Copy(lines, lines.Length - keep, tail, 0, keep);
					File.WriteAllLines(logPath, tail);
				}
			}
		} catch (Exception) { }
	}

	static void LogVolume(string reason, int value) {
		LogLine("set " + value + "% reason=" + reason + " self=yes context=" + SelfContext.ToString("B"));
	}

	internal void OnVolumeNotice(IntPtr notify) {
		if (notify == IntPtr.Zero) return;
		VolumeNotice data = (VolumeNotice)Marshal.PtrToStructure(notify, typeof(VolumeNotice));
		int next = (int)Math.Round(data.master * 100);
		int prev = level;
		bool self = data.context == SelfContext;
		LogLine("change " + prev + "% -> " + next + "% mute=" + (data.muted != 0 ? 1 : 0) + " self=" + (self ? "yes" : "no") + " context=" + data.context.ToString("B"));
		level = next;
		muted = data.muted != 0;
		if (!self && lockVolume && !restoring && lockLevel >= 0 && next != lockLevel) {
			restoring = true;
			try {
				if (IsHandleCreated) BeginInvoke(new Action(delegate {
					try { Audio(lockLevel); LogLine("lock restore " + next + "% -> " + lockLevel + "%"); }
					finally { restoring = false; }
				}));
				else restoring = false;
			} catch (Exception) { restoring = false; }
		}
		if (IsHandleCreated) BeginInvoke(new Action(delegate { Invalidate(); }));
	}

	void EnsureWatch(Device d, Volume v) {
		if (watchVolume != null && endpointId != null) return;
		StopWatch();
		watchDevice = d;
		watchVolume = v;
		sink = new VolumeSink(this);
		watchVolume.Register(sink);
		LogLine("watch endpoint ready");
	}

	void StopWatch() {
		try { if (watchVolume != null && sink != null) watchVolume.Unregister(sink); } catch (Exception) { }
		if (watchVolume != null) { try { Marshal.ReleaseComObject(watchVolume); } catch (Exception) { } }
		if (watchDevice != null) { try { Marshal.ReleaseComObject(watchDevice); } catch (Exception) { } }
		watchVolume = null;
		watchDevice = null;
		sink = null;
	}

	delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll")]
	static extern IntPtr SetWindowsHookEx(int idHook, HookProc proc, IntPtr module, uint threadId);

	[DllImport("user32.dll")]
	static extern bool UnhookWindowsHookEx(IntPtr hook);

	[DllImport("user32.dll")]
	static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

	[StructLayout(LayoutKind.Sequential)]
	struct KeyInfo { public uint vk; public uint scan; public uint flags; public uint time; public IntPtr extra; }

	void StartKeyHook() {
		hookProc = OnKey;
		keyHook = SetWindowsHookEx(13, hookProc, IntPtr.Zero, 0);
		if (keyHook == IntPtr.Zero) LogLine("hid volume hook unavailable");
	}

	void StopKeyHook() {
		if (keyHook != IntPtr.Zero) { UnhookWindowsHookEx(keyHook); keyHook = IntPtr.Zero; }
	}

	IntPtr OnKey(int nCode, IntPtr wParam, IntPtr lParam) {
		if (nCode >= 0 && (wParam == (IntPtr)0x100 || wParam == (IntPtr)0x104)) {
			KeyInfo info = (KeyInfo)Marshal.PtrToStructure(lParam, typeof(KeyInfo));
			if (info.vk == 0xAF) LogLine("hid volume-up");
			else if (info.vk == 0xAE) LogLine("hid volume-down");
			else if (info.vk == 0xAD) LogLine("hid volume-mute");
		}
		return CallNextHookEx(keyHook, nCode, wParam, lParam);
	}

	void NoteMiss() {
		missCount++;
		if (missCount < 5) return;
		online = false;
		if (absentSince == DateTime.MinValue) absentSince = DateTime.UtcNow;
		StopWatch();
		endpointId = null;
		if (list != null) { try { Marshal.ReleaseComObject(list); } catch (Exception) { } list = null; }
	}

	void Audio(int cmd) {
		Device d = null;
		Volume v = null;
		bool was = online;
		int prev = level;
		bool m = muted;
		bool reached = false;
		bool keep = false;
		try {
			if (watchVolume != null && watchDevice != null) {
				d = watchDevice;
				v = watchVolume;
				keep = true;
			} else {
				if (list == null) list = (Devices)new Enumerator();
				if (!EndpointListed(endpointId)) endpointId = FindEndpointId();
				if (string.IsNullOrEmpty(endpointId)) throw new COMException();
				list.GetDevice(endpointId, out d);
			}
			int state;
			d.State(out state);
			if (state != 1) throw new COMException();
			if (v == null) {
				Guid iid = typeof(Volume).GUID;
				d.Activate(ref iid, 23, IntPtr.Zero, out v);
			}
			if (!shotMode && watchVolume == null) {
				EnsureWatch(d, v);
				keep = true;
			}
			Guid ctx = SelfContext;
			string reason = null;
			if (cmd == -1 && autoApply) {
				if (!everOnline) { cmd = start; reason = "startup"; }
				else if (!online && absentSince != DateTime.MinValue && DateTime.UtcNow - absentSince >= TimeSpan.FromSeconds(3)) {
					cmd = start;
					reason = "reconnect";
				}
			} else if (cmd >= 0) reason = restoring ? "lock" : "user";
			int mute;
			v.GetMute(out mute);
			if (cmd == -2) {
				mute = 1 - mute;
				v.SetMute(mute, ref ctx);
				LogVolume(mute != 0 ? "mute-on" : "mute-off", level < 0 ? 0 : level);
			}
			if (cmd >= 0) {
				v.Set(cmd / 100f, ref ctx);
				LogVolume(reason ?? "user", cmd);
				if (lockVolume && !restoring) lockLevel = cmd;
			}
			float value;
			v.Get(out value);
			level = (int)Math.Round(value * 100);
			muted = mute != 0;
			if (lockVolume && lockLevel < 0) lockLevel = level;
			online = true;
			everOnline = true;
			missCount = 0;
			absentSince = DateTime.MinValue;
			reached = true;
		} catch (Exception) {
			if (keep) StopWatch();
			NoteMiss();
		} finally {
			if (!keep) {
				if (v != null) Marshal.ReleaseComObject(v);
				if (d != null) Marshal.ReleaseComObject(d);
			}
		}
		if (!reached && was == online && status.Text != "") return;
		if (was == online && prev == level && m == muted && status.Text != "") return;
		status.Text = online ? "●   USB   /   Подключено" : "○   USB   /   Нет подключения";
		status.ForeColor = online ? Color.FromArgb(97, 226, 168) : soft;
		silence.Text = muted ? "Включить звук" : "Выключить звук";
		silence.Enabled = online;
		if (!shotMode) tray.Text = "Quantum Duo  •  " + (online ? (muted ? "Без звука" : level + "%") : "Нет подключения");
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e) {
		base.OnMouseDown(e);
		if (!guide && online && e.Button == MouseButtons.Left && new Rectangle(36, 294, 286, 42).Contains(e.Location)) {
			Capture = drag = true;
			Slide(e.X);
		}
	}

	void Slide(int x) { Audio(Math.Min(100, Math.Max(0, (int)Math.Round((x - SliderLeft) * 100.0 / SliderWidth)))); }

	protected override void OnMouseMove(MouseEventArgs e) {
		base.OnMouseMove(e);
		if (drag && Capture) Slide(e.X);
	}

	protected override void OnMouseUp(MouseEventArgs e) {
		base.OnMouseUp(e);
		Capture = drag = false;
	}

	protected override void OnMouseWheel(MouseEventArgs e) {
		if (!guide && online && e.X < 340) Audio(Math.Max(0, Math.Min(100, level + Math.Sign(e.Delta) * 2)));
	}

	internal static void PaintArt(Graphics g, Rectangle dest, bool cropRight) {
		g.Clear(bg);
		if (art == null) return;
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		g.PixelOffsetMode = PixelOffsetMode.HighQuality;
		if (!cropRight) {
			g.DrawImage(art, dest);
			return;
		}
		int srcW = art.Width * 48 / 100;
		int srcX = art.Width - srcW;
		g.DrawImage(art, dest, new Rectangle(srcX, 0, srcW, art.Height), GraphicsUnit.Pixel);
	}

	internal static void PaintReadabilityFade(Graphics g, Rectangle dest, int fadeWidth) {
		using (var br = new LinearGradientBrush(
			new Rectangle(dest.X, dest.Y, Math.Max(1, fadeWidth), dest.Height),
			Color.FromArgb(236, bg), Color.FromArgb(20, bg), LinearGradientMode.Horizontal)) {
			g.FillRectangle(br, dest.X, dest.Y, fadeWidth, dest.Height);
		}
	}

	void LabelAt(Graphics g, string s, int x, int y, int width, int h, int size, Color color, bool center = false, bool bold = true) {
		using (Font f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			TextRenderer.DrawText(g, s, f, new Rectangle(x, y, width, h), color,
				TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
	}

	protected override void OnPaint(PaintEventArgs e) {
		var g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		PaintArt(g, ClientRectangle, false);
		PaintReadabilityFade(g, ClientRectangle, 820);
		Color white = Color.White;
		using (var b = new SolidBrush(orange)) g.FillRectangle(b, 24, 17, 54, 54);
		LabelAt(g, "JBL", 24, 17, 54, 54, 23, white, true);
		LabelAt(g, "QUANTUM DUO", 95, 16, 250, 36, 26, white);
		LabelAt(g, "НЕОФИЦИАЛЬНАЯ ПАНЕЛЬ", 96, 51, 280, 18, 11, soft);
		using (var b = new SolidBrush(Color.FromArgb(214, card))) {
			g.FillRectangle(b, 24, 89, guide ? 660 : 310, 430);
			if (!guide) g.FillRectangle(b, 354, 89, 346, 430);
		}
		if (guide) {
			LabelAt(g, "Управление на правой колонке", 48, 106, 610, 38, 23, white);
			string[] rows = { "Подсветка", "Цвет", "Объёмный звук", "Автосон" };
			string[] tips = {
				"Кнопка эффекта переключает режимы подсветки.",
				"Используйте кнопки выбора цвета.",
				"Нажмите кнопку Surround для включения или отключения.",
				"Зажмите эффект подсветки и правую кнопку цвета"
			};
			for (int i = 0; i < 4; i++) {
				LabelAt(g, rows[i], 48, 168 + i * 52, 153, 30, 15, orange);
				LabelAt(g, tips[i], 201, 168 + i * 52, 460, 30, 15, white, false, false);
			}
			LabelAt(g, "более чем на 10 секунд. Повторное нажатие вернёт таймер.", 201, 360, 460, 25, 15, white, false, false);
			LabelAt(g, "Управление этими функциями через USB не подтверждено.", 48, 430, 620, 27, 15, soft, false, false);
			return;
		}
		using (Pen p = new Pen(Color.FromArgb(59, 62, 70), 12)) {
			p.StartCap = p.EndCap = LineCap.Round;
			g.DrawArc(p, 92, 119, 174, 174, 140, 260);
			p.Color = muted ? soft : orange;
			if (online && level > 0) g.DrawArc(p, 92, 119, 174, 174, 140, 2.6f * level);
		}
		LabelAt(g, online ? level + "%" : "—", 42, 163, 274, 72, 49, white, true);
		LabelAt(g, muted ? "БЕЗ ЗВУКА" : "ГРОМКОСТЬ", 42, 233, 274, 21, 12, soft, true);
		int px = SliderLeft + (online ? level : 0) * SliderWidth / 100;
		using (Pen p = new Pen(Color.FromArgb(72, 75, 82), 5)) {
			g.DrawLine(p, SliderLeft, SliderY, SliderLeft + SliderWidth, SliderY);
			p.Color = orange;
			g.DrawLine(p, SliderLeft, SliderY, px, SliderY);
		}
		g.FillEllipse(Brushes.White, px - 8, SliderY - 8, 16, 16);
		LabelAt(g, "Быстрый выбор", 396, 103, 288, 36, 20, white);
		LabelAt(g, "Громкость по умолчанию", 396, 214, 294, 28, 19, white);
		LabelAt(g, "При запуске и подключении USB", 396, 242, 299, 21, 14, soft, false, false);
		LabelAt(g, start + "%", 449, 265, 178, 40, 27, orange, true);
	}

	protected override void Dispose(bool disposing) {
		if (disposing) {
			timer.Stop();
			timer.Dispose();
			StopWatch();
			StopKeyHook();
			if (tray != null) { tray.Visible = false; tray.Dispose(); }
		}
		base.Dispose(disposing);
	}
}
