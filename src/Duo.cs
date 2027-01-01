using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;
using System.IO;
using System.Diagnostics;
using System;
using System.Threading;
using System.Runtime.InteropServices;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {void Enum();void Default();void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out Device device);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {void Activate(ref Guid id,int ctx,IntPtr p,out Volume vol);void Props();void Id();void State(out int state);}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume {void Register();void Unregister();void Count(out uint count);void SetDb();void Set(float value,ref Guid context);void GetDb();void Get(out float value);void ChannelDb();void Channel();void ReadDb();void ReadChannel();void SetMute(int mute,ref Guid context);void GetMute(out int mute);}

partial class Duo:Form{
 static EventWaitHandle wake;
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoControl"),ini=Path.Combine(root,"level.txt");
 const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static Color orange=Color.FromArgb(255,83,12),bg=Color.FromArgb(17,18,21),card=Color.FromArgb(32,34,39),soft=Color.FromArgb(181,185,196);
 NotifyIcon tray=new NotifyIcon();
 Devices list;
 int level=-1,start=20;
 bool muted,online,guide,drag;
 Button silence,help;
 CheckBox boot;
 Label status;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 [STAThread] static void Main(string[] args){
 bool first;wake=new EventWaitHandle(false,EventResetMode.AutoReset,"DuoControl_728E64F9",out first);
 if(!first){if(args.Length==0)wake.Set();return;}
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 Duo f=new Duo();if(args.Length==0)f.Show();Application.Run();
 }
 void OpenPanel(){Show();WindowState=FormWindowState.Normal;Activate();}
 Button Btn(string s,int x,int y,int width,Action action){
 Button b=new Button{Text=s,Bounds=new Rectangle(x,y,width,36),BackColor=Color.FromArgb(50,53,60),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabStop=true};
 b.FlatAppearance.BorderSize=0;b.Click+=delegate{action();};Controls.Add(b);return b;}
 public Duo(){
 Text="Quantum Duo  |  Управление звуком";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(724,476);StartPosition=FormStartPosition.CenterScreen;
 FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;DoubleBuffered=true;BackColor=bg;ForeColor=Color.White;Font=new Font("Segoe UI",10,FontStyle.Bold,GraphicsUnit.Point);
 Directory.CreateDirectory(root);
 int n;if(File.Exists(ini)&&int.TryParse(File.ReadAllText(ini),out n))start=Math.Max(0,Math.Min(100,n));
 status=new Label{Bounds=new Rectangle(460,25,236,36),TextAlign=ContentAlignment.MiddleRight};Controls.Add(status);
 silence=Btn("Без звука",46,344,266,delegate{Audio(-2);});
 int x=396;foreach(int i in new int[]{10,20,35,50}){int val=i;Btn(i+"%",x,148,65,delegate{Audio(val);});x+=73;}
 Btn("−",396,254,51,delegate{Save(start-5);});Btn("+",629,254,51,delegate{Save(start+5);});
 Btn("Применить сейчас",396,300,284,delegate{Audio(start);}).BackColor=Color.FromArgb(207,61,0);
 boot=new CheckBox{Text="Запускать вместе с Windows",Bounds=new Rectangle(396,347,287,32),BackColor=card,Cursor=Cursors.Hand};
 using(var k=Registry.CurrentUser.OpenSubKey(run))boot.Checked=k.GetValue("DuoControl")!=null;
 boot.CheckedChanged+=delegate{using(var k=Registry.CurrentUser.OpenSubKey(run,true)){if(boot.Checked)k.SetValue("DuoControl","\""+Application.ExecutablePath+"\" /tray");else k.DeleteValue("DuoControl",false);}};Controls.Add(boot);
 help=Btn("Подсветка и сон",24,418,174,Toggle);
 Btn("Микшер Windows",208,418,157,delegate{Process.Start("ms-settings:apps-volume");});
 Btn("Настройки звука",375,418,164,delegate{Process.Start("ms-settings:sound");});
 Btn("Прошивка",549,418,151,Firmware).BackColor=Color.FromArgb(207,61,0); tray.Icon=Icon;tray.Visible=true;tray.MouseClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)OpenPanel();};
 var menu=new ContextMenuStrip();menu.Items.Add("Открыть Quantum Duo",null,delegate{OpenPanel();});menu.Items.Add("Звук вкл. / выкл.",null,delegate{Audio(-2);});menu.Items.Add("Выход",null,delegate{tray.Dispose();Application.Exit();});tray.ContextMenuStrip=menu;
 FormClosing+=delegate(object o,FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}else tray.Dispose();};
 Audio(-1);timer.Interval=600;timer.Tick+=delegate{if(wake.WaitOne(0))OpenPanel();Audio(-1);};timer.Start();
 }
 void Toggle(){guide=!guide;foreach(Control c in Controls)if(c.Top>=100&&c.Top<400)c.Visible=!guide;help.Text=guide?"←  К громкости":"Подсветка и сон";Invalidate();}
 void Save(int n){start=Math.Max(0,Math.Min(100,n));File.WriteAllText(ini,start.ToString());Invalidate();}
 void Audio(int cmd){
 Device d=null;Volume v=null;bool was=online;int prev=level;bool m=muted;
 try{
 if(list==null)list=(Devices)new Enumerator();
 list.GetDevice("{0.0.0.00000000}.{728E64F9-16A4-4BB8-A842-F8F3A1F3033A}",out d);
 int state;d.State(out state);online=state==1;
 if(online){
 Guid iid=typeof(Volume).GUID,ctx=Guid.Empty;d.Activate(ref iid,23,IntPtr.Zero,out v);
 if(!was&&cmd==-1)cmd=start;
 int mute;v.GetMute(out mute);
 if(cmd==-2){mute=1-mute;v.SetMute(mute,ref ctx);}
 if(cmd>=0)v.Set(cmd/100f,ref ctx);
 float value;v.Get(out value);level=(int)Math.Round(value*100);muted=mute!=0;
 }
 }catch(COMException){online=false;if(list!=null)Marshal.ReleaseComObject(list);list=null;}
 finally{if(v!=null)Marshal.ReleaseComObject(v);if(d!=null)Marshal.ReleaseComObject(d);}
 if(was==online&&prev==level&&m==muted&&status.Text!="")return;
 status.Text=online?"●   USB   /   Подключено":"○   USB   /   Нет подключения";status.ForeColor=online?Color.FromArgb(97,226,168):soft;
 silence.Text=muted?"Включить звук":"Выключить звук";silence.Enabled=online;
 tray.Text="Quantum Duo  •  "+(online?(muted?"Без звука":level+"%"):"Нет подключения");Invalidate();
 }
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(!guide&&online&&e.Button==MouseButtons.Left&&new Rectangle(36,294,286,42).Contains(e.Location)){Capture=drag=true;Slide(e.X);}}
 void Slide(int x){Audio(Math.Min(100,Math.Max(0,(int)Math.Round((x-46)*100.0/266))));}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(drag&&Capture)Slide(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=drag=false;}
 protected override void OnMouseWheel(MouseEventArgs e){if(!guide&&online&&e.X<340)Audio(Math.Max(0,Math.Min(100,level+Math.Sign(e.Delta)*2)));}
 void LabelAt(Graphics g,string s,int x,int y,int width,int h,int size,Color color,bool center=false,bool bold=true){
 using(Font f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
 TextRenderer.DrawText(g,s,f,new Rectangle(x,y,width,h),color,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Color white=Color.White;
 using(var b=new SolidBrush(orange))g.FillRectangle(b,24,17,54,54);
 LabelAt(g,"JBL",24,17,54,54,23,white,true);LabelAt(g,"QUANTUM DUO",95,16,351,36,26,white);
 LabelAt(g,"НЕОФИЦИАЛЬНАЯ ПАНЕЛЬ",96,51,350,18,11,soft);
 using(var b=new SolidBrush(card)){g.FillRectangle(b,24,89,guide?676:310,310);if(!guide)g.FillRectangle(b,354,89,346,310);}
 if(guide){
 LabelAt(g,"Управление на правой колонке",48,106,630,38,23,white);
 string[] rows={"Подсветка","Цвет","Объёмный звук","Автосон"};
 string[] tips={"Кнопка эффекта переключает режимы подсветки.","Используйте кнопки выбора цвета.","Нажмите кнопку Surround для включения или отключения.","Зажмите эффект подсветки и правую кнопку цвета"};
 for(int i=0;i<4;i++){LabelAt(g,rows[i],48,155+i*43,153,30,15,orange);LabelAt(g,tips[i],201,155+i*43,493,30,15,white,false,false);}
 LabelAt(g,"более чем на 10 секунд. Повторное нажатие вернёт таймер.",201,311,490,25,15,white,false,false);
 LabelAt(g,"Управление этими функциями через USB не подтверждено.",48,353,625,27,15,soft,false,false);return;}
 using(Pen p=new Pen(Color.FromArgb(59,62,70),12)){p.StartCap=p.EndCap=LineCap.Round;g.DrawArc(p,92,119,174,174,140,260);p.Color=muted?soft:orange;if(online&&level>0)g.DrawArc(p,92,119,174,174,140,2.6f*level);}
 LabelAt(g,online?level+"%":"—",42,163,274,72,49,white,true);
 LabelAt(g,muted?"БЕЗ ЗВУКА":"ГРОМКОСТЬ",42,233,274,21,12,soft,true);
 int px=46+(online?level:0)*266/100;
 using(Pen p=new Pen(Color.FromArgb(72,75,82),5)){g.DrawLine(p,46,315,312,315);p.Color=orange;g.DrawLine(p,46,315,px,315);}g.FillEllipse(Brushes.White,px-8,307,16,16);
 LabelAt(g,"Быстрый выбор",396,103,288,36,20,white);
 LabelAt(g,"Громкость по умолчанию",396,201,294,28,19,white);
 LabelAt(g,"При запуске и подключении USB",396,229,299,21,14,soft,false,false);
 LabelAt(g,start+"%",449,251,178,40,27,orange,true);
 }}



