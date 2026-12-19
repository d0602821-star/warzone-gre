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
 void MonitorPage(){
  var m=pages[4];var hero=Box(m,18,16,718,130,Ink);
  stamp=Txt(hero,18,8,689,25,"",9,Color.FromArgb(118,230,207),true);
  server=Txt(hero,16,32,678,43,"",19,Color.White,true);
  place=Txt(hero,19,77,678,22,"",10,Color.LightSteelBlue);
  route=Txt(hero,19,100,683,26,"",10,Color.White,true);
  for(int i=0;i<2;i++){
   var card=Box(m,18+365*i,159,353,103,Paper);
   area[i]=Txt(card,15,7,320,26,"",11,Muted,true);
   latency[i]=Txt(card,13,35,181,54,"—",24,Ink,true);
   sampleCount[i]=Txt(card,194,41,151,46,"",9,Muted);
  }
  advice=Txt(m,20,269,710,31,"",11,Teal,true);activity=Txt(m,20,301,710,28,"",9,Muted);
  for(int i=0;i<4;i++){var mode=new[]{"auto","pl","de","hy2"}[i];modeButtons[i]=B(m,18+i*181,338,174,mode,delegate{SafeMode(mode);});}
  Tick(m,geo,20,389,695,"Геолокация   ·   передавать IP игрового сервера на ipwho.is",false);geo.Enabled=!preview;
  connect=B(m,18,430,271,"Начать мониторинг",ToggleLive,true);
  Txt(m,302,423,434,49,preview?"Демо. Кнопки меняют только пример на экране.":"Нужен проверенный ключ хоста и вход без запроса пароля.",9,Muted);
 }
 void ShowMonitor(){
  live=preview;
  for(int i=0;i<4;i++){var b=modeButtons[i];b.Text=ModeName(new[]{"auto","pl","de","hy2"}[i]);b.Visible=gre.Checked&&(i==1||i==3||de.Checked);}
  connect.Enabled=gre.Checked;connect.Text=preview?"Следующий пример":"Начать мониторинг";
  if(!de.Checked)demoMode="pl";if(!gre.Checked){Empty("Только Podkop","Для определения матча нужен модуль GRE snapshot на роутере.");return;}
  if(preview){Poll();watch.Start();}else Empty("Мониторинг выключен","Нажмите «Начать мониторинг», чтобы запросить данные у OpenWrt.");
 }
 void Empty(string title,string note){
  server.Text=title;route.Text=place.Text=activity.Text="";stamp.Text=preview?"ПРИМЕР    /    БЕЗ СЕТИ":"WARZONE    /    НЕТ ДАННЫХ";advice.Text=note;
  for(int i=0;i<2;i++){latency[i].Text="—";latency[i].ForeColor=Muted;area[i].Text=NameOf(i+1);sampleCount[i].Text="нет данных";}
 }
 void ToggleLive(){
  if(preview){Poll();return;}
  if(!gre.Checked||polling)return;
  if(!live){IP(0);FindSSH();live=true;connect.Text="Остановить мониторинг";Poll();watch.Start();}
  else{live=false;watch.Stop();ShowMonitor();}
 }
 void SafeMode(string mode){
  try{
   if(!Actions().Contains(mode)||mode=="status")throw new Exception("Режим недоступен.");
   if(preview){demoMode=mode;Poll();return;}
   if(polling||running){status.Text="Дождитесь окончания опроса.";return;}
   GameClosed();var p=Op("remove");p.body=Resource(files[0]);p.args=mode;p.write=true;
   if(!Confirm("Роутер "+p.host+"\r\nПереключить маршрут на «"+ModeName(mode)+"»? Текущие соединения могут прерваться.",false))return;
   StartJob("Смена маршрута",delegate{Call(p);return 0;});
  }catch(Exception e){MessageBox.Show(e.Message);}
 }
 string[] Demo(){
  int n=frame++%4;string pref=de.Checked?demoMode:"pl";if(demoMode=="hy2")pref="hy2";
  string active=pref=="auto"?"pl":pref;
  var rows=new List<string>{"mode="+(active=="hy2"?"hy2":"direct")+" preference="+pref,"vps "+addr[1].Text+" "+(de.Checked?addr[2].Text:"off"),"game 203.0.113.75 44998 "+active+" "+(118+n*2)+" "+(92+n)};
  if(active!="hy2"&&de.Checked)rows.Add("rtt "+(40+n)+" "+(36+n)+" de 5 5");
  return rows.ToArray();
 }
 static string[] Fields(string[] rows,string prefix){return ((rows.FirstOrDefault(x=>x.StartsWith(prefix,StringComparison.Ordinal))??"")+"       ").Split(' ');}
 void Render(string[] rows,string location){
  var state=Fields(rows,"mode=");var g=Fields(rows,"game ");var r=Fields(rows,"rtt ");var h=Fields(rows,"vps ");
  if(state[0]==""){Empty("Нет ответа монитора","Проверьте установку модуля snapshot.");return;}
  bool dual=h[2]!=""&&h[2]!="off";string pref=state[1].Replace("preference=","");
  Empty(g[1]==""?"Ожидание матча":g[1]+":"+g[2],"Пока нет свежих замеров по двум маршрутам.");
  stamp.Text=(preview?"ДЕМО    /    ":"")+"WARZONE     •     "+DateTime.Now.ToString("HH:mm:ss")+"     /     10 с";
  for(int i=0;i<2;i++)area[i].Text=NameOf(i+1)+"   ·   "+(i==1&&!dual?"выключен":h[i+1]);
  route.Text="Режим   "+(state[0]=="mode=hy2"?"Hysteria 2":ModeName(pref));
  if(g[1]==""){advice.Text="Непрерывный поток игрового UDP пока не обнаружен.";return;}
  place.Text=location;route.Text+="      /      Текущий маршрут   "+ModeName(g[3]);
  activity.Text="За 2 секунды     ↑ "+g[4]+"     ↓ "+g[5]+" пакетов     •     Задержка измеряется по UDP вне игры";
  if(state[0]!="mode=direct"){advice.Text="Активен резервный выход через Podkop.";return;}
  if(!dual){advice.Text="Один VPS. Сравнение задержек отключено.";return;}
  double[] v=new double[2];bool both=true;
  for(int i=0;i<2;i++){
   bool ok=double.TryParse(r[i+1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v[i]);both&=ok;
   latency[i].Text=ok?r[i+1]+" мс":"—";sampleCount[i].Text=ok?r[4+i]+" из 5 ответов":"нет ответа";
  }
  if(both&&v[0]!=v[1]){latency[0].ForeColor=v[0]<v[1]?Teal:Red;latency[1].ForeColor=v[1]<v[0]?Teal:Red;}
  if(pref=="auto"&&(r[3]=="pl"||r[3]=="de"))advice.Text="Auto для нового соединения   →   "+ModeName(r[3])+"    •    Текущий матч сохраняет маршрут";
  else if(pref!="auto")advice.Text="Маршрут выбран вручную.";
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
 void Poll(){
  if(page!=4||polling||running||!gre.Checked)return;
  if(preview){Render(Demo(),"Германия, Франкфурт   ·   вымышленные данные");return;}
  if(!live)return;Plan p;
  try{p=Probe(0,"snapshot");p.quiet=true;}catch(Exception e){Empty("Проверьте параметры",e.Message);return;}
  polling=true;bool lookup=geo.Checked;var rows=new List<string>();p.collect=rows.Add;
  Task.Factory.StartNew(delegate{
   string err="",location="";
   try{if(RunSsh(p)!=0)throw new Exception("Проверьте SSH, ключ хоста и /etc/wz18/snapshot.");
    string ip=Fields(rows.ToArray(),"game ")[1];if(lookup&&ip!="")location=GeoLocation(ip);
   }catch(Exception e){err=e.Message;}
   if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(delegate{polling=false;if(page!=4||!live)return;if(err!="")Empty("Нет связи с роутером",err);else Render(rows.ToArray(),geo.Checked?location:"");}));
  });
 }
}
