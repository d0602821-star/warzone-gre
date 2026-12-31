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

partial class WarzoneSetup : Form {
 readonly Panel tabs=new Panel();
 readonly CheckBox hy=new CheckBox(),gre=new CheckBox(),de=new CheckBox(),geo=new CheckBox();
 readonly TextBox[] addr={new TextBox(),new TextBox(),new TextBox()}, nic={new TextBox(),new TextBox(),new TextBox()}, identity={new TextBox(),new TextBox(),new TextBox()};
 readonly NumericUpDown[] port={new NumericUpDown(),new NumericUpDown(),new NumericUpDown()};
 readonly NumericUpDown game=new NumericUpDown(),mtu=new NumericUpDown(),rule=new NumericUpDown();
 readonly TextBox wan=new TextBox(),lan=new TextBox(),pc=new TextBox(),mac=new TextBox(),newip=new TextBox(),log=new TextBox(),summary=new TextBox();
 readonly Label status=new Label();
 readonly ComboBox tag=new ComboBox();
 readonly ComboBox jobs=new ComboBox(),site=new ComboBox();
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WarzoneGRE","1.2");
 static readonly string[] files={"warzone-gre.sh","podkop-ports.sh","Warzone.ps1"};
 readonly string[] labels={"OpenWrt","VPS 1","VPS 2"};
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
  Button b=Add(p,p is Panel?(Button)new RaisedButton():new Button(),x,y,w,36,s);b.UseVisualStyleBackColor=true;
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
  public override string ToString(){return new[]{"OpenWrt","VPS 1","VPS 2"}[device]+"   ·   "+name;}
 }
 void RefreshJobs(){
  var service=new List<Job>();string prev=jobs.SelectedItem==null?"":jobs.SelectedItem.ToString();jobs.Items.Clear();
  if(hy.Checked||gre.Checked){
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
  if(gre.Checked)for(int n=0;n<=(de.Checked?2:1);n++)jobs.Items.Add(new Job("Удалить GRE с этого узла",n,false,"remove",true));
  if(hy.Checked||gre.Checked)jobs.Items.Add(new Job("Удалить все правила Podkop Ports",0,true,"uninstall",true));
  if(jobs.Items.Count>0){jobs.SelectedIndex=0;for(int n=0;n<jobs.Items.Count;n++)if(jobs.Items[n].ToString()==prev)jobs.SelectedIndex=n;}
 }
 class Plan{
  public string host,sshPort,key,args,description,resource;
  public bool write,quiet;
  public byte[] body; public Action<string> collect;
  public Dictionary<string,string> answers=new Dictionary<string,string>();
  public void Put(string prompt,string v){answers.Add(prompt,v);}
  public string Answer(string q){foreach(var kv in answers)if(q.StartsWith(kv.Key,StringComparison.Ordinal))return kv.Value;throw new Exception("Неизвестный вопрос скрипта. Действие остановлено.");}
 }
 Plan Prepare(Job j){
  if(j==null)throw new Exception("Выберите компоненты и действие.");
  int i=j.device;var p=new Plan{host=IP(i),sshPort=port[i].Value.ToString(),key=identity[i].Text.Trim(),resource=files[j.pp?1:0],args=j.cmd,write=j.write};
  if(!preview && p.key!="" && (!Regex.IsMatch(p.key,@"^[A-Za-z]:[\\/]")||p.key.StartsWith(@"\\")||p.key.Contains("\"") || !Path.IsPathRooted(p.key) || !File.Exists(p.key)))throw new Exception("Укажите полный путь к существующему SSH-ключу или очистите поле.");
  p.description=j+"\r\nroot@"+p.host+"   SSH "+p.sshPort+"   •   "+(p.key==""?"OpenSSH":"ключ "+Path.GetFileName(p.key));
  if(j.cmd=="remove")return p;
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
   d.Text=timed?"Проверка соединения":"Подтверждение";d.Font=Font;d.ClientSize=new Size(620,385);d.StartPosition=FormStartPosition.CenterParent;d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MaximizeBox=false;d.MinimizeBox=false;
   Add(d,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical},18,14,580,256,message);
   var counter=L(d,18,275,565,30,"");
   var no=Btn(d,18,319,245,timed?"Откатить":"Отмена",delegate{d.DialogResult=DialogResult.No;});
   d.CancelButton=no;
   Btn(d,275,319,312,timed?"Связь работает, сохранить":"Подтвердить",delegate{d.DialogResult=DialogResult.Yes;});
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
  if(preview || simulation)throw new Exception("Просмотр");
  byte[] script=p.body??Resource(p.resource);string nonce="WZ"+Guid.NewGuid().ToString("N");
  string remote="umask 077; f=$(mktemp /tmp/wzui.XXXXXX) || exit 1; trap 'rm -f $f' EXIT; head -c "+script.Length+" >$f || exit 1; test $(wc -c <$f) -eq "+script.Length+" || exit 1; WZ_GUI="+nonce+" sh $f "+p.args+" 2>&1";
  string args=(p.quiet?"-o BatchMode=yes -o StrictHostKeyChecking=yes ":"")+"-T -o ConnectTimeout=10 -o ServerAliveInterval=10 -o ServerAliveCountMax=3 -o StrictHostKeyChecking=ask -o NumberOfPasswordPrompts=2 -p "+p.sshPort+(p.key.Length==0?"":" -o IdentitiesOnly=yes -i "+Q(p.key))+" root@"+p.host+" "+Q(remote);
  var pi=new ProcessStartInfo(FindSSH(),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  pi.EnvironmentVariables["SSH_ASKPASS"]=Application.ExecutablePath;pi.EnvironmentVariables["SSH_ASKPASS_REQUIRE"]="force";pi.EnvironmentVariables["DISPLAY"]="WZ";pi.EnvironmentVariables["WZ_GUI_HOST"]="root@"+p.host+"  "+p.sshPort;
  bool canceled=false;
  using(var proc=Process.Start(pi)){
   proc.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null&&!p.quiet)Report(e.Data);};proc.BeginErrorReadLine();
   try{
    Stream input=proc.StandardInput.BaseStream;input.Write(script,0,script.Length);input.Flush();
    string line;
    while((line=proc.StandardOutput.ReadLine())!=null){

     if(!line.StartsWith(nonce+" ",StringComparison.Ordinal)){if(p.collect!=null)p.collect(line);if(!p.quiet)Report(line);continue;}
     string q=line.Substring(nonce.Length+1);
     if(q=="KEEP"||q.StartsWith("YES ",StringComparison.Ordinal)){
      if(!p.write)throw new Exception("Проверка запросила изменение и остановлена.");
      bool keep=q=="KEEP";
      string msg=keep?"Убедитесь, что сеть и выбранный маршрут работают. Без подтверждения скрипт вернёт предыдущую конфигурацию.":q.Substring(4)+"\r\n\r\n"+p.description;
      bool accept=(!cancelRequested||undoing)&&(!canceled||undoing)&&(undoing&&!keep||(bool)Invoke(new Func<bool>(delegate{return Confirm(msg,keep);})));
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
  if(preview||running)return;if(polling)throw new Exception("Дождитесь окончания опроса.");
  running=true;tabs.Enabled=false;rail.Enabled=false;foot.Enabled=false;watch.Stop();status.Text=label+" …";
  Task.Factory.StartNew(delegate{
   string result;
   try{int n=f();result=n==0?"Готово. Результат в журнале.":n==-2?"Отменено. Проверьте состояние в журнале.":"Ошибка "+n+". Проверьте журнал и доступ OpenSSH.";}
   catch(Exception e){result=e.GetBaseException().Message;}
   BeginInvoke(new Action(delegate{tabs.Enabled=true;rail.Enabled=true;foot.Enabled=true;running=false;status.Text=result;log.AppendText(result+Environment.NewLine);if(page==4&&live)watch.Start();}));
  });
 }
 void Browse(int i){
  using(var d=new OpenFileDialog{Title="Файл SSH-ключа • "+labels[i],Filter="Все файлы|*.*",CheckFileExists=true}){
   if(d.ShowDialog(this)==DialogResult.OK)identity[i].Text=d.FileName;
  }
 }


}
