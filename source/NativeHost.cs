using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

class NativeHostProgram {
 static int ReadExact(Stream stream, byte[] buffer, int offset, int count) {
  int total=0;
  while(total<count) {
   int n=stream.Read(buffer,offset+total,count-total);
   if(n<=0)break;
   total+=n;
  }
  return total;
 }
 static void WriteMessage(Dictionary<string,object> message) {
  string json=new JavaScriptSerializer().Serialize(message);
  byte[] data=Encoding.UTF8.GetBytes(json);
  byte[] length=BitConverter.GetBytes(data.Length);
  Stream output=Console.OpenStandardOutput();
  output.Write(length,0,length.Length);
  output.Write(data,0,data.Length);
  output.Flush();
 }
 static bool ValidYouTubeUrl(string value) {
  Uri u;
  if(!Uri.TryCreate(value,UriKind.Absolute,out u))return false;
  if(u.Scheme!="http"&&u.Scheme!="https")return false;
  string h=u.Host.ToLowerInvariant();
  return h=="youtu.be"||h=="youtube.com"||h.EndsWith(".youtube.com");
 }
 static string Quote(string value) {
  return "\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
 }
 static void Main(string[] args) {
  try {
   Stream input=Console.OpenStandardInput();
   byte[] length=new byte[4];
   if(ReadExact(input,length,0,4)!=4)return;
   int size=BitConverter.ToInt32(length,0);
   if(size<=0||size>65536){WriteMessage(new Dictionary<string,object>{{"ok",false},{"error","Invalid message size"}});return;}
   byte[] payload=new byte[size];
   if(ReadExact(input,payload,0,size)!=size)return;
   string json=Encoding.UTF8.GetString(payload);
   var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
   object v;string url=d!=null&&d.TryGetValue("url",out v)&&v!=null?Convert.ToString(v):null;
   string root=AppDomain.CurrentDomain.BaseDirectory;
   string exe=Path.Combine(root,"OcularOrifice.exe");
   if(!ValidYouTubeUrl(url)){WriteMessage(new Dictionary<string,object>{{"ok",false},{"error","Not a YouTube URL"}});return;}
   if(!File.Exists(exe)){WriteMessage(new Dictionary<string,object>{{"ok",false},{"error","OcularOrifice.exe not found"}});return;}
   Process.Start(new ProcessStartInfo(exe,Quote(url)){UseShellExecute=true,WorkingDirectory=root});
   WriteMessage(new Dictionary<string,object>{{"ok",true}});
  } catch(Exception ex) {
   try{WriteMessage(new Dictionary<string,object>{{"ok",false},{"error",ex.Message}});}catch{}
  }
 }
}
