using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OcularOrifice {
static class Core {
 public const string Version="1.5.4";
 public const string NativeHostName="com.ocularorifice.host";
 public const string BrowserExtensionId="gebjnlbidnfblgfehefaodflidhboalh";

 public static string Quote(string s) {
  return "\"" + Regex.Replace(s, "(\\\\*)\"", "$1$1\\\"").TrimEnd('\\') + new string('\\', s.Reverse().TakeWhile(c => c == '\\').Count()*2) + "\"";
 }
 public static bool ValidUrl(string s) {
  Uri u;
  return Uri.TryCreate(s,UriKind.Absolute,out u) && (u.Scheme=="https" || u.Scheme=="http") && !String.IsNullOrEmpty(u.Host) && !s.Any(Char.IsControl);
 }
 public static bool IsYoutubeUrl(string s) {
  Uri u;if(!Uri.TryCreate(s,UriKind.Absolute,out u))return false;
  string h=u.Host.ToLowerInvariant();
  return h=="youtu.be"||h=="youtube.com"||h.EndsWith(".youtube.com");
 }
 public static bool HasPlaylist(string s) {
  Uri u;if(!Uri.TryCreate(s,UriKind.Absolute,out u))return false;
  return u.AbsolutePath.IndexOf("/playlist",StringComparison.OrdinalIgnoreCase)>=0 || Regex.IsMatch(u.Query,@"(?:^|[?&])list=[^&]+",RegexOptions.IgnoreCase);
 }
 public static bool IsExplicitPlaylist(string s) {
  Uri u;return Uri.TryCreate(s,UriKind.Absolute,out u)&&u.AbsolutePath.IndexOf("/playlist",StringComparison.OrdinalIgnoreCase)>=0;
 }
 public static string InstanceKey(string root) {
  unchecked{uint h=2166136261;foreach(char c in root.ToLowerInvariant()){h^=c;h*=16777619;}return h.ToString("x8",CultureInfo.InvariantCulture);}
 }
 public static string PipeName(string root) { return "OcularOrifice-"+InstanceKey(root); }
 public static string ExtractIncomingUrl(string[] args) {
  if(args==null||args.Length==0)return null;
  string raw=args[0];
  if(ValidUrl(raw))return raw;
  Uri u;
  if(Uri.TryCreate(raw,UriKind.Absolute,out u)&&u.Scheme.Equals("ocularorifice",StringComparison.OrdinalIgnoreCase)){
   var m=Regex.Match(u.Query,@"(?:^|[?&])url=([^&]+)",RegexOptions.IgnoreCase);
   if(m.Success){string v=Uri.UnescapeDataString(m.Groups[1].Value.Replace("+"," "));if(ValidUrl(v))return v;}
  }
  return null;
 }
 public static bool SendToExisting(string pipe,string value,int timeout) {
  try{
   using(var c=new System.IO.Pipes.NamedPipeClientStream(".",pipe,System.IO.Pipes.PipeDirection.Out)){
    c.Connect(timeout);
    using(var w=new StreamWriter(c,new System.Text.UTF8Encoding(false))){w.AutoFlush=true;w.WriteLine(value);return true;}
   }
  }catch{return false;}
 }

 public static string[] PreviewArgs(string url,string bin,bool playlist) {
  var a=new List<string>{
   "--ignore-config","--no-plugin-dirs","--no-colors","--quiet","--no-warnings","--skip-download","--dump-single-json",
   "--remote-components","ejs:npm","--js-runtimes","deno:"+Path.Combine(bin,"deno.exe")
  };
  if(playlist)a.AddRange(new[]{"--yes-playlist","--flat-playlist"});else a.Add("--no-playlist");
  a.Add("--");a.Add(url);return a.ToArray();
 }

 public static string OutputTemplate(bool playlist,int filenameLength) {
  filenameLength=Math.Max(48,Math.Min(180,filenameLength));
  string titleTemplate="%(title)."+filenameLength.ToString(CultureInfo.InvariantCulture)+"B [%(id)s]";
  return playlist
   ? "%(playlist_title).120B\\%(playlist_index)03d - "+titleTemplate+".%(ext)s"
   : titleTemplate+"\\"+titleTemplate+".%(ext)s";
 }

 static void AddProviderArgs(List<string> a,string pluginDir,string bin) {
  a.AddRange(new[]{
   "--ignore-config","--no-plugin-dirs","--plugin-dirs",pluginDir,
   "--remote-components","ejs:npm",
   "--extractor-args","youtubepot-bgutilhttp:base_url=http://127.0.0.1:4416",
   "--ffmpeg-location",bin,"--js-runtimes","deno:"+Path.Combine(bin,"deno.exe")
  });
 }

 static void AddFormatArgs(List<string> a,string mode,string quality) {
  bool audio=mode.StartsWith("Audio",StringComparison.OrdinalIgnoreCase);
  if(audio){
   a.AddRange(new[]{"-f","ba/b","-x","--audio-format",mode.IndexOf("WAV",StringComparison.OrdinalIgnoreCase)>=0?"wav":"mp3"});
   if(mode.IndexOf("MP3",StringComparison.OrdinalIgnoreCase)>=0)a.AddRange(new[]{"--audio-quality","0"});
   return;
  }
  if(quality=="Best"){
   // Rank by resolution, including combined streams. MP4 is a container, not a codec guarantee.
   a.AddRange(new[]{"-f","bv*+ba/b","-S","res,fps","--merge-output-format","mp4","--remux-video","mp4"});
  } else if(quality=="MP4 Editing"){
   // Prefer H.264/AAC at equal resolution; this is not a transcoding preset.
   a.AddRange(new[]{"-f","bv*+ba/b","-S","res,vcodec:h264,fps,acodec:aac","--merge-output-format","mp4","--remux-video","mp4"});
  } else {
   string cap=quality=="1080p"?"1080":"720";
   a.AddRange(new[]{"-f","bv*[height<="+cap+"]+ba/b[height<="+cap+"]","-S","res,vcodec:h264,fps,acodec:aac","--merge-output-format","mp4","--remux-video","mp4"});
  }
 }

 public static string[] PreflightArgs(string url,string folder,string bin,string pluginDir,string mode,string quality,int filenameLength) {
  var a=new List<string>();AddProviderArgs(a,pluginDir,bin);
  a.AddRange(new[]{
   "--no-playlist","--no-colors","--simulate","--check-formats","--windows-filenames",
   "--trim-filenames",Math.Max(48,Math.Min(180,filenameLength)).ToString(CultureInfo.InvariantCulture),
   "-P",folder,"-o",OutputTemplate(false,filenameLength)
  });
  AddFormatArgs(a,mode,quality);
  a.Add("--print");a.Add("PRECHECK:%(format_id)s|%(resolution)s|%(vcodec)s|%(acodec)s");
  a.Add("--print");a.Add("PREFILE:%(filename)s");
  a.Add("--");a.Add(url);return a.ToArray();
 }

 public static string[] Args(string url,string folder,string bin,string providerRoot,string pluginDir,string mode,string quality,bool playlist,string playlistItems,int filenameLength,bool subtitles,bool description,bool forceOverwrites) {
  filenameLength=Math.Max(48,Math.Min(180,filenameLength));
  var a=new List<string>();AddProviderArgs(a,pluginDir,bin);
  a.AddRange(new[]{
   playlist?"--yes-playlist":"--no-playlist",
   "--no-colors","--newline","--progress",
   "--progress-template","download:PROGRESS:%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
   "--retries","20","--fragment-retries","20","--extractor-retries","5",
   "--retry-sleep","http:exp=1:10","--retry-sleep","fragment:exp=1:10",
   "--socket-timeout","30","-N","2","--windows-filenames","--trim-filenames",filenameLength.ToString(CultureInfo.InvariantCulture),
   "-P",folder,"-o",OutputTemplate(playlist,filenameLength)
  });

  // Kept for backwards compatibility with old build/tests. 1.4.8.1 normally stages
  // single downloads and promotes them atomically instead of overwriting in-place.
  if(forceOverwrites)a.Add("--force-overwrites");
  if(playlist && !String.IsNullOrWhiteSpace(playlistItems)){
   a.Add("--playlist-items");a.Add(playlistItems);
  }
  if(playlist){a.Add("--print");a.Add("before_dl:ITEM:%(playlist_index)s/%(playlist_count)s:%(title)s");}

  // Media download must not depend on optional subtitles/description.
  // Optional sidecars are fetched separately after the verified media has been promoted.
  AddFormatArgs(a,mode,quality);
  a.Add("--");a.Add(url);return a.ToArray();
 }

 // Staged files use a short name; the preflight path supplies the final title.
 public static string[] StagedArgs(string[] args) {
  var result=(string[])args.Clone();
  for(int i=0;i<result.Length-1;i++)if(result[i]=="-o"){result[i+1]="media.%(ext)s";return result;}
  throw new InvalidOperationException("Missing download output template.");
 }

 // Pin the checked format IDs so a second extraction cannot silently choose a fallback.
 public static string[] PinFormat(string[] args,string formatId) {
  if(String.IsNullOrWhiteSpace(formatId)||!Regex.IsMatch(formatId,@"^[A-Za-z0-9_.-]+(?:\+[A-Za-z0-9_.-]+)*$"))
   throw new InvalidOperationException("The checked format ID is missing or invalid.");
  var result=(string[])args.Clone();
  for(int i=0;i<result.Length-1;i++)if(result[i]=="-f"){result[i+1]=formatId;return result;}
  throw new InvalidOperationException("Missing format selector.");
 }

 public static bool LowResolution(string resolution,string quality) {
  int w,h;ParseResolution(resolution,out w,out h);
  // Use the long edge so cropped widescreen HD and portrait video remain valid.
  return w<=0||h<=0||Math.Max(w,h)<(quality=="1080p"?1920:1280);
 }

 public static void ParseResolution(string resolution,out int width,out int height) {
  width=height=0;var m=Regex.Match(resolution??"",@"^(\d+)[x×](\d+)$");
  if(m.Success){Int32.TryParse(m.Groups[1].Value,out width);Int32.TryParse(m.Groups[2].Value,out height);}
 }

 public static bool MatchesResolution(string resolution,int width,int height) {
  int w,h;ParseResolution(resolution,out w,out h);
  return w>0&&h>0&&width==w&&height==h;
 }

 public static string[] SidecarArgs(string url,string folder,string bin,string pluginDir,bool playlist,string playlistItems,int filenameLength,bool subtitles,bool description) {
  filenameLength=Math.Max(48,Math.Min(180,filenameLength));
  var a=new List<string>();AddProviderArgs(a,pluginDir,bin);
  a.AddRange(new[]{
   playlist?"--yes-playlist":"--no-playlist",
   "--no-colors","--skip-download","--windows-filenames","--trim-filenames",filenameLength.ToString(CultureInfo.InvariantCulture),
   "-P",folder,"-o",OutputTemplate(playlist,filenameLength)
  });
  if(playlist && !String.IsNullOrWhiteSpace(playlistItems)){a.Add("--playlist-items");a.Add(playlistItems);}
  if(description)a.Add("--write-description");
  if(subtitles)a.AddRange(new[]{"--write-subs","--write-auto-subs","--sub-langs","en.*","--convert-subs","srt"});
  a.Add("--");a.Add(url);return a.ToArray();
 }

 public static bool HasPoTokenFailure(string text) {
  string s=(text??"").ToLowerInvariant();
  return s.Contains("gvs po token which was not provided") ||
         s.Contains("po token was not provided") ||
         s.Contains("failed to check script version") ||
         s.Contains("could not resolve \"commander\"");
 }

 public static string CompressIndices(IEnumerable<int> values) {
  var nums=values.Where(x=>x>0).Distinct().OrderBy(x=>x).ToArray();
  if(nums.Length==0)return "";
  var parts=new List<string>();int start=nums[0],prev=nums[0];
  for(int i=1;i<=nums.Length;i++){
   if(i<nums.Length&&nums[i]==prev+1){prev=nums[i];continue;}
   parts.Add(start==prev?start.ToString(CultureInfo.InvariantCulture):start.ToString(CultureInfo.InvariantCulture)+"-"+prev.ToString(CultureInfo.InvariantCulture));
   if(i<nums.Length){start=prev=nums[i];}
  }
  return String.Join(",",parts.ToArray());
 }

 public static string Friendly(string text) { return Friendly(text,"en"); }
 public static string Friendly(string text,string lang) {
  string s=(text??"").ToLowerInvariant();
  int i=L.Index(lang);
  if(s.Contains("timed out after 15")&&s.Contains("deno")) return new[]{"The PO-token service started slowly. I will retry automatically; if it fails again, click Download once more.","PO-token servis se sporo pokrenuo. Pokušavam ponovo automatski; ako opet ne uspe, klikni Download još jednom.","El servicio PO-token arrancó lentamente. Se reintentará automáticamente; si vuelve a fallar, pulsa Descargar otra vez.","Le service PO-token a démarré lentement. Une nouvelle tentative sera faite automatiquement ; si cela échoue encore, cliquez à nouveau sur Télécharger."}[i];
  if(s.Contains("unable to download video subtitles")&&s.Contains("429")) return new[]{"The video was downloaded, but YouTube temporarily limited subtitle downloads (HTTP 429). Subtitles are optional and do not affect video quality.","Video je preuzet, ali je YouTube privremeno ograničio preuzimanje titlova (HTTP 429). Titlovi su opcioni i ne utiču na kvalitet videa.","El vídeo se descargó, pero YouTube limitó temporalmente los subtítulos (HTTP 429). Son opcionales y no afectan a la calidad del vídeo.","La vidéo a été téléchargée, mais YouTube a temporairement limité les sous-titres (HTTP 429). Ils sont facultatifs et n’affectent pas la qualité vidéo."}[i];
  if(s.Contains("403")||s.Contains("po token")||s.Contains("sign in")||s.Contains("confirm you")) return new[]{"YouTube denied access or the PO token was not generated. Update components and try again.","YouTube je odbio pristup ili PO token nije generisan. Ažuriraj komponente i pokušaj ponovo.","YouTube denegó el acceso o no se generó el token PO. Actualiza los componentes e inténtalo de nuevo.","YouTube a refusé l’accès ou le jeton PO n’a pas été généré. Mettez à jour les composants et réessayez."}[i];
  if(s.Contains("429")) return new[]{"YouTube temporarily limited an additional request (HTTP 429). Try again later.","YouTube je privremeno ograničio dodatni zahtev (HTTP 429). Pokušaj ponovo kasnije.","YouTube limitó temporalmente una solicitud adicional (HTTP 429). Inténtalo más tarde.","YouTube a temporairement limité une requête supplémentaire (HTTP 429). Réessayez plus tard."}[i];
  if(s.Contains("private")||s.Contains("unavailable")||s.Contains("removed")) return new[]{"The video is unavailable, private, or removed.","Video nije dostupan, privatan je ili je uklonjen.","El vídeo no está disponible, es privado o fue eliminado.","La vidéo est indisponible, privée ou supprimée."}[i];
  if(s.Contains("requested format")) return new[]{"The requested quality is unavailable. Try Best or MP4 Editing.","Traženi kvalitet nije dostupan. Pokušaj Best ili MP4 Editing.","La calidad solicitada no está disponible. Prueba Best o MP4 Editing.","La qualité demandée n’est pas disponible. Essayez Best ou MP4 Editing."}[i];
  if(s.Contains("space")||s.Contains("disk full")) return new[]{"There is not enough free space in the selected folder.","Nema dovoljno slobodnog prostora u izabranom folderu.","No hay suficiente espacio libre en la carpeta seleccionada.","Il n’y a pas assez d’espace libre dans le dossier sélectionné."}[i];
  return new[]{"Download failed. Check your internet connection, URL, and write permission for the folder. Click Details for the technical log.","Preuzimanje nije uspelo. Proveri internet, URL i dozvolu za upis u folder. Klikni Detalji za tehnički log.","La descarga falló. Comprueba Internet, la URL y los permisos de escritura de la carpeta. Pulsa Detalles para ver el registro técnico.","Le téléchargement a échoué. Vérifiez Internet, l’URL et les droits d’écriture du dossier. Cliquez sur Détails pour le journal technique."}[i];
 }

 public static string FormatDuration(long seconds) {
  if(seconds<=0)return "";long h=seconds/3600,m=(seconds%3600)/60,s=seconds%60;
  return h>0?String.Format(CultureInfo.InvariantCulture,"{0}:{1:00}:{2:00}",h,m,s):String.Format(CultureInfo.InvariantCulture,"{0}:{1:00}",m,s);
 }
}
}
