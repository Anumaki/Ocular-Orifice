using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace OcularOrifice {
class PlaylistEntry {
 public int Index;
 public string Id="";
 public string Title="";
 public string Duration="";
}

class PreviewInfo {
 public string Title="",Uploader="",Thumbnail="",Kind="VIDEO",Duration="";
 public int Width,Height,Count;
 public List<PlaylistEntry> Entries=new List<PlaylistEntry>();
}


class PreflightResult {
 public string FormatId="",Resolution="",VCodec="",ACodec="",PredictedFile="";
}

class MediaSummary {
 public string FilePath="",VideoCodec="",AudioCodec="",FormatId="";
 public int Width,Height;
 public double Fps;
}

class AppSettings {
 public string DownloadFolder="";
 public string Theme="white";
 public string Language="en";
 public bool ExtensionGuideShown=false;
 public bool RememberMode=true;
 public string Mode="Video · MP4";
 public string Quality="MP4 Editing";
 public int FilenameLength=100;
 public bool Subtitles=true;
 public bool Description=true;
 public bool AutoPreview=true;
 public bool AutoUpdate=true;
 public string LastUpdateCheckUtc="";
 public bool AutoAppUpdate=true;
 public string LastAppUpdateCheckUtc="";

 public static AppSettings Load(string root) {
  var s=new AppSettings();
  s.DownloadFolder=Path.Combine(root,"Downloads");
  string file=Path.Combine(root,"settings.json");
  try{
   if(File.Exists(file)){
    var loaded=new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(file,Encoding.UTF8));
    if(loaded!=null)s=loaded;
   } else {
    string oldFolder=Path.Combine(root,"folder.txt");
    string oldTheme=Path.Combine(root,"theme.txt");
    if(File.Exists(oldFolder)){string v=File.ReadAllText(oldFolder).Trim();if(!String.IsNullOrWhiteSpace(v))s.DownloadFolder=v;}
    if(File.Exists(oldTheme)&&File.ReadAllText(oldTheme).Trim().Equals("dark",StringComparison.OrdinalIgnoreCase))s.Theme="dark";
   }
  }catch{}
  if(String.IsNullOrWhiteSpace(s.DownloadFolder))s.DownloadFolder=Path.Combine(root,"Downloads");
  if(s.FilenameLength<48||s.FilenameLength>180)s.FilenameLength=100;
  if(s.Theme!="dark")s.Theme="white";
  s.Language=L.Normalize(s.Language);
  if(String.IsNullOrWhiteSpace(s.Mode))s.Mode="Video · MP4";
  if(String.IsNullOrWhiteSpace(s.Quality))s.Quality="MP4 Editing";
  return s;
 }

 public void Save(string root) {
  string json=new JavaScriptSerializer().Serialize(this);
  File.WriteAllText(Path.Combine(root,"settings.json"),json,new UTF8Encoding(false));
 }

 public AppSettings Clone() {
  return new AppSettings{
   ExtensionGuideShown=ExtensionGuideShown,DownloadFolder=DownloadFolder,Theme=Theme,Language=Language,RememberMode=RememberMode,Mode=Mode,Quality=Quality,
   FilenameLength=FilenameLength,Subtitles=Subtitles,Description=Description,AutoPreview=AutoPreview,
   AutoUpdate=AutoUpdate,LastUpdateCheckUtc=LastUpdateCheckUtc,AutoAppUpdate=AutoAppUpdate,LastAppUpdateCheckUtc=LastAppUpdateCheckUtc
  };
 }
}
}
