using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;
using OcularOrifice;

class Tests {
 static void Check(bool value,string message){if(!value)throw new Exception(message);Console.WriteLine("PASS "+message);}
 [STAThread] static void Main(string[] args){
  if(args.Contains("--format-selectors")){
   foreach(string preset in new[]{"Best","MP4 Editing","1080p","720p"}){
    var command=Core.Args("https://example.org/video","out","bin","provider","plugins","Video · MP4",preset,false,"",100,false,false,false);
    Console.WriteLine(preset+"|"+command[Array.IndexOf(command,"-f")+1]+"|"+command[Array.IndexOf(command,"-S")+1]);
   }
   return;
  }
  if(args.Length>0&&args[0]=="--new-window"){
   Check(args.Length==2&&new[]{"chrome://extensions/","edge://extensions/","brave://extensions/"}.Contains(args[1]),"Browser child receives exact internal URL");return;
  }
  if(args.Contains("--child")){Check(args[1]=="C:\\a b\\", "Child receives path intact");Environment.Exit(7);}
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  string ioTest=Path.Combine(Path.GetTempPath(),"ocular-io-"+Guid.NewGuid().ToString("N"));
  try{
   Check(MainForm.CheckWritableDirectory(ioTest)==Path.GetFullPath(ioTest),"Writable folder accepted");
   Check(Directory.GetFiles(ioTest).Length==0,"Write probe leaves no file behind");
   string media=Path.Combine(ioTest,"media.mp4"),dest=Path.Combine(ioTest,"saved.mp4");File.WriteAllText(media,"verified media");
   bool blocked=false;try{MainForm.CheckWritableDirectory(media);}catch(IOException){blocked=true;}
   Check(blocked,"A file used as folder is rejected");
   string collision=Path.Combine(ioTest,"blocked.mp4");Directory.CreateDirectory(collision);
   blocked=false;try{MainForm.PromoteStage(media,collision);}catch(IOException){blocked=true;}
   Check(blocked&&File.ReadAllText(media)=="verified media","Failed save preserves downloaded media");
   Check(Directory.GetFiles(ioTest,".ocular-new-*").Length==0,"Failed save removes temporary destination copy");
   MainForm.PromoteStage(media,dest);
   Check(File.ReadAllText(dest)=="verified media"&&File.Exists(media),"Recovery saves media without consuming original");
   File.WriteAllText(media,"replacement");MainForm.PromoteStage(media,dest);
   Check(File.ReadAllText(dest)=="replacement"&&File.Exists(media),"Approved replacement preserves source");
   var info=new System.Diagnostics.ProcessStartInfo();
   MainForm.ConfigureProviderEnvironment(info,ioTest);
   Check(info.EnvironmentVariables["DENO_DIR"]==Path.Combine(ioTest,".ocular-deno-cache"),"Provider uses an app-owned cache");
  }finally{if(Directory.Exists(ioTest))Directory.Delete(ioTest,true);}

  Check(Core.ValidUrl("https://www.youtube.com/watch?v=test&list=abc"),"URL accepted");
  Check(Core.IsYoutubeUrl("https://youtu.be/test")&&!Core.IsYoutubeUrl("https://example.org/test"),"YouTube detection");
  Check(Core.HasPlaylist("https://www.youtube.com/watch?v=test&list=abc")&&Core.IsExplicitPlaylist("https://www.youtube.com/playlist?list=abc"),"Playlist detection");
  Check(!Core.ValidUrl("file:///C:/test")&&!Core.ValidUrl("--exec calc"),"Non-web input rejected");
  Check(Core.CompressIndices(new[]{1,2,3,5,7,8,9})=="1-3,5,7-9","Playlist indices compressed");

  var video=Core.Args("https://example.org/a?b=1&c=2","C:\\Folder sa razmacima","C:\\bin","C:\\provider","C:\\plugins","Video · MP4","720p",false,"",100,true,true,false);
  Check(video.Contains("bv*[height<=720]+ba/b[height<=720]"),"720p includes combined video formats within cap");
  Check(video.Contains("--no-playlist")&&video.Contains("youtubepot-bgutilhttp:base_url=http://127.0.0.1:4416"),"Single video and HTTP provider args");
  Check(!video.Contains("--write-description")&&!video.Contains("--write-auto-subs"),"Optional metadata cannot fail the media transfer");

  Check(!video.Contains("youtube:player_client=mweb"),"yt-dlp chooses its maintained default clients");

  var editing=Core.Args("https://example.org/a","C:\\x","C:\\bin","C:\\provider","C:\\plugins","Video · MP4","MP4 Editing",false,"",100,false,false,false);
  Check(editing.Contains("bv*+ba/b")&&editing.Contains("res,vcodec:h264,fps,acodec:aac")&&!editing.Contains("--write-description"),"MP4 Editing ranks resolution before codec preference");

  var best=Core.Args("https://example.org/a","C:\\x","C:\\bin","C:\\provider","C:\\plugins","Video · MP4","Best",false,"",100,false,false,false);
  Check(best.Contains("bv*+ba/b")&&best.Contains("res,fps")&&best.Contains("--merge-output-format")&&!best.Contains("-t"),"Best uses absolute best streams before final MP4 container");

  Check(Core.LowResolution("600x272","Best"),"Reported 600x272 fallback requires confirmation");
  Check(Core.LowResolution("640x360","MP4 Editing"),"360p is not silently accepted");
  Check(!Core.LowResolution("1920x872","1080p"),"Cropped widescreen full HD is not treated as low quality");
  Check(!Core.LowResolution("720x1280","720p"),"Portrait HD is accepted");
  Check(Core.LowResolution("1280x720","1080p"),"1080p preset warns for 720p source");
  Check(Core.LowResolution("NA","Best"),"Unknown dimensions are not accepted silently");
  Check(Core.MatchesResolution("600x272",600,272)&&!Core.MatchesResolution("1280x272",600,272),"Width downgrade is detected even when height is identical");
  Check(!Core.MatchesResolution("NA",1920,1080),"Unknown expected dimensions do not pass verification");
  var pinned=Core.PinFormat(best,"137+140");
  Check(pinned[Array.IndexOf(pinned,"-f")+1]=="137+140"&&best.Contains("bv*+ba/b"),"Checked format is pinned without mutating original args");
  bool invalidFormat=false;try{Core.PinFormat(best,"137/b");}catch(InvalidOperationException){invalidFormat=true;}
  Check(invalidFormat,"Pinned format cannot introduce a fallback expression");
  var sidecar=Core.SidecarArgs("https://example.org/a","C:\\x","C:\\bin","C:\\plugins",false,"",100,true,true);
  Check(sidecar.Contains("--skip-download")&&sidecar.Contains("--write-description")&&sidecar.Contains("--write-auto-subs"),"Optional sidecars are fetched separately");

  var staging=Core.StagedArgs(best);
  Check(staging[Array.IndexOf(staging,"-o")+1]=="media.%(ext)s","Staging avoids repeated long titles");
  Check(best[Array.IndexOf(best,"-o")+1]!="media.%(ext)s","Normal/playlist templates are not mutated");
  string mediaTest=Path.Combine(Path.GetTempPath(),"ocular-stage-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(mediaTest);
  try{
   File.WriteAllText(Path.Combine(mediaTest,"media.mp4"),"complete");
   File.WriteAllText(Path.Combine(mediaTest,"media.f313.webm"),new string('x',100));
   File.WriteAllText(Path.Combine(mediaTest,"media.mp4.part"),new string('x',200));
   var find=typeof(MainForm).GetMethod("FindPrimaryMedia",BindingFlags.Static|BindingFlags.NonPublic);
   Check((string)find.Invoke(null,new object[]{mediaTest,"Video · MP4"})==Path.Combine(mediaTest,"media.mp4"),"Final media selected instead of larger fragments");
   File.Delete(Path.Combine(mediaTest,"media.mp4"));
   Check(find.Invoke(null,new object[]{mediaTest,"Video · MP4"})==null,"Partial files cannot be promoted as completed media");
  }finally{Directory.Delete(mediaTest,true);}

  var preflight=Core.PreflightArgs("https://example.org/a","C:\\x","C:\\bin","C:\\plugins","Video · MP4","Best",100);
  Check(preflight.Contains("--simulate")&&preflight.Contains("--check-formats")&&preflight.Any(x=>x.StartsWith("PRECHECK:")),"Preflight validates selected formats before download");
  Check(Core.HasPoTokenFailure("mweb client https formats require a GVS PO Token which was not provided"),"PO-token fallback warning detected");

  var playlist=Core.Args("https://example.org/list","C:\\x","C:\\bin","C:\\provider","C:\\plugins","Video · MP4","Best",true,"1-3,7",100,true,true,false);
  Check(playlist.Contains("--yes-playlist")&&playlist.Contains("--playlist-items")&&playlist.Contains("1-3,7")&&playlist.Any(x=>x.Contains("%(playlist_index)03d")),"Playlist selection and output template");

  var wav=Core.Args("https://example.org/a","C:\\x","C:\\bin","C:\\provider","C:\\plugins","Audio · WAV","Best",false,"",100,true,true,false);
  Check(wav.Contains("wav")&&!wav.Contains("--audio-quality"),"WAV mode");
  var mp3=Core.Args("https://example.org/a","C:\\x","C:\\bin","C:\\provider","C:\\plugins","Audio · MP3","Best",false,"",100,true,true,false);
  Check(mp3.Contains("mp3")&&mp3.Contains("--audio-quality"),"MP3 mode");

  var preview=Core.PreviewArgs("https://example.org/a","C:\\bin",false);
  Check(preview.Contains("--no-plugin-dirs")&&preview.Contains("--dump-single-json"),"Preview avoids plugins");
  Check(Core.ExtractIncomingUrl(new[]{"ocularorifice://open?url=https%3A%2F%2Fyoutu.be%2Fabc"})=="https://youtu.be/abc","Protocol URL parsed");
  Check(Core.Quote("C:\\a b\\")=="\"C:\\a b\\\\\"","Trailing slash quoting");
  Check(Core.Friendly("HTTP 403").Contains("YouTube"),"Friendly blocked message");

  int code=MainForm.Run(Assembly.GetExecutingAssembly().Location,new[]{"--child","C:\\a b\\"},Console.WriteLine,CancellationToken.None).GetAwaiter().GetResult();Check(code==7,"Process exit propagated");

  foreach(string browser in new[]{"Chrome","Edge","Brave"}){
   var launch=BrowserExtensionLauncher.CreateStartInfo(browser,Assembly.GetExecutingAssembly().Location);
   Check(!launch.UseShellExecute,"Direct executable launch for "+browser);
   using(var child=System.Diagnostics.Process.Start(launch)){child.WaitForExit();Check(child.ExitCode==0,"Internal URL argument reaches process for "+browser);}
  }

  if(args.Contains("--core-only")){Console.WriteLine("Core tests complete; GUI tests explicitly skipped.");return;}

  using(var form=new MainForm()){
   // Keep automated UI tests independent from onboarding and network updates.
   var testSettings=(AppSettings)typeof(MainForm).GetField("settings",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
   testSettings.ExtensionGuideShown=true;testSettings.AutoUpdate=false;testSettings.AutoAppUpdate=false;
   form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-10000,-10000);form.Show();Application.DoEvents();
   using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview.png"));}
   Check(true,"GUI constructed and rendered");
   var logBox=(GroupBox)typeof(MainForm).GetField("logBox",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);Check(logBox!=null&&!logBox.Visible,"Technical log is collapsed by default");
   var theme=(ComboBox)typeof(MainForm).GetField("theme",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
   foreach(int index in new[]{0,1}){theme.SelectedIndex=index;Application.DoEvents();Check(form.BackColor.GetBrightness()<0.2f==(index==1),"Theme palette "+index);}
   theme.SelectedIndex=0;
   if(args.Contains("--bootstrap")){var method=typeof(MainForm).GetMethod("Bootstrap",BindingFlags.Instance|BindingFlags.NonPublic);var task=(Task)method.Invoke(form,new object[]{false,true,CancellationToken.None});while(!task.IsCompleted){Application.DoEvents();Thread.Sleep(10);}task.GetAwaiter().GetResult();Check(true,"Real first-run bootstrap and provider setup");}
  }
 }
}
