using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Drawing.Imaging;
partial class WarzoneSetup {
 static void Assert(bool success,string label){if(!success)throw new Exception(label);}
 void CaptureScreen(string name){
  if(Environment.GetEnvironmentVariable("GRE_SCREEN")!="1")return;
  Opacity=0;ShowInTaskbar=false;Show();Application.DoEvents();
  using(var bmp=new Bitmap(Width,Height)){
   DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
   bmp.Save("screenshots/"+name+".png",ImageFormat.Png);
  }
 }
 void Tests(){
  Assert(preview,"preview");Assert(!profileLoad.Enabled&&!profileSave.Enabled&&!go.Enabled&&!geo.Enabled,"preview controls");foreach(string f in files.Concat(new[]{"checks.sh"}))Assert(Resource(f).Length>500,f);
  for(int s=0;s<3;s++){
   scenario.SelectedIndex=s;Go(3);newip.Text="203.0.113.15";
   if(Environment.GetEnvironmentVariable("GRE_SCREEN")!="1")Deploy(false);Assert(Actions().Length==new[]{0,3,5}[s],"links");Assert(Summary().Contains("3074"),"summary");
   Go(5);Assert(jobs.Items.Count==new[]{15,24,27}[s],"jobs "+jobs.Items.Count);
   foreach(Job j in jobs.Items){
    var p=Prepare(j);
    if(j.cmd=="router")Assert(p.answers.Count==10&&p.Answer("IPv4 второго VPS")== (s==2?addr[2].Text:"off"),"router");
    if(j.cmd=="vps")Assert(p.answers.Count==7,"vps");
    if(j.cmd=="add")Assert(p.args=="add 192.168.10.50 udp src 3074 gaming_proxy","pp");
   }
   Go(4);watch.Stop();
  }
  if(Environment.GetEnvironmentVariable("GRE_SCREEN")=="1"){
   Go(0);CaptureScreen("01-scenario");
   Go(1);CaptureScreen("02-router");advanced.Checked=true;CaptureScreen("02a-router-advanced");
   advanced.Checked=false;Go(2);CaptureScreen("03-vps");advanced.Checked=true;CaptureScreen("03a-vps-advanced");
   advanced.Checked=false;Go(5);CaptureScreen("06-service");advanced.Checked=true;CaptureScreen("06a-service-advanced");
   advanced.Checked=false;Go(3);CaptureScreen("04-install");Simulate(true);
   var timeout=System.Diagnostics.Stopwatch.StartNew();
   bool saved=false;
   while((progress.Value<100||!install.Enabled)&&timeout.ElapsedMilliseconds<12000){
    Application.DoEvents();System.Threading.Thread.Sleep(15);
    if(!saved&&progress.Value>=50){CaptureScreen("04a-progress");saved=true;}
   }
   Assert(saved&&install.Enabled&&progress.Value==100,"demo");CaptureScreen("04b-done");
  }
  Go(5);changeTarget.SelectedIndex=1;ReviewJob();Assert(Op("plan-change").Answer("Сменить pl или de?")=="de","second VPS");Go(4);watch.Stop();
  Assert(plot.Count==30&&latency[1].ForeColor==Blue&&latency[0].ForeColor==Teal,"rtt");CaptureScreen("05-monitor");SafeMode("hy2");CaptureScreen("05a-hy2");Assert(route.Text.Contains("Hysteria"),"hy2");
  SafeMode("de");Assert(route.Text.Contains("Германия"),"de");SafeMode("auto");
  Render(new[]{"mode=direct preference=auto","vps 198.51.100.1 off"},"");Assert(server.Text.Contains("Ожидание"),"idle");
  Render(new[]{"mode=direct preference=auto","vps 198.51.100.1 192.0.2.1","game 203.0.113.75 44998 unknown 56 34","rtt - 32 pl 0 5"},"");Assert(latency[0].Text=="—"&&route.Text.Contains("подтверждён"),"missing");
  Assert(plot.Count==1,"new match");
  for(int n=0;n<65;n++) Poll();
  Assert(plot.Count==60,"history limit");ConnectionError("test");Assert(plot.Count==60&&stamp.Text.Contains("SSH")&&latency[0].Text=="—","gap");
  Render(new[]{"mode=direct preference=pl","vps 198.51.100.1 off","game 203.0.113.1 33333 pl 51 77"},"");
  Assert(plot.Count==0&&plot.Message.Contains("Один"),"single");
  Render(new string[0],"");
  Assert(plot.Count==0&&server.Text.Contains("Нет ответа"),"offline");
  bool refused=false;try{RunSsh(new Plan());}catch(Exception e){refused=e.Message=="Просмотр";}Assert(refused,"isolation");
  tag.Text="bad;tag";refused=false;try{SectionTag();}catch{refused=true;}Assert(refused,"section");
  tag.Text="gaming_proxy";advanced.Checked=true;Go(5);Assert(manage.Visible||!Visible,"advanced");
 }
}
