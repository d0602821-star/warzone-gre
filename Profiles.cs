using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
partial class WarzoneSetup {
 Control[] Settings(){return new Control[]{scenario,auto,shorts,advanced,addr[0],pc,mac,game,tag,wan,nic[0],lan,mtu,country[1],country[2],addr[1],addr[2],nic[1],nic[2],port[0],port[1],port[2],identity[0],identity[1],identity[2]};}
 string[] Data(){
  return Settings().Select(c=>c is CheckBox?(((CheckBox)c).Checked?"1":"0"):c==scenario?scenario.SelectedIndex.ToString():c.Text).ToArray();
 }
 void StoreSettings(string path){
  if(preview)throw new Exception("Просмотр");
  File.WriteAllLines(path,new[]{"Warzone 1.2"}.Concat(Data().Select(v=>Convert.ToBase64String(Encoding.UTF8.GetBytes(v)))),Encoding.UTF8);
 }
 void ReadSettings(string path){
  if(preview||new FileInfo(path).Length>32768)throw new Exception("Недопустимый профиль.");
  var a=File.ReadAllLines(path,Encoding.UTF8);var ct=Settings();
  if(a.Length!=ct.Length+1||a[0]!="Warzone 1.2")throw new Exception("Откройте профиль версии 1.2.");
  var data=a.Skip(1).Select(x=>Encoding.UTF8.GetString(Convert.FromBase64String(x))).ToArray();
  if(!Regex.IsMatch(data[0],"^[012]$")||data.Any(x=>x.Any(Char.IsControl)))throw new Exception("Проверьте профиль.");
  for(int i=0;i<ct.Length;i++){var n=ct[i] as NumericUpDown;if(n!=null){int v;if(!int.TryParse(data[i],out v)||v<n.Minimum||v>n.Maximum)throw new Exception("Проверьте числа в профиле.");}}
  for(int i=0;i<ct.Length;i++){
   var c=ct[i];if(c is CheckBox)((CheckBox)c).Checked=data[i]=="1";else if(c==scenario)scenario.SelectedIndex=int.Parse(data[i]);else if(c is NumericUpDown)((NumericUpDown)c).Value=int.Parse(data[i]);else c.Text=data[i];
  }
  geo.Checked=false;newip.Clear();watch.Stop();live=false;Configure();Go(0);status.Text="Профиль загружен. Сверьте адреса перед подключением.";
 }
 void LoadProfile(){
  if(polling)return;
  using(var dlg=new OpenFileDialog{Filter="Профиль Warzone|*.wz12",Title="Открывайте только свои профили"})if(dlg.ShowDialog()==DialogResult.OK)ReadSettings(dlg.FileName);
 }
 void SaveProfile(){
  using(var dlg=new SaveFileDialog{Filter="Профиль Warzone|*.wz12",FileName="Моя сеть.wz12",Title="Сохраняются IP, MAC и пути к ключам. Не публикуйте файл."})if(dlg.ShowDialog()==DialogResult.OK){StoreSettings(dlg.FileName);status.Text="Профиль сохранён без паролей и содержимого ключей.";}
 }
 string[] Actions(){return !gre.Checked?new string[0]:de.Checked?new[]{"status","auto","pl","de","hy2"}:new[]{"status","pl","hy2"};}
 void CreateLinks(){
  if(preview||!gre.Checked)return;
  IP(0);if(!Confirm("Создать ярлыки в отдельной папке Warzone 1.2 на рабочем столе? В локальной папке приложения сохранятся адреса, MAC и пути к ключам. Сам EXE должен остаться на месте. Ярлыки для этого роутера будут обновлены.",false))return;
  Links(false);status.Text="Ярлыки созданы на рабочем столе.";
 }
 void Links(bool remove){
  if(preview)return;
  string id=IP(0)+"-"+port[0].Value+"-"+game.Value;
  string path=Path.Combine(folder,id+".wz12");
  string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Warzone 1.2",id);
  var actions=Actions();
  if(!remove){Directory.CreateDirectory(folder);Directory.CreateDirectory(dir);StoreSettings(path);}
  else if(!File.Exists(path))return;
  dynamic ws=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  if(Directory.Exists(dir))foreach(string f in Directory.GetFiles(dir,"Warzone *.lnk")){
   dynamic link=ws.CreateShortcut(f);
   if(((string)link.Arguments).StartsWith("--link "+Q(path)+" ",StringComparison.OrdinalIgnoreCase))File.Delete(f);
  }
  if(remove){File.Delete(path);if(Directory.Exists(dir)&&Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);return;}
  foreach(string m in actions){
   string name=m=="status"?"Статус":ModeName(m);
   foreach(char ch in Path.GetInvalidFileNameChars())name=name.Replace(ch,'_');
   if(name.Length>35)name=name.Substring(0,35);
   string file=Path.Combine(dir,"Warzone "+name+".lnk");if(File.Exists(file))file=Path.Combine(dir,"Warzone "+name+" "+m+".lnk");
   if(File.Exists(file))throw new Exception("Ярлык уже занят.");
   dynamic link=ws.CreateShortcut(file);link.TargetPath=Application.ExecutablePath;link.Arguments="--link "+Q(path)+" "+m;link.WorkingDirectory=folder;link.Save();
  }
 }
}
