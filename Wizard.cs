using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;

class WarzoneSetup : Form {
 readonly TabControl tabs=new TabControl();
 readonly CheckBox hy=new CheckBox(),gre=new CheckBox(),de=new CheckBox(),geo=new CheckBox();
 readonly TextBox[] addr={new TextBox(),new TextBox(),new TextBox()};
 readonly NumericUpDown[] port={new NumericUpDown(),new NumericUpDown(),new NumericUpDown()};
 readonly NumericUpDown game=new NumericUpDown();
 readonly Label status=new Label();
 readonly ComboBox jobs=new ComboBox();
 readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WarzoneGRE","1.0");
 static readonly string[] files={"warzone-gre.sh","podkop-ports.sh","Warzone.ps1"};
 static string Q(string s){return "\""+s+"\"";}
 static T Add<T>(Control panel,T c,int x,int y,int w,int h,string t) where T:Control{
  c.SetBounds(x,y,w,h); c.Text=t;panel.Controls.Add(c);return c;
 }
 static void L(Control p,int x,int y,int w,int h,string s){Add(p,new Label(),x,y,w,h,s);}
 static Button Btn(Control p,int x,int y,int w,string s,Action click){
  Button b=Add(p,new Button(),x,y,w,40,s); b.Click+=delegate{try{click();}catch(Exception e){MessageBox.Show(e.Message,"Warzone");}};return b;
 }
 void Extract(){
  Directory.CreateDirectory(folder);
  foreach(string n in files){
   using(Stream f=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))
   using(Stream w=File.Create(Path.Combine(folder,n)))f.CopyTo(w);
  }
 }
 string IP(int i){
  string s=addr[i].Text.Trim();IPAddress parsed;
  if(!Regex.IsMatch(s,@"^[0-9]{1,3}(\.[0-9]{1,3}){3}$") || !IPAddress.TryParse(s,out parsed) || parsed.ToString()!=s)throw new Exception("Проверьте IPv4 выбранного устройства.");
  return s;
 }
 static int Run(string app,string args){
  var pi=new ProcessStartInfo(app,args);pi.UseShellExecute=true;
  using(var p=Process.Start(pi)){p.WaitForExit();return p.ExitCode;}
 }
 void StartJob(string label,Func<int> f){
  Enabled=false;status.Text=label+" …  Следуйте подсказкам в окне SSH.";
  Task.Factory.StartNew(delegate{
   string result;
   try{int n=f();result=n==0?"Команда завершена. Проверьте результат на устройстве.":"Команда вернула код "+n+". Проверьте SSH и журнал.";}
   catch(Exception e){result=e.Message;}
   if(!IsDisposed)BeginInvoke(new Action(delegate{Enabled=true;status.Text=result;}));
  });
 }
 void RefreshJobs(){
  jobs.Items.Clear();
  if(hy.Checked){
   jobs.Items.Add("1   Роутер   ·   Проверить и установить Podkop Ports");
   jobs.Items.Add("2   Роутер   ·   Меню Podkop Ports, правило UDP и IP сервера");
  }
  if(gre.Checked){
   foreach(string s in new[]{"3   PL   ·   Проверить VPS","4   PL   ·   Установить GRE","5   DE   ·   Проверить VPS","6   DE   ·   Установить GRE","7   Роутер   ·   Проверить GRE","8   Роутер   ·   Установить GRE","9   Роутер   ·   Изменить IP VPS","10  Роутер   ·   Откат IP VPS"})if(de.Checked || (s[0]!='5' && s[0]!='6'))jobs.Items.Add(s);
  }
  if(jobs.Items.Count>0)jobs.SelectedIndex=0;
 }
 void Execute(){
  if(jobs.SelectedIndex<0)throw new Exception("Отметьте компоненты на первой вкладке.");
  string chosen=jobs.SelectedItem.ToString();int j=Int32.Parse(chosen.Split(' ')[0]);
  int i=j==3||j==4?1:j==5||j==6?2:0;
  string host="root@"+IP(i),p=port[i].Value.ToString();
  string name=j<=2?files[1]:files[0];
  string remote="/tmp/wz-"+Guid.NewGuid().ToString("N")+".sh";
  string[] actions={"","","","plan-vps","vps","plan-vps","vps","plan-router","router","change","back"};
  string cmd=j==2?"/usr/bin/podkop-ports":j==1?"sh "+remote+" check && sh "+remote+" install":"sh "+remote+" "+actions[j];
  if(j!=2)cmd+="; rc=$?; rm -f "+remote+"; exit $rc";
  if(MessageBox.Show(chosen+"\n"+host+"  SSH "+p+"\nПроверьте адрес и отпечаток ключа. Продолжить?","Call of Duty: Warzone",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  Extract();
  StartJob(chosen,delegate{
   if(j!=2 && Run("scp.exe","-O -P "+p+" "+Q(Path.Combine(folder,name))+" "+host+":"+remote)!=0)return 1;
   return Run("ssh.exe","-tt -p "+p+" "+host+" "+Q("("+cmd+"); rc=$?; echo Code=$rc; echo Enter; read done; exit $rc"));
  });
 }
 void Windows(string action){
  string arg="-NoProfile -File "+Q(Path.Combine(folder,files[2]))+" -Router "+IP(0)+" -Port "+port[0].Value+" -GamePort "+game.Value+" -Action "+action+(geo.Checked?" -Geo":"");
  Extract();
  string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
  if(action=="Status"){Process.Start(ps,arg);return;}
  StartJob("Ярлыки",delegate{return Run(ps,arg);});
 }
 WarzoneSetup(){
  Text="Call of Duty: Warzone   |   GRE + Podkop";Font=new Font("Segoe UI",10);ClientSize=new Size(714,496);AutoScaleMode=AutoScaleMode.Dpi;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  var title=Add(this,new Label(),20,14,675,40,"Call of Duty: Warzone    /    Настройка сети");title.Font=new Font("Segoe UI",16,FontStyle.Bold);
  Add(this,tabs,18,62,676,365,"");
  foreach(string n in new[]{"1. Компоненты","2. Оборудование","3. Установка","4. Мониторинг"})tabs.TabPages.Add(n);
  TabPage a=tabs.TabPages[0],b=tabs.TabPages[1],c=tabs.TabPages[2],d=tabs.TabPages[3];
  Add(a,hy,24,20,610,32,"Hysteria 2   ·   Установить Podkop Ports на OpenWrt");hy.Checked=true;
  L(a,46,57,595,46,"Нужна рабочая секция Hysteria 2. Мастер настраивает выбор выхода по порту. Сервис Hysteria 2 на VPS ставится отдельно.");
  Add(a,gre,24,110,610,32,"GRE   ·   Роутер OpenWrt и основной VPS (Польша)");gre.Checked=true;
  Add(a,de,46,146,590,30,"Второй VPS (Германия) и сравнение задержки");de.Checked=true;
  gre.CheckedChanged+=delegate{de.Enabled=gre.Checked;};
  L(a,24,190,608,74,"Для GRE нужен готовый резерв Podkop Ports. GRE не шифрует трафик. Нужны публичные IPv4, IP-протокол 47, OpenSSH и доступ root. Закройте игру перед изменениями.");
  Btn(a,472,276,150,"Далее →",delegate{tabs.SelectedIndex=1;});
  L(b,24,20,590,30,"Адреса управления по SSH                                     IPv4                         Порт");
  for(int i=0;i<3;i++){
   L(b,24,64+i*43,270,30,new[]{"OpenWrt","VPS Польша (pl)","VPS Германия (de)"}[i]);
   Add(b,addr[i],310,60+i*43,190,28,i==0?"192.168.1.1":"");
   Add(b,port[i],520,60+i*43,96,28,"");port[i].Maximum=65535;port[i].Minimum=1;port[i].Value=22;
  }
  L(b,24,199,470,30,"UDP-порт игры для проверки при переключении ярлыком");
  Add(b,game,520,194,96,28,"");game.Maximum=65535;game.Minimum=1;game.Value=3074;
  L(b,24,237,590,42,"Ключи и пароли обрабатывает OpenSSH. Вопросы о WAN, LAN, MAC и роли VPS задаёт скрипт на каждом устройстве.");
  Btn(b,472,283,150,"Далее →",delegate{tabs.SelectedIndex=2;});
  L(c,24,18,615,46,"Выполняйте шаги по очереди. Для PL введите pl, для DE — de. При одном VPS на роутере оставьте второй адрес off.");
  Add(c,jobs,24,72,605,32,"");jobs.DropDownStyle=ComboBoxStyle.DropDownList;
  Btn(c,24,123,238,"Выполнить шаг",Execute);
  Btn(c,280,123,185,"Следующий шаг",delegate{if(jobs.SelectedIndex+1<jobs.Items.Count)jobs.SelectedIndex++;});
  L(c,24,185,603,105,"Проверка не изменяет маршруты. При установке подтвердите адреса в терминале. В меню Podkop добавьте UDP src для ПК, примените и подтвердите OK. Смена адресов и откат — отдельные операции только при необходимости.");
  Btn(c,472,280,150,"Мониторинг →",delegate{tabs.SelectedIndex=3;});
  L(d,24,25,614,76,"Статус обновляется каждые 10 секунд через SSH по ключу. Создаются ярлыки в папке Warzone GRE на рабочем столе. Нужна установка GRE с модулем snapshot и разрешённый запуск локальных PowerShell-скриптов.");
  Add(d,geo,24,122,604,34,"Город и страна — отправлять IP игрового сервера сервису ipwho.is");
  Btn(d,24,187,276,"Создать пять ярлыков",delegate{Windows("Shortcuts");});
  Btn(d,315,187,272,"Открыть статус",delegate{Windows("Status");});
  L(d,24,254,606,62,"В режиме одного VPS доступна Польша. Переключение на отключённую Германию отклонит роутер.");
  tabs.SelectedIndexChanged+=delegate{if(tabs.SelectedIndex==2)RefreshJobs();};
  Add(this,status,22,438,670,52,"Начните с компонентов. Сетевые настройки меняются только после подтверждения.");
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  using(var f=new WarzoneSetup()){
   if(args.Length==1 && args[0]=="--self-test"){
    f.RefreshJobs();if(f.jobs.Items.Count!=10)Environment.Exit(1);
    foreach(var n in files)using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(n))if(s==null||s.Length<500)Environment.Exit(2);
    return;
   }
   Application.Run(f);
  }
 }
}

