using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OcularOrifice {
class AboutForm : Form {
 readonly string root;
 readonly bool dark;
 readonly string language;
 readonly Label updateState=new Label();
 readonly Button updateButton=new RoundedButton{SolidAccent=true};

 public AboutForm(string appRoot,bool isDark,string lang) {
  root=appRoot;dark=isDark;language=L.Normalize(lang);
  Text=L.T("AboutTitle",language);
  Font=new Font("Segoe UI",10);
  AutoScaleMode=AutoScaleMode.Dpi;
  ClientSize=new Size(800,460);
  StartPosition=FormStartPosition.CenterParent;
  FormBorderStyle=FormBorderStyle.FixedDialog;
  MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
  AutoScroll=true;

  var outer=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(24),ColumnCount=2,RowCount=3};
  outer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,152));
  outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  for(int i=0;i<3;i++)outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  Controls.Add(outer);
  var photo=BuildPhoto();photo.Anchor=AnchorStyles.Top|AnchorStyles.Left;outer.Controls.Add(photo,0,0);

  var content=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=5,Margin=new Padding(12,0,0,0)};
  content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  for(int i=0;i<5;i++)content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  outer.Controls.Add(content,1,0);
  var title=new Label{Text="Ocular Orifice",Font=new Font("Segoe UI",24,FontStyle.Bold),AutoSize=true,Margin=new Padding(0,0,0,4)};content.Controls.Add(title,0,0);
  var version=new Label{Text="Version "+Core.Version+" · "+L.T("PortableDownloader",language),Font=new Font("Segoe UI",11,FontStyle.Bold),AutoSize=true,Margin=new Padding(0,0,0,12)};content.Controls.Add(version,0,1);
  var body=new Label{Text=L.T("AboutBody",language),AutoSize=true,Margin=new Padding(0,0,0,12)};content.Controls.Add(body,0,2);
  var component=new Label{Text=ComponentInfo(root,language),AutoSize=true,Margin=new Padding(0,0,0,12)};content.Controls.Add(component,0,3);
  updateState.Text=String.IsNullOrWhiteSpace(UpdateService.GetManifestUrl(root))?L.T("UpdateNotConnected",language):L.T("CanCheckUpdate",language);
  updateState.AutoSize=true;updateState.Margin=new Padding(0);content.Controls.Add(updateState,0,4);
  content.SizeChanged+=(sender,e)=>{int width=Math.Max(180,content.ClientSize.Width);foreach(var label in new[]{title,version,body,component,updateState})label.MaximumSize=new Size(width,0);};

  // One aligned action grid, directly below the information; no expanding spacer.
  var actions=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=3,Margin=new Padding(0,16,0,0)};
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
  actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  updateButton.Text=L.T("CheckUpdates",language);
  var kofi=new RoundedButton{Text=L.T("Kofi",language)};
  var open=new RoundedButton{Text=L.T("OpenAppFolder",language)};
  var close=new RoundedButton{Text=L.T("Close",language)};
  var actionButtons=new Button[]{updateButton,kofi,open,close};
  for(int i=0;i<actionButtons.Length;i++){
   var button=actionButtons[i];UiStyle.ConfigureTextButton(button,150,38,12);button.Dock=DockStyle.Fill;
   button.Margin=new Padding(i%2==0?0:5,i<2?0:8,i%2==0?5:0,0);
   actions.Controls.Add(button,i%2,i/2);
  }
  actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var guide=new RoundedButton{Text=L.T("ExtensionGuide",language),Dock=DockStyle.Fill,Margin=new Padding(0,8,0,0)};UiStyle.ConfigureTextButton(guide,150,38,12);
  actions.Controls.Add(guide,0,2);actions.SetColumnSpan(guide,2);
  guide.Click+=(s,e)=>{using(var f=new FirstRunForm(root,dark,language))f.ShowDialog(this);};
  outer.Controls.Add(actions,0,1);outer.SetColumnSpan(actions,2);
  var credit=new Label{Text="VibeCoded by Milan Petković",Font=new Font("Segoe UI",8.5f,FontStyle.Italic),AutoSize=true,Margin=new Padding(0,14,0,0)};
  outer.Controls.Add(credit,0,2);outer.SetColumnSpan(credit,2);

  // Fit the translated content at the current DPI, capped to the working area.
  Action fit=()=>{if(IsDisposed)return;outer.PerformLayout();int available=Screen.FromControl(this).WorkingArea.Height-(Height-ClientSize.Height)-32;
   int desired=outer.GetPreferredSize(new Size(ClientSize.Width,0)).Height;
   ClientSize=new Size(ClientSize.Width,Math.Min(desired,Math.Max(240,available)));};
  Shown+=(sender,e)=>fit();
  updateState.TextChanged+=(sender,e)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke(fit);};

  updateButton.Click+=async(s,e)=>await CheckForUpdates();
  kofi.Click+=(s,e)=>OpenUrl("https://ko-fi.com/U8N527ILZX");
  close.Click+=(s,e)=>Close();
  open.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo(root){UseShellExecute=true});}catch{}};
  AcceptButton=close;CancelButton=close;close.DialogResult=DialogResult.Cancel;
  ApplyTheme(dark);UiStyle.RoundButtons(this,10);
 }

 PictureBox BuildPhoto(){
  var p=new PictureBox{Size=new Size(128,128),SizeMode=PictureBoxSizeMode.Zoom,Margin=new Padding(0,4,12,0)};
  try{using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("BrajkoPhoto")){if(s!=null){using(var img=Image.FromStream(s))p.Image=new Bitmap(img);}}}catch{}
  try{var gp=new GraphicsPath();int r=16;Rectangle rc=new Rectangle(0,0,p.Width,p.Height);gp.AddArc(rc.X,rc.Y,r,r,180,90);gp.AddArc(rc.Right-r,rc.Y,r,r,270,90);gp.AddArc(rc.Right-r,rc.Bottom-r,r,r,0,90);gp.AddArc(rc.X,rc.Bottom-r,r,r,90,90);gp.CloseFigure();p.Region=new Region(gp);}catch{}
  return p;
 }

 async Task CheckForUpdates(){
  string source=UpdateService.GetManifestUrl(root);
  if(String.IsNullOrWhiteSpace(source)){MessageBox.Show(this,L.T("UpdateChannelMissing",language),"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
  updateButton.Enabled=false;updateState.Text=L.T("CheckingNewVersion",language);
  try{
   var m=await UpdateService.CheckAsync(root,CancellationToken.None);
   if(m==null){updateState.Text=L.T("ManifestUnavailable",language);return;}
   if(!UpdateService.IsNewer(m.version,Core.Version)){updateState.Text=L.T("LatestVersion",language)+" ("+Core.Version+").";return;}
   updateState.Text=String.Format(L.T("NewVersionAvailable",language),m.version);
   string msg;
   if(language=="sr")msg="Nova verzija Ocular Orifice "+m.version+" je dostupna.\nTrenutna verzija: "+Core.Version;
   else if(language=="es")msg="Hay una nueva versión de Ocular Orifice "+m.version+" disponible.\nVersión actual: "+Core.Version;
   else if(language=="fr")msg="Une nouvelle version d’Ocular Orifice "+m.version+" est disponible.\nVersion actuelle : "+Core.Version;
   else msg="A new Ocular Orifice version "+m.version+" is available.\nCurrent version: "+Core.Version;
   if(!String.IsNullOrWhiteSpace(m.notes))msg+="\n\n"+m.notes;
   msg+=language=="sr"?"\n\nPreuzeti i instalirati sada?":language=="es"?"\n\n¿Descargar e instalar ahora?":language=="fr"?"\n\nTélécharger et installer maintenant ?":"\n\nDownload and install now?";
   if(MessageBox.Show(this,msg,"Ocular Orifice update",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
   updateState.Text=L.T("DownloadVerifyInstaller",language);
   string setup=await UpdateService.DownloadAndVerifyAsync(m,CancellationToken.None);
   updateState.Text=L.T("VerifiedLaunching",language);
   UpdateService.LaunchInstaller(setup);
   updateState.Text=L.T("InstallerLaunched",language);
  }catch(Exception ex){updateState.Text=L.T("UpdateCheckFailed",language);MessageBox.Show(this,ex.Message,"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  finally{updateButton.Enabled=true;}
 }

 static void OpenUrl(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{}}
 static string ReadMarker(string path,string fallback){try{return File.Exists(path)?File.ReadAllText(path).Trim():fallback;}catch{return fallback;}}
 static string ComponentInfo(string root,string language){
  string bin=Path.Combine(root,"bin");string provider=Path.Combine(root,"provider");
  string y=ReadMarker(Path.Combine(bin,"yt-dlp.version"),File.Exists(Path.Combine(bin,"yt-dlp.exe"))?L.T("Installed",language):L.T("NotInstalled",language));
  string d=ReadMarker(Path.Combine(bin,"deno.version"),File.Exists(Path.Combine(bin,"deno.exe"))?L.T("Installed",language):L.T("NotInstalled",language));
  string p=ReadMarker(Path.Combine(provider,"version.txt"),L.T("NotInstalled",language));
  string f=File.Exists(Path.Combine(bin,"ffmpeg.exe"))?L.T("Installed",language):L.T("NotInstalled",language);
  return L.T("Components",language)+":\nyt-dlp: "+y+"\nDeno: "+d+"\nbgutil: "+p+"\nFFmpeg: "+f;
 }
 void ApplyTheme(bool dark){
  Color bg=dark?Color.FromArgb(24,26,32):Color.FromArgb(246,248,252);Color surface=dark?Color.FromArgb(37,40,49):Color.White;Color fg=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);
  Action<Control> paint=null;paint=c=>{if(!(c is PictureBox)){c.BackColor=c is Button?surface:bg;c.ForeColor=fg;}var rounded=c as RoundedButton;if(rounded!=null)rounded.BorderColor=dark?UiStyle.DarkBorder:UiStyle.LightBorder;foreach(Control child in c.Controls)paint(child);};paint(this);
  ((RoundedButton)updateButton).BorderColor=UiStyle.AccentRed;updateButton.BackColor=UiStyle.AccentRed;updateButton.ForeColor=Color.White;updateButton.FlatStyle=FlatStyle.Flat;updateButton.FlatAppearance.BorderSize=0;
 }
}
}
