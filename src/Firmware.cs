using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
partial class Duo{
 const string url="https://support.jbl.com/gb/en/howto/quantum-duo-software-update-release-notes-emea/000036883.html";
 const string digest="C280AA3C5249543C0148876799C505803F1B102EB316D2F1A0A8C7BB32CFDD54";
 static string package=Path.Combine(Application.StartupPath,"JBL-Quantum-Duo-V46.zip");
 public static Stream Verified(){
 var f=File.OpenRead(package);
 try{using(var h=SHA256.Create())if(BitConverter.ToString(h.ComputeHash(f)).Replace("-","")!=digest)throw new InvalidDataException("Ошибка SHA-256");
 f.Position=0;return f;}catch{f.Dispose();throw;}
 }
 public static string Prepare(){
 string dir=Path.Combine(root,"JBL-"+Guid.NewGuid().ToString("N"));
 using(var f=Verified())using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
 Directory.CreateDirectory(dir);zip.ExtractToDirectory(dir);}
 string path=Path.Combine(dir,"JBL_Quantum_Duo_CR_V46_release_"+(Environment.Is64BitOperatingSystem?"x64":"x86")+"_20220708.exe");
 if(!File.Exists(path))throw new FileNotFoundException();return path;
 }
 public static string Latest(){ ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
 try{
 var r=(HttpWebRequest)WebRequest.Create(url);r.Timeout=9000;r.ReadWriteTimeout=9000;r.UserAgent="DuoControl/1.1";r.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
 using(var response=r.GetResponse())using(var sr=new StreamReader(response.GetResponseStream())){
 string html=WebUtility.HtmlDecode(Regex.Replace(sr.ReadToEnd(),"<[^>]*>"," "));
 int top=0;foreach(Match m in Regex.Matches(html,@"(?i)JBL\s+Quantum\s+Duo\s+SW\s+release\s+V(\d{2,3})\.zip"))top=Math.Max(top,int.Parse(m.Groups[1].Value));
 if(top>0)return "На сайте JBL найдена V"+top+(top>46?". Откройте сайт JBL для загрузки новой версии.":".  Проверено "+DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
 }}catch(Exception){}
 try{
 var h=(HttpWebRequest)WebRequest.Create("https://harman.widen.net/s/zxh7fcbqw5/firmware_update_jbl-quantum_duo_v46");
 h.Method="HEAD";h.Timeout=6500;
 using(var res=h.GetResponse())if(res.ContentLength==10141316)return "Harman подтверждает доступность V46. Проверить наличие более новых версий на сайте JBL не удалось.";
 }catch(WebException ex){Debug.WriteLine(ex.Status);}
 return "Сайт JBL недоступен или формат страницы изменился. Версия онлайн не проверена.";
 }
 Label Line(Form f,string t,int y,int h,int size,Color c){
 var l=new Label{Text=t,Bounds=new Rectangle(28,y,582,h),Font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel),ForeColor=c,TextAlign=ContentAlignment.MiddleLeft};f.Controls.Add(l);return l;}
 Button Command(Form f,string t,int x,int w){
 var b=new Button{Bounds=new Rectangle(x,350,w,42),Text=t,BackColor=card,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};b.FlatAppearance.BorderSize=0;f.Controls.Add(b);return b;}
 void Firmware(){
 using(var f=new Form{Text="Quantum Duo  /  Прошивка",Icon=Icon,Font=Font,BackColor=bg,ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(638,418)}){
 Line(f,"JBL   /   QUANTUM DUO",18,26,14,orange);
 Line(f,"Прошивка колонок",45,42,28,Color.White);
 var usb=Line(f,"",95,28,15,soft);
 Line(f,File.Exists(Path.Combine(root,"history.txt"))?File.ReadAllText(Path.Combine(root,"history.txt")):"Нет записи о предыдущей установке",127,29,17,Color.White);
 Line(f,"Текущая версия с устройства не считывается.",158,28,15,soft);
 var local=Line(f,"",199,30,16,orange);
 var remote=Line(f,"Нажмите «Проверить», чтобы запросить список версий JBL.",231,55,15,Color.White);
 Line(f,"При обновлении не отключайте USB и питание. Если колонки работают исправно, повторно ставить V46 не нужно.",286,52,14,soft);
 var check=Command(f,"Проверить",28,168);var site=Command(f,"Сайт JBL",208,154);var install=Command(f,"Установить V46",374,236);install.BackColor=Color.FromArgb(207,61,0);
 bool ok=false;
 Action scan=delegate{
 var ids=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\USB\VID_0ECB&PID_1F63\6&6F4012D&0&1","HardwareID",null) as string[];
 string rev=ids==null?"":Regex.Match(string.Join(" ",ids),@"REV_[A-F0-9]{4}").Value;
 usb.Text=online?"USB   /   Подключено      "+rev:"USB   /   Колонки не подключены";
 try{using(Verified()){}ok=true;local.Text="Пакет V46   /   SHA-256 совпадает";}catch{ok=false;local.Text="Архив V46 отсутствует или повреждён";}
 install.Enabled=online&&ok;};
 scan();
 site.Click+=delegate{Process.Start(url);};
 check.Click+=async delegate{scan();check.Enabled=false;remote.Text="Проверяю сайт JBL…";string result=await Task.Run(new Func<string>(Latest));if(!f.IsDisposed){remote.Text=result;check.Enabled=true;scan();}};
 install.Click+=delegate{
 scan();if(!online||!ok)return;
 if(MessageBox.Show(f,"Запустить официальный установщик V46? Программа JBL не подписана и запросит права администратора. Закройте аудиоприложения и сохраняйте подключение до сообщения об успехе.","JBL Quantum Duo",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 try{
 string path=Prepare();var proc=Process.Start(new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true});
 install.Enabled=false;check.Enabled=false;site.Enabled=false;remote.Text="Следуйте инструкциям JBL. Дождитесь сообщения о результате.";
 timer.Stop();f.FormClosing+=delegate(object o,FormClosingEventArgs e){if(!proc.HasExited&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
 var watch=new Timer{Interval=1000};watch.Tick+=delegate{if(!proc.HasExited)return;watch.Stop();watch.Dispose();timer.Start();check.Enabled=site.Enabled=true;scan();remote.Text="Установщик закрыт. Результат указан в сообщении JBL.";};watch.Start();
 }catch(Exception ex){MessageBox.Show(f,ex.Message,"Установка не запущена");}};
 f.ShowDialog(this);
 }}
}



