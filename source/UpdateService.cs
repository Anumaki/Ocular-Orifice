using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace OcularOrifice {
class UpdateManifest {
 public string version="";
 public string setup_url="";
 public string sha256="";
 public string notes="";
}

static class UpdateService {
 public static string GetManifestUrl(string root) {
  try {
   string file=Path.Combine(root,"update-source.txt");
   if(!File.Exists(file)) return "";
   foreach(string raw in File.ReadAllLines(file,Encoding.UTF8)) {
    string s=(raw??"").Trim();
    if(s.Length==0||s.StartsWith("#")) continue;
    Uri u;
    if(Uri.TryCreate(s,UriKind.Absolute,out u)&&(u.Scheme=="https"||u.Scheme=="http")) return s;
   }
  } catch {}
  return "";
 }

 public static bool IsNewer(string remote,string current) {
  Version a,b;
  if(!TryVersion(remote,out a)||!TryVersion(current,out b)) return false;
  return a.CompareTo(b)>0;
 }

 static bool TryVersion(string s,out Version v) {
  v=null;
  if(String.IsNullOrWhiteSpace(s)) return false;
  s=s.Trim(); if(s.StartsWith("v",StringComparison.OrdinalIgnoreCase)) s=s.Substring(1);
  string[] p=s.Split('.');
  if(p.Length>4)return false;
  while(p.Length<4){s += ".0";p=s.Split('.');}
  return Version.TryParse(s,out v);
 }

 public static async Task<UpdateManifest> CheckAsync(string root,CancellationToken token) {
  string url=GetManifestUrl(root);
  if(String.IsNullOrWhiteSpace(url)) return null;
  using(var http=new HttpClient()) {
   http.Timeout=TimeSpan.FromSeconds(15);
   http.DefaultRequestHeaders.UserAgent.ParseAdd("OcularOrifice/"+Core.Version);
   using(var r=await http.GetAsync(url,token)) {
    r.EnsureSuccessStatusCode();
    string json=await r.Content.ReadAsStringAsync();
    var m=new JavaScriptSerializer().Deserialize<UpdateManifest>(json);
    if(m==null||String.IsNullOrWhiteSpace(m.version)||String.IsNullOrWhiteSpace(m.setup_url)) throw new Exception("Update manifest nije potpun.");
    return m;
   }
  }
 }

 public static async Task<string> DownloadAndVerifyAsync(UpdateManifest m,CancellationToken token) {
  if(m==null) throw new ArgumentNullException("m");
  Uri u; if(!Uri.TryCreate(m.setup_url,UriKind.Absolute,out u)||(u.Scheme!="https"&&u.Scheme!="http")) throw new Exception("Setup URL u manifestu nije validan.");
  string dir=Path.Combine(Path.GetTempPath(),"OcularOrifice","updates"); Directory.CreateDirectory(dir);
  string dest=Path.Combine(dir,"Ocular-Orifice-"+Sanitize(m.version)+"-Setup.exe");
  using(var http=new HttpClient()) {
   http.Timeout=TimeSpan.FromMinutes(10);
   http.DefaultRequestHeaders.UserAgent.ParseAdd("OcularOrifice/"+Core.Version);
   using(var r=await http.GetAsync(m.setup_url,HttpCompletionOption.ResponseHeadersRead,token)) {
    r.EnsureSuccessStatusCode();
    using(var input=await r.Content.ReadAsStreamAsync()) using(var output=File.Create(dest)) {
     byte[] b=new byte[81920]; int n; while((n=await input.ReadAsync(b,0,b.Length,token))>0) await output.WriteAsync(b,0,n,token);
    }
   }
  }
  string expected=(m.sha256??"").Trim();
  if(expected.Length>0) {
   if(expected.Length!=64) throw new Exception("SHA-256 u manifestu nije validan.");
   string actual; using(var sha=SHA256.Create()) using(var fs=File.OpenRead(dest)) actual=BitConverter.ToString(sha.ComputeHash(fs)).Replace("-","");
   if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase)) { try{File.Delete(dest);}catch{} throw new Exception("SHA-256 provera update-a nije prošla."); }
  }
  return dest;
 }

 public static void LaunchInstaller(string setupPath) {
  var psi=new ProcessStartInfo(setupPath,"/SILENT /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute=true };
  Process.Start(psi);
  Application.Exit();
 }

 static string Sanitize(string s) { foreach(char c in Path.GetInvalidFileNameChars()) s=s.Replace(c,'_'); return s; }
}
}
