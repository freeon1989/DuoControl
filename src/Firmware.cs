using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Duo {
	const string url = "https://support.jbl.com/gb/en/howto/quantum-duo-software-update-release-notes-emea/000036883.html";
	const string firmwareUrl = "https://harman.widen.net/s/zxh7fcbqw5/firmware_update_jbl-quantum_duo_v46";
	const string digest = "C280AA3C5249543C0148876799C505803F1B102EB316D2F1A0A8C7BB32CFDD54";
	static string package = Path.Combine(Application.StartupPath, "JBL-Quantum-Duo-V46.zip");

	public static Stream Verified() {
		var f = File.OpenRead(package);
		try {
			using (var h = SHA256.Create()) {
				string hex = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
				if (!string.Equals(hex, digest, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("Ошибка SHA-256");
			}
			f.Position = 0;
			return f;
		} catch {
			f.Dispose();
			throw;
		}
	}

	public static string Prepare() {
		string dir = Path.Combine(root, "JBL-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		string fullDir = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
		using (var f = Verified())
		using (var zip = new ZipArchive(f, ZipArchiveMode.Read)) {
			foreach (ZipArchiveEntry entry in zip.Entries) {
				if (string.IsNullOrEmpty(entry.Name)) continue;
				string dest = Path.GetFullPath(Path.Combine(dir, entry.FullName));
				if (!dest.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("Некорректный путь в архиве");
				Directory.CreateDirectory(Path.GetDirectoryName(dest));
				entry.ExtractToFile(dest, true);
			}
		}
		string path = Path.Combine(dir, "JBL_Quantum_Duo_CR_V46_release_" + (Environment.Is64BitOperatingSystem ? "x64" : "x86") + "_20220708.exe");
		if (!File.Exists(path)) throw new FileNotFoundException();
		return path;
	}

	public static string Latest() {
		ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
		try {
			var r = (HttpWebRequest)WebRequest.Create(url);
			r.Timeout = 9000;
			r.ReadWriteTimeout = 9000;
			r.UserAgent = "DuoControl/1.0";
			r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			using (var response = r.GetResponse())
			using (var sr = new StreamReader(response.GetResponseStream())) {
				string html = WebUtility.HtmlDecode(Regex.Replace(sr.ReadToEnd(), "<[^>]*>", " "));
				int top = 0;
				foreach (Match m in Regex.Matches(html, @"(?i)JBL\s+Quantum\s+Duo\s+SW\s+release\s+V(\d{2,3})\.zip"))
					top = Math.Max(top, int.Parse(m.Groups[1].Value));
				if (top > 0)
					return "На сайте JBL найдена V" + top + (top > 46 ? ". Откройте сайт JBL для загрузки новой версии." : ".  Проверено " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
			}
		} catch (Exception) { }
		try {
			var h = (HttpWebRequest)WebRequest.Create(firmwareUrl);
			h.Method = "HEAD";
			h.Timeout = 6500;
			h.AllowAutoRedirect = true;
			h.UserAgent = "DuoControl/1.0";
			using (var res = h.GetResponse())
				if (res.ContentLength == 10141316)
					return "Harman подтверждает доступность V46. Проверить наличие более новых версий на сайте JBL не удалось.";
		} catch (WebException ex) { Debug.WriteLine(ex.Status); }
		return "Сайт JBL недоступен или формат страницы изменился. Версия онлайн не проверена.";
	}

	public static void DownloadPackage() {
		ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
		string tmp = package + ".part";
		try {
			using (var wc = new WebClient()) {
				wc.Headers.Add("User-Agent", "DuoControl/1.0");
				wc.DownloadFile(firmwareUrl, tmp);
			}
			if (File.Exists(package)) File.Delete(package);
			File.Move(tmp, package);
			using (Verified()) { }
		} catch {
			try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
			try { if (File.Exists(package)) File.Delete(package); } catch (Exception) { }
			throw;
		}
	}

	static string SpeakerHardwareRev() {
		try {
			using (var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB")) {
				if (usb == null) return "";
				foreach (string key in usb.GetSubKeyNames()) {
					if (key.IndexOf("VID_0ECB&PID_1F63", StringComparison.OrdinalIgnoreCase) < 0) continue;
					using (var pid = usb.OpenSubKey(key)) {
						if (pid == null) continue;
						foreach (string inst in pid.GetSubKeyNames()) {
							using (var node = pid.OpenSubKey(inst)) {
								if (node == null) continue;
								string[] ids = node.GetValue("HardwareID") as string[];
								if (ids == null) continue;
								Match m = Regex.Match(string.Join(" ", ids), @"REV_[A-F0-9]{4}", RegexOptions.IgnoreCase);
								if (m.Success) return m.Value.ToUpperInvariant();
							}
						}
					}
				}
			}
		} catch (Exception) { }
		return "";
	}

	Label Line(Form f, string t, int y, int h, int size, Color c) {
		var l = new Label {
			Text = t,
			Bounds = new Rectangle(28, y, 500, h),
			Font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel),
			ForeColor = c,
			BackColor = Color.Transparent,
			TextAlign = ContentAlignment.MiddleLeft
		};
		f.Controls.Add(l);
		return l;
	}

	Button Command(Form f, string t, int x, int w, int y) {
		var b = new Button {
			Bounds = new Rectangle(x, y, w, 42),
			Text = t,
			BackColor = card,
			ForeColor = Color.White,
			FlatStyle = FlatStyle.Flat,
			Cursor = Cursors.Hand
		};
		b.FlatAppearance.BorderSize = 0;
		f.Controls.Add(b);
		return b;
	}

	internal Form BuildFirmwareForm() {
		var f = new Form {
			Text = "Quantum Duo  /  Прошивка",
			Icon = Icon,
			Font = Font,
			BackColor = bg,
			ForeColor = Color.White,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			StartPosition = FormStartPosition.CenterParent,
			ClientSize = new Size(860, 470)
		};
		typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(f, true, null);
		f.Paint += delegate(object sender, PaintEventArgs e) {
			var g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			PaintArt(g, f.ClientRectangle, false);
			PaintReadabilityFade(g, f.ClientRectangle, 620);
			using (var b = new SolidBrush(Color.FromArgb(200, card)))
				g.FillRectangle(b, 16, 16, 530, 438);
		};
		Line(f, "JBL   /   QUANTUM DUO", 28, 26, 14, orange);
		Line(f, "Прошивка колонок", 56, 42, 28, Color.White);
		var usb = Line(f, "", 104, 28, 15, soft);
		string history = Path.Combine(root, "history.txt");
		Line(f, File.Exists(history) ? File.ReadAllText(history) : "Нет записи о предыдущей установке", 136, 29, 17, Color.White);
		Line(f, "Текущая версия с устройства не считывается.", 168, 28, 15, soft);
		var local = Line(f, "", 206, 30, 16, orange);
		var remote = Line(f, "Нажмите «Проверить», чтобы запросить список версий JBL.", 238, 55, 15, Color.White);
		Line(f, "При обновлении не отключайте USB и питание. Если колонки работают исправно, повторно ставить V46 не нужно.", 296, 52, 14, soft);
		var check = Command(f, "Проверить", 28, 120, 400);
		var site = Command(f, "Сайт JBL", 156, 120, 400);
		var download = Command(f, "Скачать V46", 284, 130, 400);
		var install = Command(f, "Установить V46", 422, 150, 400);
		install.BackColor = Color.FromArgb(207, 61, 0);
		bool ok = false;
		Action scan = delegate {
			string rev = SpeakerHardwareRev();
			usb.Text = online ? "USB   /   Подключено      " + rev : "USB   /   Колонки не подключены";
			try { using (Verified()) { } ok = true; local.Text = "Пакет V46   /   SHA-256 совпадает"; }
			catch { ok = false; local.Text = "Архив V46 отсутствует или повреждён"; }
			install.Enabled = online && ok;
		};
		scan();
		site.Click += delegate { OpenUri(url); };
		check.Click += async delegate {
			scan();
			check.Enabled = false;
			remote.Text = "Проверяю сайт JBL…";
			string result = await Task.Run(new Func<string>(Latest));
			if (!f.IsDisposed) { remote.Text = result; check.Enabled = true; scan(); }
		};
		download.Click += async delegate {
			download.Enabled = false;
			check.Enabled = false;
			remote.Text = "Скачиваю официальный архив V46 с сайта JBL…";
			try {
				await Task.Run(new Action(DownloadPackage));
				if (!f.IsDisposed) remote.Text = "Архив V46 загружен и проверен по SHA-256.";
			} catch (Exception ex) {
				if (!f.IsDisposed) {
					remote.Text = "Не удалось скачать или проверить архив V46.";
					MessageBox.Show(f, ex.Message, "Загрузка не удалась");
				}
			}
			if (!f.IsDisposed) { download.Enabled = true; check.Enabled = true; scan(); }
		};
		install.Click += delegate {
			scan();
			if (!online || !ok) return;
			if (MessageBox.Show(f, "Запустить официальный установщик V46? Программа JBL не подписана и запросит права администратора. Закройте аудиоприложения и сохраняйте подключение до сообщения об успехе.", "JBL Quantum Duo", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
			try {
				string path = Prepare();
				var proc = Process.Start(new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path), UseShellExecute = true });
				install.Enabled = false;
				check.Enabled = false;
				site.Enabled = false;
				download.Enabled = false;
				remote.Text = "Следуйте инструкциям JBL. Дождитесь сообщения о результате.";
				timer.Stop();
				f.FormClosing += delegate(object o, FormClosingEventArgs e) {
					if (proc != null && !proc.HasExited && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
				};
				var watch = new Timer { Interval = 1000 };
				watch.Tick += delegate {
					if (proc != null && !proc.HasExited) return;
					watch.Stop();
					watch.Dispose();
					timer.Start();
					check.Enabled = site.Enabled = download.Enabled = true;
					scan();
					remote.Text = "Установщик закрыт. Результат указан в сообщении JBL.";
				};
				watch.Start();
			} catch (Exception ex) { MessageBox.Show(f, ex.Message, "Установка не запущена"); }
		};
		return f;
	}

	void Firmware() {
		using (var f = BuildFirmwareForm()) f.ShowDialog(this);
	}
}
