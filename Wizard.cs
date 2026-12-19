using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Net;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

class WarzoneSetup : Form {
 readonly TabControl tabs=new TabControl();
 readonly CheckBox hy=new CheckBox(),gre=new CheckBox(),de=new CheckBox(),geo=new CheckBox();
 readonly TextBox[] addr={new TextBox(),new TextBox(),new TextBox()}, nic={new TextBox(),new TextBox(),new TextBox()}, identity={new TextBox(),new TextBox(),new TextBox()};
 readonly NumericUpDown[] port={new NumericUpDown(),new NumericUpDown(),new NumericUpDown()};
 readonly NumericUpDown game=new NumericUpDown(),mtu=new NumericUpDown(),rule=new NumericUpDown();
 readonly TextBox wan=new TextBox(),lan=new TextBox(),pc=new TextBox(),mac=new TextBox(),tag=new TextBox(),newip=new TextBox(),log=new TextBox(),summary=new TextBox();
 readonly Label status=new Label();
 readonly ComboBox jobs=new ComboBox(),site=new ComboBox();
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WarzoneGRE","1.1");
 static readonly string[] files={"warzone-gre.sh","podkop-ports.sh","Warzone.ps1"};
 static readonly string[] labels={"OpenWrt","Польша","Германия"};
 readonly bool preview;
 bool running;
 static string Q(string s){return "\""+s+"\"";}
 static T Add<T>(Control panel,T c,int x,int y,int w,int h,string t) where T:Control{
  c.SetBounds(x,y,w,h); c.Text=t;panel.Controls.Add(c);return c;
 }
 static Label L(Control p,int x,int y,int w,int h,string s){return Add(p,new Label(),x,y,w,h,s);}
 static void Heading(Control p,int y,string text){
  var h=L(p,22,y,772,32,text);h.Font=new Font("Segoe UI Semibold",12);h.ForeColor=Color.FromArgb(21,72,109);
 }
 static Button Btn(Control p,int x,int y,int w,string s,Action click){
  Button b=Add(p,new Button(),x,y,w,36,s);b.UseVisualStyleBackColor=true;
  b.Click+=delegate{try{click();}catch(Exception e){MessageBox.Show(e.Message,"Warzone",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;
 }
 static void Num(Control p,NumericUpDown n,int x,int y,int w,int min,int max,int val){
  Add(p,n,x,y,w,29,"");n.Maximum=max;n.Minimum=min;n.Value=val;
 }
 static void Field(Control p,TextBox box,int x,int y,int w,string name,string def){
  L(p,x,y,w,23,name);Add(p,box,x,y+26,w,28,def);
 }
 void Extract(){
  Directory.CreateDirectory(folder);
  foreach(string n in files){
   using(Stream f=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
   using(Stream w=File.Create(Path.Combine(folder,n)))f.CopyTo(w);
  }
 }
 static string IP(string s,string field,bool external){
  s=s.Trim();IPAddress parsed;
  if(!Regex.IsMatch(s,@"^[0-9]{1,3}(\.[0-9]{1,3}){3}$") || !IPAddress.TryParse(s,out parsed) || parsed.ToString()!=s)throw new Exception("Проверьте IPv4 — "+field+".");
  byte[] a=parsed.GetAddressBytes();
  if(a[0]==0||a[0]==127||a[0]>=224||(a[0]==169&&a[1]==254))throw new Exception("Недопустимый IPv4 — "+field+".");
  if(external && (a[0]==10 || (a[0]==192&&a[1]==168) || (a[0]==172&&a[1]>=16&&a[1]<=31) || (a[0]==100&&a[1]>=64&&a[1]<=127) || (a[0]==198&&(a[1]==18||a[1]==19))))throw new Exception("Нужен публичный IPv4 — "+field+".");
  return s;
 }
 string IP(int i){return IP(addr[i].Text,labels[i],i!=0);}
 static string Check(string s,string pattern,string name){
  s=s.Trim();if(!Regex.IsMatch(s,pattern))throw new Exception("Проверьте поле «"+name+"».");return s;
 }
 string Dev(TextBox t){return Check(t.Text,@"^[a-zA-Z0-9_][a-zA-Z0-9_.-]{0,14}$","Имя интерфейса");}
 string SectionTag(){return Check(tag.Text,@"^[A-Za-z0-9_]{1,128}$","Секция Podkop");}
 string Client(){string ip=IP(pc.Text,"Игровой ПК",false);if(ip==addr[0].Text.Trim())throw new Exception("Адреса ПК и роутера должны различаться.");return ip;}
 string Mac(){string s=Check(mac.Text.Replace('-',':'),@"^([a-fA-F0-9]{2}:){5}[a-fA-F0-9]{2}$","MAC игрового ПК").ToLowerInvariant();if(s=="00:00:00:00:00:00"||(Convert.ToInt32(s.Substring(0,2),16)&1)!=0)throw new Exception("Нужен индивидуальный MAC.");return s;}
 class Job {
  public string name,cmd; public int device;public bool pp,write;
  public Job(string a,int b,bool c,string d,bool e){name=a;device=b;pp=c;cmd=d;write=e;}
  public override string ToString(){return labels[device]+"   ·   "+name;}
 }
 void RefreshJobs(){
  var service=new List<Job>();string prev=jobs.SelectedItem==null?"":jobs.SelectedItem.ToString();jobs.Items.Clear();
  if(hy.Checked){
   string[] p={"sections|Показать секции Podkop","install|Установить или обновить Podkop Ports","test|Проверить правило UDP","add|Добавить правило UDP в черновик","list|Показать правила и черновик","apply|Применить правила","status|Проверить активные правила","delete|Удалить строку из черновика","discard|Сбросить черновик","rollback|Откатить правила","servers|Показать адреса прокси","server-test|Проверить замену IP в секции","server|Изменить IP секции без GRE","server-back|Откатить IP секции"};
   foreach(string s in p){string[] f=s.Split('|');var j=new Job(f[1],0,true,f[0],!Regex.IsMatch(f[0],"^(sections|test|list|status|servers|server-test)$"));if(Regex.IsMatch(f[0],"^(delete|discard|rollback|server.*)$"))service.Add(j);else jobs.Items.Add(j);}
  }
  if(gre.Checked){
   for(int i=1;i<=(de.Checked?2:1);i++){
    jobs.Items.Add(new Job("Проверить GRE на VPS",i,false,"plan-vps",false));
    jobs.Items.Add(new Job("Установить GRE на VPS",i,false,"vps",true));
   }
   jobs.Items.Add(new Job("Проверить GRE на роутере",0,false,"plan-router",false));
   jobs.Items.Add(new Job("Установить GRE на роутере",0,false,"router",true));
   jobs.Items.Add(new Job("Проверить смену IP VPS",0,false,"plan-change",false));
   jobs.Items.Add(new Job("Сменить IP VPS",0,false,"change",true));
   jobs.Items.Add(new Job("Откатить IP VPS",0,false,"back",true));
  }
  foreach(var entry in service)jobs.Items.Add(entry);
  if(jobs.Items.Count>0){jobs.SelectedIndex=0;for(int n=0;n<jobs.Items.Count;n++)if(jobs.Items[n].ToString()==prev)jobs.SelectedIndex=n;}
 }
 class Plan{
  public string host,sshPort,key,args,description,resource;
  public bool write;
  public Dictionary<string,string> answers=new Dictionary<string,string>();
  public void Put(string prompt,string v){answers.Add(prompt,v);}
  public string Answer(string q){foreach(var kv in answers)if(q.StartsWith(kv.Key,StringComparison.Ordinal))return kv.Value;throw new Exception("Неизвестный вопрос скрипта. Действие остановлено.");}
 }
 Plan Prepare(Job j){
  if(j==null)throw new Exception("Выберите компоненты и действие.");
  int i=j.device;var p=new Plan{host=IP(i),sshPort=port[i].Value.ToString(),key=identity[i].Text.Trim(),resource=files[j.pp?1:0],args=j.cmd,write=j.write};
  if(p.key!="" && (p.key.Contains("\"") || !Path.IsPathRooted(p.key) || !File.Exists(p.key)))throw new Exception("Укажите полный путь к существующему SSH-ключу или очистите поле.");
  p.description=j+"\r\nroot@"+p.host+"   SSH "+p.sshPort+"   •   "+(p.key==""?"OpenSSH":"ключ "+Path.GetFileName(p.key));
  if(j.pp){
   if(j.cmd=="test"||j.cmd=="add"){
    p.args+=" "+Client()+" udp src "+game.Value+" "+SectionTag();
    p.description+="\r\nПК "+Client()+"   UDP src "+game.Value+"   →   "+SectionTag();
   }
   if(j.cmd=="delete"){p.args+=" "+rule.Value;p.description+="\r\nСтрока "+rule.Value;}
   if(j.cmd=="server"||j.cmd=="server-test"){
    p.args+=" "+SectionTag()+" "+IP(newip.Text,"Новый IP",false);
    p.description+="\r\n"+SectionTag()+" → "+newip.Text.Trim();
   }
   if(j.cmd=="apply")p.description+="\r\nБудет применён весь черновик Podkop Ports. Проверьте список перед подтверждением.";
  }else if(j.cmd.EndsWith("change")){
   string role=site.SelectedIndex==1?"de":"pl";
   if(role=="de"&&!de.Checked)throw new Exception("Включите второй VPS.");
   p.Put("Сменить pl",role);p.Put("Новый IPv4",IP(newip.Text,"Новый IPv4",true));
   p.description+="\r\n"+role.ToUpperInvariant()+" → "+newip.Text.Trim()+(role=="pl"?"   •   также меняется связанная секция Podkop":"");
  }else if(j.cmd!="back"){
   string ext=IP(wan.Text,"WAN роутера",true),cl=Client(),device=Dev(nic[i]),pub=i==0?ext:p.host;
   if(i!=0 && pub==ext)throw new Exception("VPS и домашний WAN должны различаться.");
   p.Put("Физический L3",device);p.Put("Публичный IPv4 этого",pub);
   p.Put("IPv4 игрового",cl);p.Put("Локальный UDP",game.Value.ToString());p.Put("MTU GRE",mtu.Value.ToString());
   p.description+="\r\nWAN "+ext+"   •   "+device+"   •   MTU "+mtu.Value+"   •   ПК "+cl+" UDP "+game.Value;
   if(i==0){
    string pl=IP(1),second=de.Checked?IP(2):"off";
    if(pl==second||pl==ext||second==ext||Dev(lan)==device)throw new Exception("Проверьте совпадение WAN, LAN и адресов VPS.");
    p.Put("LAN-интерфейс",Dev(lan));p.Put("MAC игрового",Mac());p.Put("Публичный IPv4 первого",pl);
    p.Put("IPv4 второго",second);p.Put("Имя резервной",SectionTag());
    p.description+="\r\nLAN "+Dev(lan)+"   •   "+Mac()+"   •   "+SectionTag()+"\r\nPL "+pl+"   •   DE "+second;
   }else{
    if(de.Checked&&addr[1].Text.Trim()==addr[2].Text.Trim())throw new Exception("Укажите разные адреса VPS.");
    p.Put("Роль VPS",i==1?"pl":"de");p.Put("Публичный IPv4 домашнего",ext);
   }
  }
  return p;
 }


 static byte[] Resource(string n){
  using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
  using(var b=new MemoryStream()){r.CopyTo(b);return b.ToArray();}
 }
 static string FindSSH(){
  string[] paths={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"OpenSSH","ssh.exe"),Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe")};
  foreach(string p in paths)if(File.Exists(p))return p;
  throw new Exception("OpenSSH Client не найден.");
 }
 static void WriteLine(Stream io,string line){byte[] b=Encoding.UTF8.GetBytes(line+"\n");io.Write(b,0,b.Length);io.Flush();}
 void Report(string line){BeginInvoke(new Action(delegate{log.AppendText(line+Environment.NewLine);log.ScrollToCaret();}));}
 bool Confirm(string message,bool timed){
  using(var d=new Form()){
   d.Text=timed?"Проверка соединения":"Подтверждение";d.Font=Font;d.ClientSize=new Size(570,265);d.StartPosition=FormStartPosition.CenterParent;d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MaximizeBox=false;d.MinimizeBox=false;
   L(d,18,14,536,154,message);
   var counter=L(d,18,168,525,30,"");
   var no=Btn(d,18,205,245,timed?"Откатить":"Отмена",delegate{d.DialogResult=DialogResult.No;});
   d.CancelButton=no;
   Btn(d,275,205,270,timed?"Связь работает, сохранить":"Подтвердить",delegate{d.DialogResult=DialogResult.Yes;});
   using(var clock=new System.Windows.Forms.Timer()){
    if(timed){var sw=Stopwatch.StartNew();clock.Interval=300;clock.Tick+=delegate{int left=70-(int)sw.Elapsed.TotalSeconds;counter.Text="До автоматического отката "+left+" с";if(left<=0)d.DialogResult=DialogResult.No;};clock.Start();}
    return d.ShowDialog(this)==DialogResult.Yes;
   }
  }
 }
 static int Prompt(string question){
  bool trust=question.IndexOf("yes/no",StringComparison.OrdinalIgnoreCase)>=0||Environment.GetEnvironmentVariable("SSH_ASKPASS_PROMPT")=="confirm";
  string result=null;
  using(var f=new Form()){
   f.Text="OpenSSH   •   "+Environment.GetEnvironmentVariable("WZ_GUI_HOST");f.Font=new Font("Segoe UI",10);f.ClientSize=new Size(625,305);f.StartPosition=FormStartPosition.CenterScreen;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.TopMost=true;
   L(f,18,12,590,34,trust?"Сверьте отпечаток ключа с устройством перед подключением.":"Пароль или фраза ключа передаётся только OpenSSH.");
   var q=Add(f,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical},18,48,587,130,question);
   var field=Add(f,new TextBox{UseSystemPasswordChar=true},18,191,587,28,"");field.Visible=!trust;
   var cancel=Btn(f,18,244,238,"Отмена",delegate{f.DialogResult=DialogResult.Cancel;});f.CancelButton=cancel;
   var ok=Btn(f,267,244,338,trust?"Отпечаток совпадает":"Продолжить",delegate{f.DialogResult=DialogResult.OK;});
   if(!trust){f.AcceptButton=ok;f.Shown+=delegate{field.Focus();};}else f.Shown+=delegate{cancel.Focus();};
   if(f.ShowDialog()!=DialogResult.OK)return 1;
   result=trust?"yes":field.Text;
  }
  using(var stream=Console.OpenStandardOutput())WriteLine(stream,result);return 0;
 }
 int RunSsh(Plan p){
  if(preview)throw new Exception("Просмотр");
  byte[] script=Resource(p.resource);string nonce="WZ"+Guid.NewGuid().ToString("N");
  string remote="umask 077; f=$(mktemp /tmp/wzui.XXXXXX) || exit 1; trap 'rm -f $f' EXIT; head -c "+script.Length+" >$f || exit 1; test $(wc -c <$f) -eq "+script.Length+" || exit 1; WZ_GUI="+nonce+" sh $f "+p.args+" 2>&1";
  string args="-T -o ConnectTimeout=10 -o ServerAliveInterval=10 -o ServerAliveCountMax=3 -o StrictHostKeyChecking=ask -o NumberOfPasswordPrompts=2 -p "+p.sshPort+(p.key.Length==0?"":" -o IdentitiesOnly=yes -i "+Q(p.key))+" root@"+p.host+" "+Q(remote);
  var pi=new ProcessStartInfo(FindSSH(),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  pi.EnvironmentVariables["SSH_ASKPASS"]=Application.ExecutablePath;pi.EnvironmentVariables["SSH_ASKPASS_REQUIRE"]="force";pi.EnvironmentVariables["DISPLAY"]="WZ";pi.EnvironmentVariables["WZ_GUI_HOST"]="root@"+p.host+"  "+p.sshPort;
  bool canceled=false;
  using(var proc=Process.Start(pi)){
   proc.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null)Report(e.Data);};proc.BeginErrorReadLine();
   try{
    Stream input=proc.StandardInput.BaseStream;input.Write(script,0,script.Length);input.Flush();
    string line;
    while((line=proc.StandardOutput.ReadLine())!=null){
     if(!line.StartsWith(nonce+" ",StringComparison.Ordinal)){Report(line);continue;}
     string q=line.Substring(nonce.Length+1);
     if(q=="KEEP"||q.StartsWith("YES ",StringComparison.Ordinal)){
      if(!p.write)throw new Exception("Проверка запросила изменение и остановлена.");
      bool keep=q=="KEEP";
      string msg=keep?"Убедитесь, что сеть и выбранный маршрут работают. Без подтверждения скрипт вернёт предыдущую конфигурацию.":q.Substring(4)+"\r\n\r\n"+p.description;
      bool accept=(bool)Invoke(new Func<bool>(delegate{return Confirm(msg,keep);}));
      if(!accept)canceled=true;
      WriteLine(input,accept?(keep?"OK":"y"):"no");
     }else if(q.StartsWith("ASK ",StringComparison.Ordinal))WriteLine(input,p.Answer(q.Substring(4)));
     else throw new Exception("Неизвестный ответ от узла.");
    }
    proc.WaitForExit();return canceled?-2:proc.ExitCode;
   }finally{proc.StandardInput.Close();}
  }
 }
 void StartJob(string label,Func<int> f){
  if(preview||running)return;
  running=true;tabs.Enabled=false;status.Text=label+" …";
  Task.Factory.StartNew(delegate{
   string result;
   try{int n=f();result=n==0?"Готово. Проверьте результат в журнале.":n==-2?"Отменено. Проверьте состояние в журнале.":"Ошибка "+n+". Проверьте журнал и доступ OpenSSH.";}
   catch(Exception e){result=e.Message;}
   BeginInvoke(new Action(delegate{tabs.Enabled=true;running=false;status.Text=result;log.AppendText(result+Environment.NewLine);}));
  });
 }
 void Review(){
  try{summary.Text=Prepare(jobs.SelectedItem as Job).description;}catch(Exception e){summary.Text=e.Message;}
 }
 void Execute(){
  if(preview||running)return;
  Plan p=Prepare(jobs.SelectedItem as Job);summary.Text=p.description;
  if(p.write&&!Confirm(p.description+"\r\n\r\nБудут изменены файлы устройства. Закройте игру. Сеть может временно отключиться.",false))return;
  log.Clear();StartJob("Подключение к "+p.host,delegate{return RunSsh(p);});
 }
 void Windows(string action){
  if(preview||running)return;
  string host=IP(0),k=identity[0].Text.Trim();
  if(k!=""&&(!File.Exists(k)||k.Contains("\"")||!Path.IsPathRooted(k)))throw new Exception("Проверьте путь к ключу.");
  string arg="-NoProfile -File "+Q(Path.Combine(folder,files[2]))+" -Router "+host+" -Port "+port[0].Value+" -GamePort "+game.Value+" -Action "+action+(geo.Checked?" -Geo":"")+(k==""?"":" -Identity "+Q(k));
  Extract();
  string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
  if(action=="Status"){Process.Start(ps,arg);return;}
  StartJob("Ярлыки",delegate{using(var child=Process.Start(new ProcessStartInfo(ps,arg){UseShellExecute=false,CreateNoWindow=true})){child.WaitForExit();return child.ExitCode;}});
 }
 void Browse(int i){
  using(var d=new OpenFileDialog{Title="Файл SSH-ключа • "+labels[i],Filter="Все файлы|*.*",CheckFileExists=true}){
   if(d.ShowDialog(this)==DialogResult.OK)identity[i].Text=d.FileName;
  }
 }


 WarzoneSetup(bool view){
  preview=view;Text="Call of Duty: Warzone   |   GRE + Podkop   •   1.1"+(view?"   —   Просмотр":"");
  Font=new Font("Segoe UI",10);ClientSize=new Size(866,630);AutoScaleMode=AutoScaleMode.Dpi;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  BackColor=Color.FromArgb(242,246,250);
  L(this,21,14,562,38,"Call of Duty: Warzone    /    Настройка сети").Font=new Font("Segoe UI Semibold",16);
  var badge=L(this,592,16,252,31,view?"ПРОСМОТР  •  БЕЗ ПОДКЛЮЧЕНИЯ":"GRE + PODKOP     /     1.1");badge.Font=new Font("Segoe UI Semibold",9);badge.TextAlign=ContentAlignment.MiddleCenter;badge.BackColor=Color.FromArgb(213,234,244);badge.ForeColor=Color.FromArgb(5,75,103);
  Add(this,tabs,20,64,826,495,"");tabs.Padding=new Point(13,7);
  foreach(string n in new[]{"1   Компоненты","2   Роутер и ПК","3   Серверы","4   Операции","5   Мониторинг"}){var page=new TabPage(n);page.BackColor=Color.White;tabs.TabPages.Add(page);}
  TabPage a=tabs.TabPages[0],b=tabs.TabPages[1],c=tabs.TabPages[2],d=tabs.TabPages[3],e=tabs.TabPages[4];
  Heading(a,20,"Какие компоненты нужны?");
  Add(a,hy,26,68,757,28,"Podkop Ports    /    Маршрутизация через Hysteria 2");hy.Checked=true;
  L(a,48,100,725,53,"Трафик выбранного ПК с игрового UDP-порта пойдёт через существующую секцию Podkop. Сервер Hysteria 2 и сертификат должны быть готовы заранее.");
  Add(a,gre,26,163,750,28,"GRE    /    Роутер OpenWrt и основной VPS в Польше");gre.Checked=true;
  L(a,48,197,727,53,"Нужны публичные IPv4, поддержка IP-протокола 47 и готовый резерв через Podkop. GRE передаёт пакеты без шифрования.");
  Add(a,de,48,255,721,28,"Второй VPS в Германии и автоматическое сравнение задержки");de.Checked=true;
  var note=L(a,26,321,756,82,view?"Формы доступны для просмотра. Можно вписать значения и проверить сводку. Подключение, установка, изменение маршрутов и создание ярлыков отключены.":"Открытие вкладок не меняет сеть. Задайте параметры, затем выберите отдельную операцию. Для запуска понадобится Windows OpenSSH и доступ root.");
  note.Padding=new Padding(12);note.BackColor=Color.AliceBlue;
  Heading(b,12,"Подключение к OpenWrt");
  Field(b,addr[0],24,55,176,"IPv4 роутера","192.168.1.1");L(b,211,55,100,22,"Порт SSH");Num(b,port[0],211,81,92,1,65535,22);
  Field(b,identity[0],316,55,361,"Ключ SSH • необязательно","");Btn(b,687,77,102,"Обзор…",delegate{Browse(0);});
  Field(b,wan,24,128,220,"Публичный IPv4 WAN","");Field(b,nic[0],258,128,160,"Устройство WAN","wan");Field(b,lan,433,128,167,"Интерфейс LAN","br-lan");L(b,616,128,163,22,"MTU для всех GRE");Num(b,mtu,616,154,173,1280,1476,1476);
  Heading(b,207,"Игровой компьютер и резервный выход");
  Field(b,pc,24,250,176,"IPv4 игрового ПК","");Field(b,mac,211,250,199,"MAC игрового ПК","");L(b,424,250,130,22,"UDP-порт");Num(b,game,424,276,120,1,65535,3074);Field(b,tag,560,250,229,"Секция Podkop без -out","gaming_proxy");
  L(b,24,329,756,90,"MAC можно ввести через двоеточия или дефисы. Для одного Podkop достаточно адреса роутера, параметров SSH, IPv4 ПК, порта и секции.\r\n\r\nЕсли поле ключа пустое, OpenSSH использует стандартные ключи или агент.");
  for(int i=1;i<=2;i++){
   int y=i==1?13:148;int ix=i;
   Heading(c,y,labels[i]+(i==1?"   /   основной VPS, PL":"   /   второй VPS, DE"));
   Field(c,addr[i],24,y+42,155,"Публичный IPv4","");L(c,189,y+42,88,22,"SSH");Num(c,port[i],189,y+68,78,1,65535,22);
   Field(c,nic[i],279,y+42,119,"Интерфейс","ens3");Field(c,identity[i],409,y+42,272,"Файл ключа SSH","");var browse=Btn(c,691,y+64,98,"Обзор…",delegate{Browse(ix);});
   Action enabled=delegate{bool on=gre.Checked&&(ix==1||de.Checked);addr[ix].Enabled=nic[ix].Enabled=port[ix].Enabled=identity[ix].Enabled=browse.Enabled=on;};
   gre.CheckedChanged+=delegate{enabled();};de.CheckedChanged+=delegate{enabled();};
  }
  Heading(c,279,"Смена адреса уже установленного сервера");
  L(c,24,321,157,24,"Узел GRE");Add(c,site,24,347,158,29,"");site.DropDownStyle=ComboBoxStyle.DropDownList;site.Items.AddRange(new object[]{"Польша (PL)","Германия (DE)"});site.SelectedIndex=0;
  Field(c,newip,199,321,176,"Новый IPv4","");L(c,395,324,388,98,"Для новой установки оставьте поле пустым. Для смены IP только в Podkop выберите операцию с секцией. Роль GRE в ней не используется.");
  gre.CheckedChanged+=delegate{de.Enabled=gre.Checked;site.Enabled=gre.Checked;if(!de.Enabled)site.SelectedIndex=0;};
  de.CheckedChanged+=delegate{if(!de.Checked)site.SelectedIndex=0;};
  Heading(d,10,"Проверьте параметры выбранного действия");
  Add(d,jobs,23,50,536,30,"");jobs.DropDownStyle=ComboBoxStyle.DropDownList;jobs.DropDownWidth=580;jobs.MaxDropDownItems=14;
  L(d,571,54,125,24,"№ для удаления");Num(d,rule,701,50,90,1,100,1);
  summary.Multiline=true;summary.ReadOnly=true;summary.BackColor=Color.AliceBlue;summary.BorderStyle=BorderStyle.FixedSingle;summary.ScrollBars=ScrollBars.Vertical;
  Add(d,summary,23,94,768,121,"");
  Btn(d,23,228,193,"Обновить сводку",Review);
  Btn(d,227,228,200,"Следующее действие",delegate{if(jobs.SelectedIndex+1<jobs.Items.Count)jobs.SelectedIndex++;});
  Btn(d,582,228,209,"Выполнить",Execute).Enabled=!view;
  L(d,23,282,756,23,"Журнал выполнения");
  log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.BackColor=Color.FromArgb(26,42,60);log.ForeColor=Color.WhiteSmoke;log.Font=new Font("Consolas",10);
  Add(d,log,23,309,768,126,view?"Режим просмотра. Связь с оборудованием отключена.":"Выберите действие. Проверки и установка запускаются раздельно.");
  jobs.SelectedIndexChanged+=delegate{var j=jobs.SelectedItem as Job;rule.Enabled=j!=null&&j.cmd=="delete";Review();};rule.ValueChanged+=delegate{Review();};
  Heading(e,18,"Мониторинг матча и переключение маршрута");
  L(e,24,74,758,95,"Монитор показывает игровой IP и текущий выход. При двух работающих GRE сравниваются задержки. Обновление каждые 10 секунд.\r\n\r\nДля фонового опроса нужен вход по ключу и установленный на роутере модуль snapshot.");
  Add(e,geo,24,185,770,42,"Страна и город — передавать IP игрового сервера сервису ipwho.is");
  Btn(e,24,246,280,"Создать пять ярлыков",delegate{Windows("Shortcuts");}).Enabled=!view;
  Btn(e,325,246,261,"Открыть статус",delegate{Windows("Status");}).Enabled=!view;
  L(e,24,319,757,85,"Ярлыки сохраняются в папке Warzone GRE на рабочем столе. Режимы — Auto, Польша, Германия, Hysteria 2 и Статус. Закройте игру перед сменой режима.");
  tabs.SelectedIndexChanged+=delegate{if(tabs.SelectedIndex==3){RefreshJobs();Review();}};
  Add(this,status,23,575,505,48,view?"Просмотр • значения остаются только в этом окне.":"Настройки применяются только после подтверждения.");
  Btn(this,546,572,130,"← Назад",delegate{if(!running && tabs.SelectedIndex>0)tabs.SelectedIndex--;});
  Btn(this,689,572,154,"Далее →",delegate{if(running)return;if(tabs.SelectedIndex<4)tabs.SelectedIndex++;else tabs.SelectedIndex=0;});
  FormClosing+=delegate(object sender,FormClosingEventArgs ev){if(running)ev.Cancel=true;};
 }
 void Tests(){
  pc.Text="192.168.1.100";mac.Text="02-00-00-AB-CD-EF";wan.Text="203.0.113.8";addr[1].Text="198.51.100.1";addr[2].Text="192.0.2.2";newip.Text="203.0.113.15";
  RefreshJobs();if(jobs.Items.Count!=23)throw new Exception("jobs "+jobs.Items.Count);
  foreach(Job j in jobs.Items){
   var p=Prepare(j);
   if(j.cmd=="router"&&(p.answers.Count!=10||p.Answer("MAC игрового ПК")!="02:00:00:ab:cd:ef"))throw new Exception("router");
   if(j.cmd=="vps"&&(p.answers.Count!=7||p.Answer("Роль VPS")!=(j.device==1?"pl":"de")))throw new Exception("vps");
   if(j.cmd=="add"&&p.args!="add 192.168.1.100 udp src 3074 gaming_proxy")throw new Exception("rule");
  }
  de.Checked=false;RefreshJobs();if(jobs.Items.Count!=21||Prepare(new Job("",0,false,"router",true)).Answer("IPv4 второго VPS")!="off")throw new Exception("single");
  tag.Text="invalid;name";try{SectionTag();throw new InvalidOperationException();}catch(InvalidOperationException){throw;}catch(Exception){}
  foreach(string n in files)if(Resource(n).Length<500)throw new Exception("resource");
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();
  if(!String.IsNullOrEmpty(Environment.GetEnvironmentVariable("WZ_GUI_HOST")))return Prompt(String.Join(" ",args));
  bool test=args.Length==1&&args[0]=="--self-test";
  using(var f=new WarzoneSetup(test||Array.IndexOf(args,"--preview")>=0)){
   if(test){try{f.Tests();return 0;}catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}}
   if(f.preview)f.tabs.SelectedIndex=1;
   Application.Run(f);
  }
  return 0;
 }
}

