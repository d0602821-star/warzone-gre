using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net.NetworkInformation;
partial class WarzoneSetup {
 Plan Op(string cmd,int i=0,bool pp=false,bool write=false){
  return Prepare(new Job(cmd,i,pp,cmd,write));
 }
 Plan Probe(int i,string args){
  if(!Regex.IsMatch(args,@"\A[a-zA-Z0-9_ .-]+\z"))throw new Exception("Проверьте параметры.");
  Plan p=Op("remove",i);p.body=Resource("checks.sh");p.args=args;return p;
 }
 List<string> Call(Plan p){
  if(cancelRequested&&!undoing)throw new OperationCanceledException("Остановлено.");
  var lines=new List<string>();p.collect=lines.Add;
  int rc=RunSsh(p);
  if(rc!=0)throw new Exception(rc==-2?"Отменено.":"Не завершено: "+p.args.Split(' ')[0]+" на "+p.host+". См. журнал.");
  return lines;
 }
 void Mark(string text,int pct){
  BeginInvoke(new Action(delegate{step.Text=text;progress.Value=Math.Min(100,pct);status.Text=text;}));Report("• "+text);
 }
 void Detect(int i){
  var net=Probe(i,i==0?"detect router "+Client():"detect vps");var list=i==0?Op("sections",0,true):null;
  StartJob("Чтение параметров",delegate{
   var rows=Call(net);var sec=list==null?new List<string>():Call(list);
   Invoke(new Action(delegate{
    foreach(string row in rows){var f=row.Split(' ');
     if(f.Length==4&&f[0]=="WAN"){
      if(i==0)wan.Text=IP(f[2],"WAN",false);else if(IP(i)!=f[2])throw new Exception("SSH-адрес отличается от IP интерфейса.");
      nic[i].Text=Check(f[1],@"^[a-zA-Z0-9_.-]{1,15}$","Интерфейс");
      int m;if(int.TryParse(f[3],out m)&&m>=1304)mtu.Value=Math.Min(mtu.Value,m-24);
     }
     if(f.Length==2&&f[0]=="LAN")lan.Text=Check(f[1],@"^[a-zA-Z0-9_.-]{1,15}$","LAN");
    }
    if(i==0){
     string old=tag.Text;tag.Items.Clear();
     foreach(string row in sec){var f=row.Split(' ');if(f.Length==3&&Regex.IsMatch(f[0],@"^\w+$")&&(!gre.Checked||f[2]=="hysteria2"))tag.Items.Add(f[0]);}
     if(tag.Items.Contains(old))tag.Text=old;else if(tag.Items.Count==1)tag.SelectedIndex=0;else tag.Text="";
     if(tag.Items.Count==0)Report("Подходящие секции не найдены.");
    }
   }));return 0;
  });
 }
 void Change(bool apply){
  bool pp=changeTarget.SelectedIndex==changeTarget.Items.Count-1;site.SelectedIndex=de.Checked&&changeTarget.SelectedIndex==1?1:0;
  if(pp&&gre.Checked&&apply&&!Confirm("Это действие изменит только Podkop. Для связанного с GRE первого VPS выберите «VPS 1 + Podkop». Продолжить?",false))return;
  var plan=Op(pp?(apply?"server":"server-test"):(apply?"change":"plan-change"),0,pp,apply);
  int index=site.SelectedIndex+1;string v=newip.Text.Trim();
  if(apply&&!Confirm(plan.description+"\r\nНастройки роутера будут изменены.",false))return;
  if(apply)GameClosed();
  StartJob("Обновление IP",delegate{Call(plan);if(!pp&&apply)Invoke(new Action(delegate{addr[index].Text=v;newip.Clear();}));return 0;});
 }
 void ChangeBack(){bool pp=changeTarget.Text=="Только Podkop"; Single(Op(pp?"server-back":"back",0,pp,true));}
 void Single(Plan p){
  if(p.write){GameClosed();if(!Confirm(p.description+"\r\n\r\nИзменение настроек. При удалении Podkop Ports будут отключены все его правила. Продолжить?",false))return;}
  StartJob("Операция на "+p.host,delegate{Call(p);return 0;});
 }
 void GameClosed(){
  if(Process.GetProcessesByName("cod").Length>0||IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(x=>x.Port==(int)game.Value))throw new Exception("Закройте игру. Проверьте, свободен ли UDP "+game.Value+".");
 }
 void Simulate(bool apply){
  var items=new List<string>{"Проверка формы и доступа OpenWrt","Проверка секции Podkop и UDP"};
  if(gre.Checked){items.Add("Проверка VPS 1 · "+NameOf(1));if(de.Checked)items.Add("Проверка VPS 2 · "+NameOf(2));}
  if(apply){items.Add("Резервная копия и правило Podkop");if(gre.Checked){items.Add("Настройка VPS и роутера");items.Add("Проверка связи внутри GRE");if(shorts.Checked)items.Add("Подготовка ярлыков");}}
  int idx=0;var timer=new System.Windows.Forms.Timer{Interval=440};log.Clear();install.Enabled=check.Enabled=false;progress.Value=0;
  timer.Tick+=delegate{if(page!=3||idx==items.Count){timer.Stop();timer.Dispose();check.Enabled=install.Enabled=true;step.Text="Демонстрация завершена. Изменений нет.";return;}
   step.Text="Демо   /   "+items[idx++];log.AppendText("  "+step.Text+Environment.NewLine);progress.Value=100*idx/items.Count;};timer.Start();
 }
 void Deploy(bool apply){
  var msg=Summary();bool useGre=gre.Checked,dual=de.Checked,makeLinks=shorts.Checked&&useGre,manual=useGre&&(!dual||!auto.Checked);
  int count=useGre?(dual?2:1):0;
  var probe=Probe(0,"probe "+Client()+" "+game.Value+" "+SectionTag()+" "+(useGre?IP(1)+" "+Dev(nic[0])+" "+IP(wan.Text,"WAN",true)+" "+Dev(lan)+" "+mtu.Value:"off"));
  var test=Op("test",0,true);var ppInstall=Op("install",0,true,true);var add=Op("add",0,true,true);var commit=Op("apply",0,true,true);var ppStatus=Op("status",0,true);
  var revert=Op("rollback",0,true,true);var discard=Op("discard",0,true,true);var uninstall=Op("uninstall",0,true,true);var backup=Probe(0,"backup");
  var guards=new List<Plan>();var checks=new List<Plan>();var write=new List<Plan>();var remove=new List<Plan>();
  for(int i=1;i<=count;i++){guards.Add(Probe(i,"vps"));checks.Add(Op("plan-vps",i));write.Add(Op("vps",i,false,true));remove.Add(Op("remove",i,false,true));}
  var router=useGre?Op("router",0,false,true):null;var routerCheck=useGre?Op("plan-router"):null;
  var cleanup=Op("remove",0,false,true);var pin=Op("remove");pin.body=Resource(files[0]);pin.args="pl";pin.write=true;
  if(preview){Simulate(apply);return;}
  FindSSH();
  if(apply){GameClosed();if(!Confirm(msg+"\r\n\r\nПервая установка. Сохранится копия настроек Podkop Ports. Перезапуск может прервать связь. GRE не шифрует UDP. При сбое мастер попытается отменить свои изменения. Работайте по LAN.",false))return;}
  cancelRequested=false;log.Clear();stop.Visible=true;stop.BringToFront();stop.Enabled=true;next.Visible=false;
  StartJob("Проверка",delegate{
   var rollback=new Stack<Plan>();bool finished=false;
   try{
    Mark("Проверка сети OpenWrt и секции Podkop",6);var r=Call(probe);bool exists=r.Contains("PP_PRESENT"),match=r.Contains("RULE_PRESENT");
    if(match&&!exists)throw new Exception("Правило есть, но Podkop Ports отключён. Проверьте установку.");
    if(exists)Call(ppStatus);
    if(!match)Call(test);
    for(int i=0;i<count;i++){Mark("Проверка VPS "+(i+1),17+i*10);Call(guards[i]);Call(checks[i]);}
    if(useGre&&match)Call(routerCheck);
    if(!apply){Mark("Предварительные проверки пройдены",100);Report("Проверить GRE сквозным пингом можно после поднятия туннелей. Полная проверка роутера требует активного правила.");return 0;}
    Mark("Сохранение копии на роутере",32);Call(backup);
    if(!exists){Call(ppInstall);rollback.Push(uninstall);}
    if(!match){
     Mark("Добавление правила Podkop Ports",40);Call(add);rollback.Push(discard);Call(commit);rollback.Pop();if(exists)rollback.Push(revert);
    }
    Call(ppStatus);
    if(useGre){
     Mark("Проверка правил GRE на роутере",51);Call(routerCheck);
     for(int i=0;i<count;i++){Mark("Настройка VPS "+(i+1),60+10*i);Call(write[i]);rollback.Push(remove[i]);}
     Mark("Запуск GRE и проверка туннелей",83);Call(router);rollback.Push(cleanup);
     if(manual)Call(pin);
    }
    if(cancelRequested)throw new OperationCanceledException();
    finished=true;
    if(makeLinks){Mark("Создание ярлыков",95);try{Invoke(new Action(CreateLinks));}catch(Exception e){Report("Сеть настроена. Ярлыки не созданы: "+e.GetBaseException().Message);Mark("Сеть настроена. Проверьте ярлыки.",100);return 1;}}
    Mark("Установка завершена",100);return 0;
   }catch(Exception e){
    Report(e.GetBaseException().Message);if(!finished&&rollback.Count>0){
     undoing=true;Mark("Отмена изменений в обратном порядке",0);
     while(rollback.Count>0){var q=rollback.Pop();try{Report("Откат "+q.host+" "+q.args);Call(q);}catch(Exception err){Report("Неполный откат: "+err.Message+". Проверьте остальные узлы вручную.");break;}}
    }
    Mark("Остановлено. Проверьте журнал и состояние узлов.",0);return 1;
   }finally{cancelRequested=false;undoing=false;BeginInvoke(new Action(delegate{stop.Visible=false;next.Visible=true;}));}
  });
 }
 void RemoveAll(){
  GameClosed();var msg=Summary();int n=gre.Checked?(de.Checked?2:1):0;
  var verify=new List<Plan>();var remove=new List<Plan>();
  if(n>0){verify.Add(Probe(0,"managed router "+IP(1)+" "+(n==2?IP(2):"off")));remove.Add(Op("remove",0,false,true));}
  for(int i=1;i<=n;i++){verify.Add(Probe(i,"managed "+(i==1?"pl":"de")+" "+IP(i)));remove.Add(Op("remove",i,false,true));}
  var row=Probe(0,"managed rule "+Client()+" "+game.Value+" "+SectionTag());var del=Op("delete",0,true,true);var commit=Op("apply",0,true,true);
  if(!Confirm(msg+"\r\nБудут удалены выбранные службы GRE, точное правило этого ПК и ярлыки мастера 1.2. Podkop, Hysteria 2, другие правила и копии сохранятся. При недоступности узла удаление может быть частичным.",false))return;
  StartJob("Удаление",delegate{
   foreach(var p in verify)Call(p);foreach(var p in remove)Call(p);
   var key=Call(row).Single(x=>Regex.IsMatch(x,@"^ROW [1-9]\d*$"));del.args="delete "+key.Substring(4);Call(del);Call(commit);
   Invoke(new Action(delegate{Links(true);}));return 0;
  });
 }
}
