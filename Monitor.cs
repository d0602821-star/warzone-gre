using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.Web.Script.Serialization;
partial class WarzoneSetup {
 string demoMode="auto",lastGeo="",lastLocation="";
 int seed;
 void MonitorPage(){
  var m=pages[4];m.Size=new Size(994,682);
  var hero=Box(m,14,10,966,83,Paper);
  stamp=Txt(hero,15,4,392,22,"",9,Color.FromArgb(118,230,207),true);
  server=Txt(hero,13,23,388,34,"",16,Color.White,true);
  place=Txt(hero,15,56,376,22,"",9,Color.LightSteelBlue);
  route=Txt(hero,600,5,350,46,"",10,Color.White,true);
  activity=Txt(hero,600,53,350,24,"",9,Color.LightSteelBlue);
  for(int i=0;i<2;i++){
   var card=Box(m,14+488*i,101,478,60,Paper);
   Color tone=i==0?Teal:Blue;
   Box(card,0,0,4,60,tone);
   area[i]=Txt(card,12,4,300,25,"",10,tone,true);
   sampleCount[i]=Txt(card,12,29,300,24,"",9,Muted);
   latency[i]=Txt(card,309,1,166,57,"—",23,tone,true);
  }
  plot.Font=Face(10,false);
  Add(m,plot,14,166,966,334,"");
  advice=Txt(m,16,502,955,30,"",10,Teal,true);
  for(int i=0;i<4;i++){var mode=new[]{"auto","pl","de","hy2"}[i];modeButtons[i]=B(m,14+i*243,537,237,mode,delegate{SafeMode(mode);});}
  Tick(m,geo,16,583,718,"Геолокация   ·   передавать IP игрового сервера на ipwho.is",false);geo.Enabled=!preview;geo.Visible=!preview;
  if(preview)Txt(m,16,583,930,30,"Геолокация отключена. Адреса и задержки в примере вымышлены.",10,Muted);
  connect=B(m,14,627,252,"Начать мониторинг",ToggleLive,true);
  Txt(m,292,620,676,52,preview?"Демо без сети. Наведите курсор на график для сравнения.":"Нужен вход по SSH без пароля и проверенный ключ хоста.",10,Muted);
 }
 void ShowMonitor(){
  live=preview;plot.Reset("");plot.Message="История задержки появится после начала замеров";
  for(int i=0;i<4;i++){var b=modeButtons[i];b.Text=ModeName(new[]{"auto","pl","de","hy2"}[i]);b.Visible=gre.Checked&&(i==1||i==3||de.Checked);}
  connect.Enabled=gre.Checked;connect.Text=preview?"Следующий пример":"Начать мониторинг";
  demoMode=de.Checked?"auto":"pl";if(!gre.Checked){Empty("Только Podkop","Для определения матча нужен модуль GRE snapshot на роутере.");return;}
  if(preview){frame=0;SeedDemo();watch.Start();}else Empty("Мониторинг выключен","Нажмите «Начать мониторинг», чтобы запросить данные у OpenWrt.");
 }
 void Empty(string title,string note){
  foreach(var b in modeButtons){b.BackColor=Paper;b.ForeColor=Ink;}plot.Reset("");plot.Message=title;
  ClearLabels(title,note);
 }
 void ClearLabels(string title,string note){
  stamp.ForeColor=Color.FromArgb(118,230,207);server.Text=title;route.Text=place.Text=activity.Text="";stamp.Text=preview?"ПРИМЕР    /    БЕЗ СЕТИ":"WARZONE    /    НЕТ ДАННЫХ";advice.Text=note;
  for(int i=0;i<2;i++){sampleCount[i].ForeColor=Muted;latency[i].Text="—";latency[i].ForeColor=Muted;area[i].Text=NameOf(i+1);sampleCount[i].Text="нет данных";}
 }
 void SeedDemo(){
  plot.Reset("");frame+=3;
  for(seed=29;seed>0;seed--)Poll();
  Poll();
 }
 void ToggleLive(){
  if(preview){SeedDemo();return;}
  if(polling){status.Text="Дождитесь ответа на текущий запрос.";return;}if(!gre.Checked)return;
  if(!live){IP(0);FindSSH();live=true;connect.Text="Остановить мониторинг";Poll();watch.Start();}
  else{live=false;watch.Stop();ShowMonitor();}
 }
 void SafeMode(string mode){
  try{
   if(!Actions().Contains(mode)||mode=="status")throw new Exception("Режим недоступен.");
   if(preview){demoMode=mode;SeedDemo();return;}
   if(polling||running){status.Text="Дождитесь окончания опроса.";return;}
   GameClosed();var p=Op("remove");p.body=Resource(files[0]);p.args=mode;p.write=true;
   if(!Confirm("Роутер "+p.host+"\r\nПереключить маршрут на «"+ModeName(mode)+"»? Текущие соединения могут прерваться.",false))return;
   StartJob("Смена маршрута",delegate{Call(p);return 0;});
  }catch(Exception e){MessageBox.Show(e.Message);}
 }
 string[] Demo(){
  int n=frame++%30;string pref=de.Checked?demoMode:"pl";if(demoMode=="hy2")pref="hy2";
  string active=pref=="auto"?"pl":pref;
  var rows=new List<string>{"mode="+(active=="hy2"?"hy2":"direct")+" preference="+pref,"vps "+addr[1].Text+" "+(de.Checked?addr[2].Text:"off"),"game 203.0.113.75 44998 "+active+" "+(118+n*2)+" "+(92+n)};
  if(active!="hy2"&&de.Checked){
   int a=40+(int)(Math.Sin(n*1.52)*3)+(n==9?10:n==23?6:0);
   int b=35+(int)(Math.Cos(n*1.19)*3)+(n==16?8:0);
   rows.Add("rtt "+a+" "+b+(a<b?" pl":" de")+" 5 5");
  }
  return rows.ToArray();
 }
 static string[] Fields(string[] rows,string prefix){return ((rows.FirstOrDefault(x=>x.StartsWith(prefix,StringComparison.Ordinal))??"")+"       ").Split(' ');}
 void Render(string[] rows,string location){
  var state=Fields(rows,"mode=");var g=Fields(rows,"game ");var r=Fields(rows,"rtt ");var h=Fields(rows,"vps ");
  if(state[0]==""){Empty("Нет ответа монитора","Проверьте установку модуля snapshot.");return;}
  bool dual=h[2]!=""&&h[2]!="off";string pref=state[1].Replace("preference=","");
  ClearLabels(g[1]==""?"Ожидание матча":g[1]+":"+g[2],"Пока нет свежих замеров по двум маршрутам.");
  stamp.Text=(preview?"ДЕМО":"SSH  •  ответ получен")+"     /     "+DateTime.Now.ToString("HH:mm:ss");
  for(int i=0;i<2;i++){
   area[i].Text=(i==0?"━━  ":"┄┄  ")+NameOf(i+1);
   latency[i].ForeColor=i==0?Teal:Blue;
  }
  route.Text="Режим    "+(state[0]=="mode=hy2"?"Hysteria 2":ModeName(pref));
  for(int i=0;i<4;i++){
   bool selected=(state[0]=="mode=hy2"?"hy2":pref)==new[]{"auto","pl","de","hy2"}[i];
   modeButtons[i].BackColor=selected?Accent:Paper;
   modeButtons[i].ForeColor=selected?Color.White:Ink;
  }
  if(g[1]==""){EmptyGraph("Ожидание игрового трафика UDP");return;}
  place.Text=location==""?"Игровой сервер":location;
  route.Text+="\nМаршрут    "+ModeName(g[3]);
  activity.Text="За 2 с      ↑ "+g[4]+"      ↓ "+g[5]+" пакетов";
  if(state[0]!="mode=direct"){EmptyGraph("Резерв Podkop активен. Замеры GRE недоступны.");return;}
  if(!dual){EmptyGraph("Один VPS. Сравнение задержек отключено.");return;}
  string key=String.Join("/",g[1],g[2],h[1],h[2]);
  double?[] v=new double?[2];
  for(int i=0;i<2;i++){
   double value; int replies;
   bool valid=int.TryParse(r[4+i],out replies)&&replies>=0&&replies<=5;
   if(valid&&replies>0&&double.TryParse(r[i+1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)&&value>=0&&value<60000)
    v[i]=value;
   latency[i].Text=v[i].HasValue?v[i].Value+" мс":"—";
   sampleCount[i].Text=valid?replies+" из 5 ответов  ·  "+h[i+1]:"нет замера  ·  "+h[i+1];
   sampleCount[i].ForeColor=valid&&replies<5?Red:Muted;
  }

  plot.Message="Нет свежих данных по задержке UDP";
  plot.Append(key,DateTime.Now.AddSeconds(-seed*10),v[0],v[1],NameOf(1),NameOf(2));
  if(!v[0].HasValue||!v[1].HasValue)advice.Text="Неполные данные UDP. Пропуски на графике не означают нулевой пинг.";
  else if(pref=="auto"&&(r[3]=="pl"||r[3]=="de"))advice.Text="Auto рекомендует "+ModeName(r[3])+" для нового соединения. Маршрут матча сохранён.";
  else advice.Text="Разница задержек   "+Math.Abs(v[0].Value-v[1].Value).ToString("0.#")+" мс";
 }
 void EmptyGraph(string message){
  plot.Reset("");plot.Message=message;
  advice.Text="Сравнение доступно во время матча с двумя серверами GRE.";
 }
 string GeoLocation(string ip){
  if(lastGeo==ip)return lastLocation;
  try{
   ip=IP(ip,"сервер",true);
   var req=(HttpWebRequest)WebRequest.Create("https://ipwho.is/"+ip);req.Timeout=3000;req.ReadWriteTimeout=3000;req.AllowAutoRedirect=false;
   using(var resp=req.GetResponse())using(var rdr=new StreamReader(resp.GetResponseStream())){
    var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(rdr.ReadToEnd());
    if(data.ContainsKey("city")&&data.ContainsKey("country")){lastGeo=ip;return lastLocation=data["country"]+", "+data["city"];}
   }
  }catch{}return "Город не определён";
 }
 void ConnectionError(string error){
  ClearLabels("Нет связи с роутером",error);
  stamp.Text="ОШИБКА SSH    /    "+DateTime.Now.ToString("HH:mm:ss");
  stamp.ForeColor=Color.LightSalmon;
  foreach(var b in modeButtons){b.BackColor=Paper;b.ForeColor=Ink;}
  plot.Gap();
 }
 void Poll(){
  if(page!=4||polling||running||!gre.Checked)return;
  if(preview){Render(Demo(),"Германия, Франкфурт   ·   вымышленные данные");return;}
  if(!live)return;Plan p;
  try{p=Probe(0,"snapshot");p.quiet=true;}catch(Exception e){Empty("Проверьте параметры",e.Message);return;}
  stamp.Text="Запрос данных…";polling=true;bool lookup=geo.Checked;var rows=new List<string>();p.collect=rows.Add;
  Task.Factory.StartNew(delegate{
   string err="",location="";
   try{if(RunSsh(p)!=0)throw new Exception("Проверьте SSH, ключ хоста и /etc/wz18/snapshot.");
    string ip=Fields(rows.ToArray(),"game ")[1];if(lookup&&ip!="")location=GeoLocation(ip);
   }catch(Exception e){err=e.Message;}
   if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(delegate{polling=false;if(page!=4||!live)return;if(err!="")ConnectionError(err);else Render(rows.ToArray(),geo.Checked?location:"");}));
  });
 }
}
