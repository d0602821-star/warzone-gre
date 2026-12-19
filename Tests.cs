using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Drawing.Imaging;
partial class WarzoneSetup {
 static void Assert(bool success,string label){if(!success)throw new Exception(label);}
 void Tests(){
  Assert(preview,"preview");Assert(!profileLoad.Enabled&&!profileSave.Enabled&&!go.Enabled&&!geo.Enabled,"preview controls");foreach(string f in files.Concat(new[]{"checks.sh"}))Assert(Resource(f).Length>500,f);
  for(int s=0;s<3;s++){
   scenario.SelectedIndex=s;Go(3);newip.Text="203.0.113.15";
   Deploy(false);Assert(Actions().Length==new[]{0,3,5}[s],"links");Assert(Summary().Contains("3074"),"summary");
   Go(5);Assert(jobs.Items.Count==new[]{15,24,27}[s],"jobs "+jobs.Items.Count);
   foreach(Job j in jobs.Items){
    var p=Prepare(j);
    if(j.cmd=="router")Assert(p.answers.Count==10&&p.Answer("IPv4 второго VPS")== (s==2?addr[2].Text:"off"),"router");
    if(j.cmd=="vps")Assert(p.answers.Count==7,"vps");
    if(j.cmd=="add")Assert(p.args=="add 192.168.10.50 udp src 3074 gaming_proxy","pp");
   }
   Go(4);watch.Stop();
  }
  Go(5);changeTarget.SelectedIndex=1;ReviewJob();Assert(Op("plan-change").Answer("Сменить pl или de?")=="de","second VPS");Go(4);watch.Stop();
  Assert(latency[1].ForeColor==Teal&&latency[0].ForeColor==Red,"rtt");SafeMode("hy2");Assert(route.Text.Contains("Hysteria"),"hy2");
  SafeMode("de");Assert(route.Text.Contains("Германия"),"de");SafeMode("auto");
  Render(new[]{"mode=direct preference=auto","vps 198.51.100.1 off"},"");Assert(server.Text.Contains("Ожидание"),"idle");
  Render(new[]{"mode=direct preference=auto","vps 198.51.100.1 192.0.2.1","game 203.0.113.75 44998 unknown 56 34","rtt - 32 pl 0 5"},"");Assert(latency[0].Text=="—"&&route.Text.Contains("подтверждён"),"missing");
  bool refused=false;try{RunSsh(new Plan());}catch(Exception e){refused=e.Message=="Просмотр";}Assert(refused,"isolation");
  tag.Text="bad;tag";refused=false;try{SectionTag();}catch{refused=true;}Assert(refused,"section");
  tag.Text="gaming_proxy";advanced.Checked=true;Go(5);Assert(manage.Visible||!Visible,"advanced");
 }
}
