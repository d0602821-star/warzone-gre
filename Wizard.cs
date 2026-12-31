using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Globalization;
using System.Reflection;
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:AssemblyProduct("Warzone • Мастер сети")]
partial class WarzoneSetup {
 static Color Ink=Color.FromArgb(232,239,249), Teal=Color.FromArgb(90,226,181),Paper=Color.FromArgb(25,39,61),Muted=Color.FromArgb(169,188,213),Red=Color.FromArgb(255,192,103);
 static readonly Color Night=Color.FromArgb(13,22,37), Accent=Color.FromArgb(30,89,151), Surface=Color.FromArgb(19,31,50);
 void Theme(Control parent){
  foreach(Control c in parent.Controls){
   if(c is TextBoxBase||c is ComboBox||c is NumericUpDown){
    c.BackColor=Color.FromArgb(35,52,77);c.ForeColor=Ink;
    if(c is ComboBox)((ComboBox)c).FlatStyle=FlatStyle.Flat;
   }
   if(c is Button){
    var b=(Button)c;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(42,82,121);
    b.FlatAppearance.MouseDownBackColor=Accent;
   }
   if(c is Panel)Theme(c);
  }
 }
 void LayoutPage(bool monitor){
  int dx=monitor?240:0,dy=monitor?200:0;
  var bounds=Screen.FromControl(this).WorkingArea;
  SuspendLayout();
  AutoScrollPosition=Point.Empty;
  tabs.Size=new Size(754+dx,482+dy);
  foot.SetBounds(256,595+dy,754+dx,76);
  next.Left=573+dx;prev.Left=446+dx;status.Width=433+dx;
  stop.Location=new Point(838+dx,610+dy);
  badge.Left=737+dx;rail.Height=686+dy;
  ClientSize=new Size(Math.Min(1040+dx,bounds.Width-36),Math.Min(686+dy,bounds.Height-52));
  if(Visible)Location=new Point(bounds.Left+(bounds.Width-Width)/2,bounds.Top+(bounds.Height-Height)/2);
  ResumeLayout(true);
 }
 Panel rail=new Panel(),foot=new Panel();
 Panel[] pages=new Panel[6];Button[] nav=new Button[6],modeButtons=new Button[4];
 string[] titles={"Сценарий","Роутер и ПК","Серверы","Установка","Мониторинг","Обслуживание"};
 CheckBox advanced=new CheckBox(),auto=new CheckBox(),shorts=new CheckBox();
 TextBox[] country={null,new TextBox(),new TextBox()};
 ComboBox scenario=new ComboBox(),changeTarget=new ComboBox();
 Button next,prev,stop,connect,install,check,go,profileSave,profileLoad;
 Label badge,sub,heading,tip,route,server,stamp,advice,activity,place,step,details,desc;
 Label[] latency=new Label[2],area=new Label[2],sampleCount=new Label[2];
 Panel adv,extra,second,manage;
 ProgressBar progress=new ProgressBar();
 System.Windows.Forms.Timer watch=new System.Windows.Forms.Timer();
 int page,frame;
 bool simulation,live,polling,undoing;
 volatile bool cancelRequested;
 static Font Face(float size,bool bold){return new Font(bold?"Segoe UI Semibold":"Segoe UI",size);}
 static Label Txt(Control p,int x,int y,int w,int h,string t,float size,Color color,bool bold=false){
  var l=L(p,x,y,w,h,t);l.Font=Face(size,bold);l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;l.UseMnemonic=false;return l;
 }
 static Panel Box(Control p,int x,int y,int w,int h,Color c){return Add(p,new Panel{BackColor=c},x,y,w,h,"");}
 static Button B(Control p,int x,int y,int w,string s,Action a,bool main=false){
  Button b=Btn(p,x,y,w,s,a);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=main?0:1;b.FlatAppearance.BorderColor=Color.FromArgb(53,76,108);b.BackColor=main?Accent:Paper;b.ForeColor=main?Color.White:Ink;b.Font=Face(10,true);b.Cursor=Cursors.Hand;b.Height=38;return b;
 }
 static void F(Control p,Control c,int x,int y,int w,string title,string v){
  Txt(p,x,y,w,23,title,9,Muted,true);Add(p,c,x,y+27,w,30,v);c.Font=Face(11,false);
 }
 static void Number(Control p,NumericUpDown n,int x,int y,int w,string title,int val,int min=1,int max=65535){
  Txt(p,x,y,w,23,title,9,Muted,true);Num(p,n,x,y+27,w,min,max,val);n.Font=Face(11,false);
 }
 static void Tick(Control p,CheckBox c,int x,int y,int w,string t,bool v){Add(p,c,x,y,w,30,t);c.Checked=v;c.Font=Face(10,true);}
 string NameOf(int i){return i==0?"OpenWrt":String.IsNullOrWhiteSpace(country[i].Text)?"VPS "+i:country[i].Text.Trim();}
 string ModeName(string s){switch(s.ToLowerInvariant()){case "pl":return NameOf(1);case "de":return NameOf(2);case "hy2":return "Hysteria 2";case "auto":return "Auto";default:return "Не подтверждён";}}
 WarzoneSetup(bool view){
  preview=simulation=view;Text="Warzone  •  Мастер сети 1.4"+(view?"   —   Просмотр":"");Font=Face(10,false);ForeColor=Ink;BackColor=Night;AutoScaleMode=AutoScaleMode.None;
  ClientSize=new Size(1040,686);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;AutoScroll=true;
  if(Screen.PrimaryScreen.WorkingArea.Height<730||Screen.PrimaryScreen.WorkingArea.Width<1050)ClientSize=new Size(Math.Min(1040,Screen.PrimaryScreen.WorkingArea.Width-36),Math.Min(686,Screen.PrimaryScreen.WorkingArea.Height-52));
  Add(this,rail,0,0,226,686,"");rail.BackColor=Surface;
  Txt(rail,22,23,195,32,"WARZONE",17,Color.White,true);
  Txt(rail,24,57,195,26,"МАСТЕР СЕТИ    /    1.4",9,Color.FromArgb(107,222,199),true);
  for(int i=0;i<6;i++){int n=i;var b=nav[i]=B(rail,12,120+i*54,202,"   0"+(i+1)+"     "+titles[i],delegate{Go(n);});b.Height=46;b.FlatAppearance.BorderSize=0;b.TextAlign=ContentAlignment.MiddleLeft;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(37,76,93);}
  profileLoad=B(rail,20,525,185,"Открыть профиль",LoadProfile);
  profileSave=B(rail,20,575,185,"Сохранить профиль",SaveProfile);
  foreach(var b in new[]{profileSave,profileLoad}){b.Visible=!view;b.Enabled=!view;b.BackColor=Color.FromArgb(40,61,80);b.ForeColor=Color.White;b.FlatAppearance.BorderSize=0;}
  Txt(rail,22,622,190,49,view?"Просмотр без SSH\nСохранение отключено":"Локальный профиль\nбез паролей и ключей",9,Color.LightSteelBlue);
  heading=Txt(this,255,16,485,42,"",19,Ink,true);sub=Txt(this,258,59,751,30,"",10,Muted);
  badge=Txt(this,737,22,273,33,view?"ПРОСМОТР  /  БЕЗ СЕТИ":"НАСТРОЙКА  /  ЛОКАЛЬНО",9,Teal,true);badge.TextAlign=ContentAlignment.MiddleCenter;badge.BackColor=Color.FromArgb(22,59,65);
  Add(this,tabs,256,99,754,482,"");
  for(int i=0;i<6;i++)pages[i]=Box(tabs,0,0,754,482,Surface);
  Add(this,foot,256,595,754,76,"");
  Add(foot,status,0,4,433,59,view?"Демонстрационные данные. Изменения отключены.":"Открытие вкладок не меняет настройки.");status.ForeColor=Muted;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;
  prev=B(foot,446,15,113,"Назад",delegate{Go(page==3&&!gre.Checked?1:page-1);});
  next=B(foot,573,15,181,"Далее  →",delegate{Go(page==1&&!gre.Checked?3:page>=4?0:page+1);},true);
  stop=B(this,838,610,172,"Остановить",delegate{cancelRequested=true;stop.Enabled=false;status.Text="Остановка после текущего шага…";});stop.Visible=false;
  site.Items.AddRange(new object[]{"pl","de"});site.SelectedIndex=0;
  Home();Router();Servers();DeployPage();MonitorPage();Service();Theme(this);
  watch.Interval=10000;watch.Tick+=delegate{Poll();};
  if(view){pc.Text="192.168.10.50";addr[0].Text="192.168.10.1";wan.Text="203.0.113.10";mac.Text="02:00:00:10:00:50";addr[1].Text="198.51.100.20";addr[2].Text="192.0.2.30";tag.Items.AddRange(new object[]{"gaming_proxy","games_backup"});tag.SelectedIndex=0;}
  else DetectPC(false);
  scenario.SelectedIndex=2;Go(0);
  FormClosing+=delegate(object o,FormClosingEventArgs e){if(running||polling){e.Cancel=true;status.Text="Дождитесь завершения операции.";return;}watch.Stop();};
 }
 void Home(){
  var a=pages[0];Txt(a,24,17,681,30,"Как направить игровой трафик?",14,Ink,true);
  Add(a,scenario,26,65,698,38,"");scenario.Font=Face(13,true);scenario.DropDownStyle=ComboBoxStyle.DropDownList;
  scenario.Items.AddRange(new object[]{"Hysteria 2   •   только через Podkop","GRE   •   один VPS и резерв Hysteria 2","GRE   •   два VPS и резерв Hysteria 2"});
  var flow=Box(a,26,117,698,103,Paper);desc=Txt(flow,16,7,665,40,"",12,Teal,true);
  tip=Txt(flow,16,45,669,51,"",10,Muted);
  Tick(a,auto,28,234,692,"Auto   ·   сравнивать задержку для новых соединений",true);
  Tick(a,shorts,28,272,697,"Создать ярлыки доступных режимов на рабочем столе",true);
  Tick(a,advanced,28,310,689,"Расширенный режим   ·   интерфейсы, MTU и отдельные операции",false);
  var note=Box(a,26,360,698,103,Color.FromArgb(57,44,32));
  Txt(note,16,7,668,87,"Нужна готовая секция Podkop. Для GRE требуются публичные IPv4, поддержка протокола 47 и Hysteria 2 на первом VPS. GRE не шифрует трафик. Во время матча Auto сохраняет рабочий маршрут.",10,Color.FromArgb(255,207,137));
  scenario.SelectedIndexChanged+=delegate{Configure();};advanced.CheckedChanged+=delegate{Configure();};
 }
 void Configure(){
  int n=scenario.SelectedIndex;hy.Checked=true;gre.Checked=n>0;de.Checked=n==2;
  auto.Enabled=n==2;shorts.Enabled=n>0;nav[2].Enabled=n>0;
  desc.Text=n==0?"Игровой ПК   →   Podkop   →   Hysteria 2":n==1?"Игровой ПК   →   GRE   →   основной VPS":"Игровой ПК   →   GRE   →   один из двух VPS";
  tip.Text=n==0?"Понадобятся роутер OpenWrt, адрес ПК, порт и секция. Доступ к VPS не нужен.":"При отказе GRE игровой UDP вернётся в Podkop. Остальной трафик останется на прежнем маршруте.";
  if(adv==null)return;
  adv.Visible=advanced.Checked&&n>0;extra.Visible=n>0;second.Visible=n==2;manage.Visible=advanced.Checked;
  for(int i=1;i<=2;i++){nic[i].Visible=advanced.Checked;nic[i].Parent.Controls["iflabel"].Visible=advanced.Checked;}
  changeTarget.Items.Clear();if(n>0)changeTarget.Items.Add("VPS 1 + Podkop");if(n==2)changeTarget.Items.Add("VPS 2");changeTarget.Items.Add("Только Podkop");changeTarget.SelectedIndex=0;
 }
 void Go(int n){
  if(polling){status.Text="Дождитесь окончания опроса.";return;}if(running||n<0||n>5)return;
  watch.Stop();if((page==4)!=(n==4))LayoutPage(n==4);page=n;for(int i=0;i<6;i++){pages[i].Visible=i==n;nav[i].BackColor=i==n?Accent:Surface;nav[i].ForeColor=i==n?Color.White:Color.FromArgb(206,221,232);}
  heading.Text=new[]{"Выбор маршрута","Роутер и игровой ПК","Серверы GRE","Проверка и установка","Мониторинг матча","Обслуживание"}[n];
  sub.Text=new[]{"Call of Duty: Warzone    /    Настройка игрового UDP на OpenWrt","Проверьте выбранный сетевой адаптер. SSH подключается от имени root.","Укажите названия стран или городов. Для каждой роли нужен отдельный VPS.","Начните с проверки. Действия с оборудованием потребуют подтверждения.","Медиана UDP, мс   /   Опрос каждые 10 с   /   Перед сменой маршрута закройте игру.","Для замены адреса сначала подготовьте новый сервер."}[n];
  prev.Enabled=n>0;next.Text=n>=4?"К началу":n==3?"К мониторингу":"Далее  →";
  if(n==3){Review();progress.Value=0;step.Text="Проверьте сводку перед запуском";install.Text=preview?"Демо установки":"Установить";check.Text=preview?"Демо проверки":"Проверить";}
  if(n==4){ShowMonitor();}
  if(n==5){RefreshJobs();ReviewJob();}
 }
 void Router(){
  var b=pages[1];
  F(b,addr[0],24,15,193,"IPv4 роутера","192.168.1.1");Number(b,port[0],232,15,93,"SSH",22);
  F(b,identity[0],342,15,284,"Ключ SSH • необязательно","");B(b,635,38,95,"Обзор",delegate{Browse(0);}).Enabled=!preview;
  F(b,pc,24,94,193,"IPv4 компьютера","");Number(b,game,232,94,93,"UDP",3074);
  F(b,tag,342,94,388,"Секция Podkop без -out","");tag.AutoCompleteMode=AutoCompleteMode.SuggestAppend;tag.AutoCompleteSource=AutoCompleteSource.ListItems;
  extra=Box(b,24,170,705,69,Surface);
  F(extra,mac,0,0,230,"MAC компьютера","");F(extra,wan,252,0,219,"Публичный IPv4 WAN","");
  B(extra,492,22,213,"Определить на ПК",delegate{DetectPC(true);}).Enabled=!preview;
  adv=Box(b,24,238,705,74,Paper);F(adv,nic[0],12,5,205,"Устройство WAN","wan");F(adv,lan,239,5,212,"Интерфейс LAN","br-lan");Number(adv,mtu,480,5,198,"MTU туннелей",1476,1280,1476);
  B(b,24,329,319,"Получить данные OpenWrt",delegate{Detect(0);},true).Enabled=!preview;
  Txt(b,358,322,374,60,"По SSH читаются интерфейсы, адрес WAN и доступные секции Podkop.",9,Muted);
  Txt(b,24,392,706,73,"Ключ можно не указывать. Если OpenSSH запросит пароль, введите его в отдельном окне. При нескольких адаптерах проверьте IPv4 и MAC вручную.",10,Muted);
 }
 void Servers(){
  var c=pages[2];
  for(int i=1;i<=2;i++){
   int ix=i;var row=Box(c,16,13+(i-1)*191,721,181,Paper);if(i==2)second=row;
   Txt(row,14,3,683,30,i==1?"01    Основной VPS   /   здесь работает Hysteria 2":"02    Второй VPS   /   дополнительный маршрут",11,Ink,true);
   F(row,country[i],14,34,175,"Страна или город",i==1?"Польша":"Германия");F(row,addr[i],204,34,193,"Публичный IPv4","");Number(row,port[i],413,34,80,"SSH",22);
   int pos=row.Controls.Count;F(row,nic[i],510,34,195,"Интерфейс","ens3");row.Controls[pos].Name="iflabel";
   F(row,identity[i],14,104,371,"Путь к ключу SSH","");B(row,395,127,99,"Обзор",delegate{Browse(ix);}).Enabled=!preview;
   B(row,510,127,195,"Определить сеть",delegate{Detect(ix);}).Enabled=!preview;
  }
  Txt(c,24,399,700,70,"Сохраните разные пары серверов в отдельных профилях. В активном профиле работают до двух VPS. Названия PL и DE в скриптах обозначают роли 1 и 2.",10,Muted);
 }
 void DeployPage(){
  var d=pages[3];summary.Multiline=true;summary.ReadOnly=true;summary.BorderStyle=BorderStyle.None;summary.BackColor=Paper;summary.ScrollBars=ScrollBars.Vertical;
  Add(d,summary,22,18,710,105,"");summary.Font=Face(11,false);
  step=Txt(d,22,129,700,34,"",11,Ink,true);Add(d,progress,23,168,707,9,"");
  check=B(d,22,194,182,"Проверить",delegate{Deploy(false);});install=B(d,218,194,193,"Установить",delegate{Deploy(true);},true);
  B(d,426,194,305,"Открыть журнал операций",ShowLog);
  log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.BorderStyle=BorderStyle.None;log.BackColor=Night;log.ForeColor=Color.FromArgb(220,240,240);log.Font=new Font("Consolas",10);
  Add(d,log,22,251,710,208,preview?"  Просмотр. Результаты имитируются, подключения отключены.":"  Журнал текущего сеанса. Для начала нажмите «Проверить».");
 }
 void ShowLog(){
  using(var f=new Form{Text="Журнал текущего сеанса",Size=new Size(780,480),StartPosition=FormStartPosition.CenterParent}){f.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,Dock=DockStyle.Fill,Text=log.Text,Font=log.Font});f.ShowDialog(this);}
 }
 void Review(){
  try{summary.Text=Summary();}catch(Exception e){summary.Text=e.Message;}
 }
 string Summary(){
  string s="OpenWrt   "+IP(0)+"     •     ПК   "+Client()+"     •     UDP   "+game.Value+"\r\nPodkop   "+SectionTag()+"     •     "+scenario.Text;
  if(gre.Checked){s+="\r\nWAN   "+IP(wan.Text,"WAN",true)+"     •     "+NameOf(1)+"   "+IP(1)+(de.Checked?"     •     "+NameOf(2)+"   "+IP(2):"");
   s+="\r\n"+(de.Checked&&auto.Checked?"Auto":"Основной VPS")+"     •     MTU "+mtu.Value+"     •     Ярлыки "+(shorts.Checked?"да":"нет");}
  return s;
 }
 void Service(){
  var s=pages[5];F(s,changeTarget,21,13,212,"Узел","");changeTarget.DropDownStyle=ComboBoxStyle.DropDownList;F(s,newip,247,13,171,"Новый IPv4","");
  B(s,430,36,132,"Проверить",delegate{Change(false);}).Enabled=!preview;B(s,573,36,159,"Сменить IP",delegate{Change(true);},true).Enabled=!preview;
  Txt(s,21,80,714,53,"При смене адреса первого VPS обновится и связанная секция. Операция меняет конфигурацию роутера. После успеха сохраните профиль заново.",9,Muted);
  B(s,21,142,201,"Откатить смену IP",delegate{ChangeBack();}).Enabled=!preview;
  B(s,233,142,212,"Создать ярлыки",delegate{if(!gre.Checked)throw new Exception("Выберите GRE.");CreateLinks();}).Enabled=!preview;
  B(s,456,142,275,"Удалить установку…",RemoveAll).Enabled=!preview;
  manage=Box(s,18,199,718,215,Paper);
  Add(manage,jobs,12,16,518,33,"");jobs.DropDownStyle=ComboBoxStyle.DropDownList;jobs.DropDownWidth=565;
  Number(manage,rule,547,0,155,"Строка для удаления",1,1,100);
  details=Txt(manage,12,62,687,98,"",10,Ink);go=B(manage,12,166,259,"Выполнить операцию",delegate{Single(Prepare(jobs.SelectedItem as Job));},true);go.Enabled=!preview;
  newip.TextChanged+=delegate{if(page==5)ReviewJob();};changeTarget.SelectedIndexChanged+=delegate{if(page==5)ReviewJob();};jobs.SelectedIndexChanged+=delegate{ReviewJob();};rule.ValueChanged+=delegate{ReviewJob();};
  B(s,21,427,200,"Журнал",ShowLog);B(s,235,427,302,"Расширенные операции",delegate{advanced.Checked=!advanced.Checked;RefreshJobs();ReviewJob();});
 }
 void ReviewJob(){try{site.SelectedIndex=de.Checked&&changeTarget.SelectedIndex==1?1:0;var j=jobs.SelectedItem as Job;rule.Enabled=j!=null&&j.cmd=="delete";details.Text=Prepare(j).description;}catch(Exception e){details.Text=e.Message;}}
 void DetectPC(bool feedback){
  try{
   var q=(from n in NetworkInterface.GetAllNetworkInterfaces() where n.OperationalStatus==OperationalStatus.Up && (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211) && n.GetPhysicalAddress().GetAddressBytes().Length==6
    from g in n.GetIPProperties().GatewayAddresses where g.Address.AddressFamily==AddressFamily.InterNetwork
    from a in n.GetIPProperties().UnicastAddresses where a.Address.AddressFamily==AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")
    select new{n,g,a}).ToArray();
   if(q.Length!=1){status.Text="Не удалось однозначно выбрать адаптер. Укажите адреса вручную.";return;}
   addr[0].Text=q[0].g.Address.ToString();pc.Text=q[0].a.Address.ToString();mac.Text=String.Join(":",q[0].n.GetPhysicalAddress().GetAddressBytes().Select(x=>x.ToString("X2")));if(feedback)status.Text="Адаптер: "+q[0].n.Name;
  }catch{status.Text="Укажите сетевые адреса вручную.";}
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  #if DEMO
  args=args.Contains("--self-test")?new[]{"--self-test"}:new[]{"--preview"};
  #else
  if(!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("WZ_GUI_HOST")))return Prompt(String.Join(" ",args));
  #endif
  bool test=args.Contains("--self-test"),view=test||args.Contains("--preview");
  using(var f=new WarzoneSetup(view)){
   if(test){try{f.Tests();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}}
   if(!view&&args.Length==3&&args[0]=="--link"){try{if(!String.Equals(Path.GetDirectoryName(Path.GetFullPath(args[1])),f.folder,StringComparison.OrdinalIgnoreCase))throw new Exception("Профиль ярлыка не найден.");f.ReadSettings(args[1]);f.Shown+=delegate{f.Go(4);if(args[2]=="status")f.ToggleLive();else f.SafeMode(args[2]);};}catch(Exception ex){MessageBox.Show(ex.Message);return 1;}}
   if(view)f.Go(4);
   Application.Run(f);
  }return 0;
 }
}

