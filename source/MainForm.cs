using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace OcularOrifice {
class MainForm : Form {
 readonly string root=AppDomain.CurrentDomain.BaseDirectory;
 readonly string pipeName;
 AppSettings settings;
 PreviewInfo currentPreview;
 readonly List<PlaylistEntry> playlistEntries=new List<PlaylistEntry>();

 TextBox url=new TextBox(),folder=new TextBox(),log=new TextBox();
 ComboBox mode=new ComboBox(),quality=new ComboBox(),theme=new ComboBox(),language=new ComboBox();
 ToolTip tips=new ToolTip();
 Button download=new RoundedButton{SolidAccent=true},update=new RoundedButton(),browse=new RoundedButton(),cancel=new RoundedButton(),openFolder=new RoundedButton(),paste=new RoundedButton(),manualPreview=new RoundedButton(),settingsButton=new RoundedButton(),aboutButton=new RoundedButton(),checkUpdateButton=new DownloadButton{SolidAccent=true},logToggle=new RoundedButton(),copyLog=new RoundedButton(),formatMp4=new RoundedButton(),formatMp3=new RoundedButton(),formatWav=new RoundedButton(),formatSubs=new RoundedButton(),mainKofi=new RoundedButton();
 CheckBox playlist=new CheckBox();
 Label status=new Label(),progressDetails=new Label(),networkState=new Label(),resultSummary=new Label(),previewTitle=new Label(),previewMeta=new Label(),previewEntries=new Label(),previewBadge=new Label(),playlistSummary=new Label();
 PictureBox thumb=new PictureBox();
 ProgressBar progress=new ProgressBar();
 Panel previewCard=new Panel(),playlistPanel=new Panel();
 GroupBox logBox;
 Process providerServer;
 bool providerServerOwned;
 ListView playlistList=new ListView();
 NumericUpDown rangeFrom=new NumericUpDown(),rangeTo=new NumericUpDown();
 Button selectAll=new RoundedButton(),selectNone=new RoundedButton(),applyRange=new RoundedButton();
 System.Windows.Forms.Timer previewTimer=new System.Windows.Forms.Timer(),telemetryTimer=new System.Windows.Forms.Timer();
 CancellationTokenSource cancellation,previewCancellation,pipeCancellation;
 SemaphoreSlim bootstrapLock=new SemaphoreSlim(1,1);
 bool busy,settingPlaylist,populatingPlaylist,applyingSettings,previewComplete,providerVerified,transferTelemetryActive,currentWorkRefresh;
 DateTime lastTransferActivityUtc=DateTime.MinValue;
 double lastTransferPercent=-1;
 string lastTransferSpeed="",lastTransferEta="";
 string lastPreviewUrl="";bool lastPreviewPlaylist;

 public MainForm():this(null,null,false){}
 public MainForm(string initialUrl,string pipe):this(initialUrl,pipe,false){}
 public MainForm(string initialUrl,string pipe,bool firstRun) {
  pipeName=pipe;settings=AppSettings.Load(root);
  Text="Ocular Orifice "+Core.Version;ClientSize=new Size(1040,830);MinimumSize=new Size(900,720);Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
  // Interrupted transfers are retained for a matching retry.
  BuildUi();ApplySettingsToUi();ApplyTheme();UiStyle.RoundButtons(this,10);

  previewTimer.Interval=500;previewTimer.Tick+=(s,e)=>{previewTimer.Stop();if(!busy)BeginPreview();};
  telemetryTimer.Interval=1000;telemetryTimer.Tick+=(s,e)=>UpdateTransferTelemetry();telemetryTimer.Start();
  url.TextChanged+=(s,e)=>{UpdatePlaylistUi();if(settings.AutoPreview)SchedulePreview();};
  playlist.CheckedChanged+=(s,e)=>{playlistPanel.Visible=playlist.Checked&&currentPreview!=null&&currentPreview.Kind=="PLAYLIST";if(!settingPlaylist)SchedulePreview();};
  paste.Click+=(s,e)=>{try{if(Clipboard.ContainsText())url.Text=Clipboard.GetText().Trim();}catch{}};
  manualPreview.Click+=(s,e)=>{previewTimer.Stop();BeginPreview();};
  browse.Click+=(s,e)=>BrowseFolder();
  mode.SelectedIndexChanged+=(s,e)=>{quality.Enabled=mode.SelectedIndex==0&&!busy;UpdateFormatButtons();if(!applyingSettings)SaveUiPreferences();};
  quality.SelectedIndexChanged+=(s,e)=>{if(!applyingSettings)SaveUiPreferences();};
  theme.SelectedIndexChanged+=(s,e)=>{if(applyingSettings)return;settings.Theme=theme.SelectedIndex==1?"dark":"white";SaveSettingsQuiet();ApplyTheme();};
  language.SelectedIndexChanged+=(s,e)=>{if(applyingSettings)return;string code=L.Code(language.SelectedIndex);if(settings.Language==code)return;settings.Language=code;SaveSettingsQuiet();ApplyLanguage();};
  download.Click+=async(s,e)=>await Work(false);
  update.Click+=async(s,e)=>await Work(true);
  cancel.Click+=async(s,e)=>{var pending=cancellation;if(pending==null)return;cancel.Enabled=false;try{await Task.Run(()=>pending.Cancel());}catch(ObjectDisposedException){} };
  settingsButton.Click+=(s,e)=>OpenSettings();aboutButton.Click+=(s,e)=>{using(var f=new AboutForm(root,settings.Theme=="dark",settings.Language))f.ShowDialog(this);};
  checkUpdateButton.Click+=async(s,e)=>await ManualAppUpdateCheck();
  formatMp4.Click+=(s,e)=>SelectMode("Video · MP4");
  formatMp3.Click+=(s,e)=>SelectMode("Audio · MP3");
  formatWav.Click+=(s,e)=>SelectMode("Audio · WAV");
  formatSubs.Click+=(s,e)=>{settings.Subtitles=!settings.Subtitles;SaveSettingsQuiet();UpdateFormatButtons();};
  mainKofi.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo("https://ko-fi.com/U8N527ILZX"){UseShellExecute=true});}catch{}};
  logToggle.Click+=(s,e)=>ToggleLog();copyLog.Click+=(s,e)=>CopyWholeLog();
  selectAll.Click+=(s,e)=>SetAllPlaylistChecks(true);selectNone.Click+=(s,e)=>SetAllPlaylistChecks(false);applyRange.Click+=(s,e)=>ApplyPlaylistRange();
  playlistList.ItemChecked+=(s,e)=>{if(!populatingPlaylist)BeginInvoke(new Action(UpdatePlaylistSelectionSummary));};

  try{using(var stream=typeof(MainForm).Assembly.GetManifestResourceStream("AppIcon")){if(stream!=null)Icon=new Icon(stream);}}catch{}
  FormClosing+=(s,e)=>{if(busy){e.Cancel=true;status.Text=L.T("WaitBeforeClose",settings.Language);}else{try{telemetryTimer.Stop();if(previewCancellation!=null)previewCancellation.Cancel();if(pipeCancellation!=null)pipeCancellation.Cancel();StopProviderServer();}catch{}}};
  Shown+=(s,e)=>{StartPipeServer();if(!String.IsNullOrWhiteSpace(initialUrl))ReceiveUrl(initialUrl);BeginInvoke(new Action(async()=>await MaybeAutoUpdate()));BeginInvoke(new Action(async()=>await MaybeAutoAppUpdate()));if(!settings.ExtensionGuideShown)BeginInvoke(new Action(()=>{using(var f=new FirstRunForm(root,settings.Theme=="dark",settings.Language))f.ShowDialog(this);settings.ExtensionGuideShown=true;SaveSettingsQuiet();}));};
 }

 void BuildUi(){
  var outer=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=12,AutoScroll=true};Controls.Add(outer);
  outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));

  var header=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,0,12)};
  header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  header.RowStyles.Add(new RowStyle(SizeType.AutoSize));header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  var brandRow=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,10)};
  var brandIcon=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(40,40),Margin=new Padding(0,4,10,4)};
  using(var stream=typeof(MainForm).Assembly.GetManifestResourceStream("BrandLogo")){if(stream!=null)using(var logo=Image.FromStream(stream))brandIcon.Image=new Bitmap(logo);}
  brandRow.Controls.Add(brandIcon);
  brandRow.Controls.Add(new Label{Text="Ocular Orifice",Font=new Font("Segoe UI",24,FontStyle.Bold),AutoSize=true,Margin=new Padding(0)});
  header.Controls.Add(brandRow,0,0);
  var toolbar=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Margin=new Padding(0)};
  language.DropDownStyle=ComboBoxStyle.DropDownList;language.Items.AddRange(new object[]{"English","Srpski","Español","Français"});language.Width=130;language.Margin=new Padding(0,5,8,5);toolbar.Controls.Add(language);
  theme.DropDownStyle=ComboBoxStyle.DropDownList;theme.Width=160;theme.Margin=new Padding(0,5,8,5);toolbar.Controls.Add(theme);
  settingsButton.Text="Podešavanja";aboutButton.Text="About";
  foreach(var button in new[]{settingsButton,aboutButton}){UiStyle.ConfigureTextButton(button,96,36,12);button.Margin=new Padding(0,0,8,4);toolbar.Controls.Add(button);}
  checkUpdateButton.Size=new Size(40,36);checkUpdateButton.Margin=new Padding(0,0,0,4);toolbar.Controls.Add(checkUpdateButton);
  header.Controls.Add(toolbar,0,1);outer.Controls.Add(header,0,0);

  var hint=new Label{Text="Nalepi YouTube link ili pošalji trenutni tab iz Chrome/Edge ekstenzije. Preview se učitava automatski.",AutoSize=true,Margin=new Padding(2,0,2,10)};outer.Controls.Add(hint,0,1);

  var urlRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,AutoSize=true,MinimumSize=new Size(0,42),Margin=new Padding(0,0,0,6)};urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  url.Dock=DockStyle.Fill;url.Font=new Font("Segoe UI",10.5f);paste.Text="Paste";UiStyle.ConfigureTextButton(paste,92,36,14);paste.Dock=DockStyle.Fill;manualPreview.Text="Preview";UiStyle.ConfigureTextButton(manualPreview,92,36,14);manualPreview.Dock=DockStyle.Fill;urlRow.Controls.Add(url,0,0);urlRow.Controls.Add(paste,1,0);urlRow.Controls.Add(manualPreview,2,0);outer.Controls.Add(urlRow,0,2);

  playlist.Text="Cela plejlista";playlist.AutoSize=true;playlist.Visible=false;playlist.Margin=new Padding(2,2,2,8);outer.Controls.Add(playlist,0,3);

  previewCard=new Panel{Dock=DockStyle.Fill,Height=202,Padding=new Padding(12),BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,10),Tag="card"};
  var previewLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};previewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,326));previewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));previewCard.Controls.Add(previewLayout);
  thumb.Dock=DockStyle.Fill;thumb.SizeMode=PictureBoxSizeMode.Zoom;thumb.Margin=new Padding(0,0,14,0);thumb.BackColor=Color.FromArgb(230,232,238);previewLayout.Controls.Add(thumb,0,0);
  var previewText=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0)};previewText.RowStyles.Add(new RowStyle(SizeType.AutoSize));previewText.RowStyles.Add(new RowStyle(SizeType.AutoSize));previewText.RowStyles.Add(new RowStyle(SizeType.AutoSize));previewText.RowStyles.Add(new RowStyle(SizeType.Percent,100));previewLayout.Controls.Add(previewText,1,0);
  previewBadge.Text="PREVIEW";previewBadge.AutoSize=true;previewBadge.Font=new Font("Segoe UI",8.5f,FontStyle.Bold);previewBadge.Padding=new Padding(7,3,7,3);previewBadge.Margin=new Padding(0,0,0,8);previewText.Controls.Add(previewBadge,0,0);
  previewTitle.Text=L.T("PasteUrlPreview",settings.Language);previewTitle.Font=new Font("Segoe UI",15,FontStyle.Bold);previewTitle.AutoEllipsis=true;previewTitle.Dock=DockStyle.Top;previewTitle.Height=58;previewText.Controls.Add(previewTitle,0,1);
  previewMeta.AutoSize=true;previewMeta.Margin=new Padding(0,4,0,5);previewText.Controls.Add(previewMeta,0,2);
  previewEntries.AutoEllipsis=true;previewEntries.Dock=DockStyle.Fill;previewEntries.Margin=new Padding(0,4,0,0);previewText.Controls.Add(previewEntries,0,3);outer.Controls.Add(previewCard,0,4);

  playlistPanel=new Panel{Dock=DockStyle.Fill,Height=220,Padding=new Padding(10),BorderStyle=BorderStyle.FixedSingle,Visible=false,Margin=new Padding(0,0,0,10),Tag="card"};
  var plRoot=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};playlistPanel.Controls.Add(plRoot);
  var plTools=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoSize=true};playlistSummary.Text="Plejlista";playlistSummary.AutoSize=true;playlistSummary.Margin=new Padding(0,7,18,0);plTools.Controls.Add(playlistSummary);
  plTools.Controls.Add(new Label{Text="Od",AutoSize=true,Margin=new Padding(0,7,4,0)});rangeFrom.Minimum=1;rangeFrom.Maximum=9999;rangeFrom.Value=1;rangeFrom.Width=70;plTools.Controls.Add(rangeFrom);
  plTools.Controls.Add(new Label{Text="Do",AutoSize=true,Margin=new Padding(8,7,4,0)});rangeTo.Minimum=1;rangeTo.Maximum=9999;rangeTo.Value=1;rangeTo.Width=70;plTools.Controls.Add(rangeTo);
  foreach(var button in new[]{applyRange,selectAll,selectNone})UiStyle.ConfigureTextButton(button,64,36,10);
  applyRange.Text="Primeni opseg";applyRange.AutoSize=true;plTools.Controls.Add(applyRange);selectAll.Text="Sve";selectAll.AutoSize=true;plTools.Controls.Add(selectAll);selectNone.Text="Ništa";selectNone.AutoSize=true;plTools.Controls.Add(selectNone);plRoot.Controls.Add(plTools,0,0);
  playlistList.Dock=DockStyle.Fill;playlistList.View=View.Details;playlistList.CheckBoxes=true;playlistList.FullRowSelect=true;playlistList.HideSelection=false;playlistList.Columns.Add("#",55);playlistList.Columns.Add("Naslov",700);playlistList.Columns.Add("Trajanje",100);plRoot.Controls.Add(playlistList,0,1);
  var plHint=new Label{Text="Čekirane stavke će biti preuzete. Možeš selektovati proizvoljne stavke ili prvo primeniti opseg.",AutoSize=true,Margin=new Padding(0,5,0,0)};plRoot.Controls.Add(plHint,0,2);plRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));plRoot.RowStyles.Add(new RowStyle(SizeType.Percent,100));plRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.Controls.Add(playlistPanel,0,5);

  var options=new Panel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(0,248),Height=248,Padding=new Padding(16),BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,10),Tag="card"};
  var optRoot=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=6,Margin=new Padding(0)};
  optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));optRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  options.Controls.Add(optRoot);
  optRoot.Controls.Add(new Label{Text="Format",AutoSize=true,Font=new Font("Segoe UI",11,FontStyle.Bold),Margin=new Padding(0,0,0,10)},0,0);
  var chips=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=4,RowCount=1,Height=46,Margin=new Padding(0,0,0,12)};
  chips.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));chips.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));chips.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));chips.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
  foreach(var b in new[]{formatMp4,formatMp3,formatWav,formatSubs}){b.Dock=DockStyle.Fill;b.Height=42;b.Margin=new Padding(0,0,10,0);if(b is RoundedButton)((RoundedButton)b).CornerRadius=12;}
  formatMp4.Text="🎬  MP4";formatMp3.Text="♪  MP3";formatWav.Text="♪  WAV";formatSubs.Text="📝  Subtitles";formatSubs.Margin=new Padding(0);formatWav.Margin=new Padding(0,0,10,0);formatMp3.Margin=new Padding(0,0,10,0);formatMp4.Margin=new Padding(0,0,10,0);
  chips.Controls.Add(formatMp4,0,0);chips.Controls.Add(formatMp3,1,0);chips.Controls.Add(formatWav,2,0);chips.Controls.Add(formatSubs,3,0);optRoot.Controls.Add(chips,0,1);
  optRoot.Controls.Add(new Label{Text="Kvalitet videa",AutoSize=true,Margin=new Padding(0,0,0,6)},0,2);
  quality.DropDownStyle=ComboBoxStyle.DropDownList;quality.Items.AddRange(new object[]{"MP4 Editing","Best","1080p","720p"});quality.Dock=DockStyle.Top;quality.Margin=new Padding(0,0,0,10);quality.Height=36;optRoot.Controls.Add(quality,0,3);
  optRoot.Controls.Add(new Label{Text="Folder za preuzimanje",AutoSize=true,Margin=new Padding(0,0,0,6)},0,4);
  var folderRow=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=2,RowCount=1,AutoSize=true,MinimumSize=new Size(0,40),Margin=new Padding(0)};folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  folder.Dock=DockStyle.Fill;folder.Margin=new Padding(0,0,10,0);browse.Text="Izaberi folder…";UiStyle.ConfigureTextButton(browse,160,36,14);browse.Dock=DockStyle.Fill;folderRow.Controls.Add(folder,0,0);folderRow.Controls.Add(browse,1,0);optRoot.Controls.Add(folderRow,0,5);
  mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"Video · MP4","Audio · WAV","Audio · MP3"});outer.Controls.Add(options,0,6);

  var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Height=48,Margin=new Padding(0,0,0,10)};actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  download.Text="Download";cancel.Text="Cancel download";cancel.Enabled=false;openFolder.Text="Open folder";update.Text="Update components";UiStyle.ConfigureTextButton(cancel,140,42,15);UiStyle.ConfigureTextButton(openFolder,120,42,15);UiStyle.ConfigureTextButton(update,165,42,15);foreach(var b in new[]{download,cancel,openFolder,update}){b.Dock=DockStyle.Fill;b.Margin=new Padding(0,0,8,0);b.Height=42;if(b is RoundedButton)((RoundedButton)b).CornerRadius=12;}update.Margin=new Padding(0);actions.Controls.Add(download,0,0);actions.Controls.Add(cancel,1,0);actions.Controls.Add(openFolder,2,0);actions.Controls.Add(update,3,0);openFolder.Click+=(s,e)=>{try{Directory.CreateDirectory(folder.Text);Process.Start(new ProcessStartInfo(folder.Text){UseShellExecute=true});}catch{}};outer.Controls.Add(actions,0,7);

  var progressCard=new Panel{Dock=DockStyle.Fill,Height=150,Padding=new Padding(10),BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,10),Tag="card"};
  var progressLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Margin=new Padding(0)};progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));progressLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));progressLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));progressLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,20));progressCard.Controls.Add(progressLayout);
  status.Text="Spremno.";status.AutoSize=true;status.Font=new Font("Segoe UI",10,FontStyle.Bold);status.Margin=new Padding(0,1,0,3);progressLayout.Controls.Add(status,0,0);
  var logTools=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=new Padding(0)};copyLog.Text="Kopiraj log";UiStyle.ConfigureTextButton(copyLog,110,30,12);copyLog.Margin=new Padding(6,0,0,0);logToggle.Text="Detalji";UiStyle.ConfigureTextButton(logToggle,88,30,12);logToggle.Margin=new Padding(6,0,0,0);logTools.Controls.Add(copyLog);logTools.Controls.Add(logToggle);progressLayout.Controls.Add(logTools,1,0);
  resultSummary.Text="Nalepi link i izaberi format.";resultSummary.AutoSize=false;resultSummary.Dock=DockStyle.Fill;resultSummary.Font=new Font("Segoe UI",10,FontStyle.Regular);resultSummary.Margin=new Padding(0,2,8,3);progressLayout.Controls.Add(resultSummary,0,1);progressLayout.SetColumnSpan(resultSummary,2);
  var telemetryRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};telemetryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));telemetryRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));progressDetails.Text="";progressDetails.AutoSize=true;progressDetails.Anchor=AnchorStyles.Left;progressDetails.Margin=new Padding(0,5,8,0);networkState.Text="";networkState.AutoSize=true;networkState.Anchor=AnchorStyles.Right;networkState.Margin=new Padding(8,5,0,0);telemetryRow.Controls.Add(progressDetails,0,0);telemetryRow.Controls.Add(networkState,1,0);progressLayout.Controls.Add(telemetryRow,0,2);progressLayout.SetColumnSpan(telemetryRow,2);
  var progressRow=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,2,0,0)};progress.Dock=DockStyle.Fill;progress.Height=18;progressRow.Controls.Add(progress);progressLayout.Controls.Add(progressRow,0,3);progressLayout.SetColumnSpan(progressRow,2);outer.Controls.Add(progressCard,0,8);

  var supportPanel=new Panel{Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(0,72),Padding=new Padding(12),BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,10),Tag="card"};
  var supportLayout=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=1,Margin=new Padding(0)};supportLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));supportLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));supportPanel.Controls.Add(supportLayout);
  var supportTitle=new Label{Text="Ako ti Ocular Orifice štedi vreme, podrži razvoj.",Font=new Font("Segoe UI",10.5f,FontStyle.Regular),AutoSize=true,Anchor=AnchorStyles.Left,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0)};
  mainKofi.Text="☕  Support me on Ko-fi";UiStyle.ConfigureTextButton(mainKofi,190,38,16);mainKofi.Height=38;mainKofi.Anchor=AnchorStyles.Right;mainKofi.Margin=new Padding(14,0,0,0);mainKofi.BackColor=UiStyle.AccentRed;mainKofi.ForeColor=Color.White;if(mainKofi is RoundedButton)((RoundedButton)mainKofi).CornerRadius=12;
  supportLayout.SizeChanged+=(s,e)=>{supportTitle.MaximumSize=new Size(Math.Max(100,supportLayout.ClientSize.Width-mainKofi.GetPreferredSize(Size.Empty).Width-20),0);};
  supportLayout.Controls.Add(supportTitle,0,0);supportLayout.Controls.Add(mainKofi,1,0);outer.Controls.Add(supportPanel,0,9);

  logBox=new GroupBox{Text="Tehnički log",Dock=DockStyle.Fill,Height=210,MinimumSize=new Size(0,180),Visible=false,Margin=new Padding(0,0,0,10),Padding=new Padding(8),Tag="card"};log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.Dock=DockStyle.Fill;log.Font=new Font("Consolas",9);logBox.Controls.Add(log);outer.Controls.Add(logBox,0,10);

  var creditRow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,AutoSize=true,Margin=new Padding(0,5,2,0)};
  var credit=new Label{Text="VibeCoded by Milan Petković",AutoSize=true,Font=new Font("Segoe UI",8.25f,FontStyle.Italic),Margin=new Padding(0,0,0,0),Tag="credit"};creditRow.Controls.Add(credit);outer.Controls.Add(creditRow,0,11);

  outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
 }

 void ApplySettingsToUi(){
  applyingSettings=true;
  folder.Text=settings.DownloadFolder;
  int mi=mode.Items.IndexOf(settings.RememberMode?settings.Mode:"Video · MP4");mode.SelectedIndex=mi>=0?mi:0;
  int qi=quality.Items.IndexOf(settings.RememberMode?settings.Quality:"MP4 Editing");quality.SelectedIndex=qi>=0?qi:0;
  language.SelectedIndex=L.Index(settings.Language);
  RebuildThemeItems();theme.SelectedIndex=settings.Theme=="dark"?1:0;quality.Enabled=mode.SelectedIndex==0;
  UpdateFormatButtons();
  applyingSettings=false;
  ApplyLanguage();
 }
 void SelectMode(string modeValue){int mi=mode.Items.IndexOf(modeValue);if(mi>=0)mode.SelectedIndex=mi;quality.Enabled=mode.SelectedIndex==0;UpdateFormatButtons();if(!applyingSettings)SaveUiPreferences();}
 void UpdateFormatButtons(){
  bool isMp4=Convert.ToString(mode.SelectedItem)=="Video · MP4";
  bool isMp3=Convert.ToString(mode.SelectedItem)=="Audio · MP3";
  bool isWav=Convert.ToString(mode.SelectedItem)=="Audio · WAV";
  ApplyChipStyle(formatMp4,isMp4);ApplyChipStyle(formatMp3,isMp3);ApplyChipStyle(formatWav,isWav);ApplyChipStyle(formatSubs,settings.Subtitles);
  formatSubs.Text=L.T("Subtitles",settings.Language)+(settings.Subtitles?" ✓":"");
 }
 void ApplyChipStyle(Button btn,bool active){bool dark=settings.Theme=="dark";Color inactiveBg=dark?Color.FromArgb(37,40,49):Color.White;Color inactiveFg=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);Color inactiveBorder=dark?UiStyle.DarkBorder:UiStyle.LightBorder;var rb=btn as RoundedButton;if(rb!=null){rb.Selected=active;rb.SolidAccent=active;rb.BorderColor=active?UiStyle.AccentRed:inactiveBorder;btn.BackColor=active?UiStyle.AccentRed:inactiveBg;btn.ForeColor=active?Color.White:inactiveFg;btn.Invalidate();return;}btn.BackColor=active?UiStyle.AccentRed:inactiveBg;btn.ForeColor=active?Color.White:inactiveFg;}
 void SaveUiPreferences(){
  if(settings.RememberMode){settings.Mode=Convert.ToString(mode.SelectedItem);settings.Quality=Convert.ToString(quality.SelectedItem);SaveSettingsQuiet();}
 }
 void SaveSettingsQuiet(){try{settings.DownloadFolder=folder.Text;settings.Save(root);}catch{}}
 void BrowseFolder(){try{string selected=FolderPicker.Choose(Handle,folder.Text,settings.Language);if(selected!=null){folder.Text=selected;settings.DownloadFolder=selected;SaveSettingsQuiet();}}catch(Exception ex){MessageBox.Show(this,L.T("FolderPickerError",settings.Language)+"\n"+ex.Message,"Ocular Orifice");}}
 void OpenSettings(){
  settings.Mode=Convert.ToString(mode.SelectedItem);settings.Quality=Convert.ToString(quality.SelectedItem);settings.DownloadFolder=folder.Text;
  using(var f=new SettingsForm(settings)){
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   settings=f.ResultSettings;settings.Save(root);ApplySettingsToUi();ApplyTheme();ApplyLanguage();
   if(settings.AutoPreview&&Core.ValidUrl(url.Text.Trim()))SchedulePreview();
  }
 }

 void RebuildThemeItems(){
  int old=theme.SelectedIndex;
  theme.BeginUpdate();theme.Items.Clear();theme.Items.Add(L.T("LightTheme",settings.Language));theme.Items.Add(L.T("DarkTheme",settings.Language));theme.EndUpdate();
  if(old<0)old=settings.Theme=="dark"?1:0;theme.SelectedIndex=old;
 }
 void ApplyLanguage(){
  settings.Language=L.Normalize(settings.Language);
  TranslateTree(this);
  int li=L.Index(settings.Language);if(language.SelectedIndex!=li){bool old=applyingSettings;applyingSettings=true;language.SelectedIndex=li;applyingSettings=old;}
  bool guard=applyingSettings;applyingSettings=true;int ti=settings.Theme=="dark"?1:0;RebuildThemeItems();theme.SelectedIndex=ti;applyingSettings=guard;
  if(playlistList.Columns.Count>=3){playlistList.Columns[1].Text=L.T("Title",settings.Language);playlistList.Columns[2].Text=L.T("Duration",settings.Language);}
  tips.SetToolTip(checkUpdateButton,L.T("QuickUpdateTip",settings.Language));checkUpdateButton.AccessibleName=L.T("QuickUpdateTip",settings.Language);
  download.Text=L.T("Download",settings.Language);download.AccessibleName=L.T("Download",settings.Language);tips.SetToolTip(download,L.T("Download",settings.Language));
  cancel.Text=busy&&currentWorkRefresh?L.T("Cancel",settings.Language):L.T("CancelDownload",settings.Language);
  if(transferTelemetryActive)UpdateTransferTelemetry();
  UpdateFormatButtons();UpdatePlaylistSelectionSummary();
 }
 void TranslateTree(Control c){
  if(!(c is ComboBox)&&!(c is TextBox))c.Text=L.TranslateKnown(c.Text,settings.Language);
  foreach(Control child in c.Controls)TranslateTree(child);
 }
 string PlaylistSummaryText(int selected,int total){
  string l=L.Normalize(settings.Language);
  if(l=="sr")return String.Format(CultureInfo.InvariantCulture,"Plejlista: {0}/{1} izabrano",selected,total);
  if(l=="es")return String.Format(CultureInfo.InvariantCulture,"Lista: {0}/{1} seleccionados",selected,total);
  if(l=="fr")return String.Format(CultureInfo.InvariantCulture,"Playlist : {0}/{1} sélectionnés",selected,total);
  return String.Format(CultureInfo.InvariantCulture,"Playlist: {0}/{1} selected",selected,total);
 }

 void UpdatePlaylistUi(){
  string s=url.Text.Trim();bool has=Core.HasPlaylist(s);playlist.Visible=has;
  if(Core.IsExplicitPlaylist(s)&&!playlist.Checked){settingPlaylist=true;playlist.Checked=true;settingPlaylist=false;}
  if(!has&&playlist.Checked){settingPlaylist=true;playlist.Checked=false;settingPlaylist=false;}
  if(!has)playlistPanel.Visible=false;
 }
 void SchedulePreview(){previewTimer.Stop();string s=url.Text.Trim();if(!Core.ValidUrl(s)){ClearPreview();return;}previewTimer.Start();}
 void ClearPreview(){
  lastPreviewUrl="";previewComplete=false;currentPreview=null;playlistEntries.Clear();playlistList.Items.Clear();playlistPanel.Visible=false;previewTitle.Text=L.T("PasteUrlPreview",settings.Language);previewMeta.Text="";previewEntries.Text="";SetBadge("PREVIEW");
  if(thumb.Image!=null){var old=thumb.Image;thumb.Image=null;old.Dispose();}
 }
 void BeginPreview(){
  string s=url.Text.Trim();if(!Core.ValidUrl(s))return;bool p=playlist.Checked;if(s==lastPreviewUrl&&p==lastPreviewPlaylist&&currentPreview!=null&&previewComplete)return;
  lastPreviewUrl=s;lastPreviewPlaylist=p;previewComplete=false;if(previewCancellation!=null){try{previewCancellation.Cancel();previewCancellation.Dispose();}catch{}}
  previewCancellation=new CancellationTokenSource();PreviewAsync(s,p,previewCancellation.Token);
 }
 async void PreviewAsync(string address,bool asPlaylist,CancellationToken token){
  if(!Core.ValidUrl(address))return;status.Text=L.T("LoadingPreview",settings.Language);previewTitle.Text=L.T("Loading",settings.Language);previewMeta.Text="";previewEntries.Text="";SetBadge(asPlaylist?"PLAYLIST":"PREVIEW");
  try{
   if(!asPlaylist&&Core.IsYoutubeUrl(address)){
    try{PreviewInfo quick=await QuickPreview(address,token);if(quick!=null){ShowPreview(quick,false);await LoadThumbnail(quick.Thumbnail,token);status.Text=L.T("LoadingPreview",settings.Language);}}catch{}
   }
   await Bootstrap(false,false,token);token.ThrowIfCancellationRequested();
   var output=new StringBuilder();int code=await Run(Path.Combine(root,"bin","yt-dlp.exe"),Core.PreviewArgs(address,Path.Combine(root,"bin"),asPlaylist),s=>{lock(output)output.AppendLine(s);},token,null);token.ThrowIfCancellationRequested();
   if(code!=0)throw new Exception(L.T("PreviewUnavailable",settings.Language)+" "+Core.Friendly(output.ToString(),settings.Language));
   PreviewInfo info=ParsePreview(output.ToString(),address,asPlaylist);ShowPreview(info,true);await LoadThumbnail(info.Thumbnail,token);previewComplete=true;status.Text=L.T("PreviewReady",settings.Language);
  }catch(OperationCanceledException){}catch(Exception ex){if(!token.IsCancellationRequested){previewTitle.Text=L.T("PreviewNotLoaded",settings.Language);previewMeta.Text=ex.Message;previewEntries.Text=L.T("CanStillDownload",settings.Language);status.Text=L.T("PreviewUnavailable",settings.Language);}}
 }
 async Task<PreviewInfo> QuickPreview(string address,CancellationToken token){
  using(var http=new HttpClient()){http.Timeout=TimeSpan.FromSeconds(8);http.DefaultRequestHeaders.UserAgent.ParseAdd("OcularOrifice/"+Core.Version);string endpoint="https://www.youtube.com/oembed?format=json&url="+Uri.EscapeDataString(address);string json=await GetText(http,endpoint,token);var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);var p=new PreviewInfo();p.Title=GetDictString(d,"title");p.Uploader=GetDictString(d,"author_name");p.Thumbnail=GetDictString(d,"thumbnail_url");p.Kind=address.IndexOf("/shorts/",StringComparison.OrdinalIgnoreCase)>=0?"SHORT":"VIDEO";return p;}
 }
 PreviewInfo ParsePreview(string raw,string address,bool asPlaylist){
  string json=raw.Trim();int start=json.IndexOf('{');if(start>0)json=json.Substring(start);var js=new JavaScriptSerializer();js.MaxJsonLength=Int32.MaxValue;var d=js.Deserialize<Dictionary<string,object>>(json);var info=new PreviewInfo();
  info.Title=GetDictString(d,"title");if(String.IsNullOrWhiteSpace(info.Title))info.Title="Bez naslova";info.Uploader=GetDictString(d,"channel");if(String.IsNullOrWhiteSpace(info.Uploader))info.Uploader=GetDictString(d,"uploader");
  bool isPlaylist=asPlaylist||GetDictString(d,"_type")=="playlist";info.Kind=isPlaylist?"PLAYLIST":(address.IndexOf("/shorts/",StringComparison.OrdinalIgnoreCase)>=0?"SHORT":"VIDEO");
  long dur=GetLong(d,"duration");info.Duration=Core.FormatDuration(dur);info.Width=(int)GetLong(d,"width");info.Height=(int)GetLong(d,"height");info.Thumbnail=GetDictString(d,"thumbnail");if(String.IsNullOrWhiteSpace(info.Thumbnail))info.Thumbnail=FindThumbnail(d);
  if(isPlaylist&&d.ContainsKey("entries")){
   var en=d["entries"] as IEnumerable;if(en!=null){int fallbackIndex=0;foreach(object item in en){var ed=item as Dictionary<string,object>;if(ed==null)continue;fallbackIndex++;var pe=new PlaylistEntry();long idx=GetLong(ed,"playlist_index");pe.Index=idx>0?(int)idx:fallbackIndex;pe.Id=GetDictString(ed,"id");pe.Title=GetDictString(ed,"title");if(String.IsNullOrWhiteSpace(pe.Title))pe.Title=pe.Id;pe.Duration=Core.FormatDuration(GetLong(ed,"duration"));info.Entries.Add(pe);if(String.IsNullOrWhiteSpace(info.Thumbnail))info.Thumbnail=FindThumbnail(ed);}}
  }
  info.Count=info.Entries.Count;long explicitCount=GetLong(d,"playlist_count");if(explicitCount<=0)explicitCount=GetLong(d,"n_entries");if(explicitCount>info.Count)info.Count=(int)Math.Min(Int32.MaxValue,explicitCount);return info;
 }
 static string GetDictString(Dictionary<string,object> d,string key){object v;return d!=null&&d.TryGetValue(key,out v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture):"";}
 static long GetLong(Dictionary<string,object> d,string key){object v;if(d==null||!d.TryGetValue(key,out v)||v==null)return 0;long n;return Int64.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Any,CultureInfo.InvariantCulture,out n)?n:0;}
 static string FindThumbnail(Dictionary<string,object> d){if(d==null)return "";string direct=GetDictString(d,"thumbnail");if(!String.IsNullOrWhiteSpace(direct))return direct;object v;if(d.TryGetValue("thumbnails",out v)){var list=v as IEnumerable;if(list!=null){string last="";foreach(object x in list){var q=x as Dictionary<string,object>;string u=GetDictString(q,"url");if(!String.IsNullOrWhiteSpace(u))last=u;}return last;}}return "";}
 void ShowPreview(PreviewInfo p,bool detailed){
  if(InvokeRequired){BeginInvoke(new Action<PreviewInfo,bool>(ShowPreview),p,detailed);return;}currentPreview=p;SetBadge(p.Kind);previewTitle.Text=p.Title;var parts=new List<string>();if(!String.IsNullOrWhiteSpace(p.Uploader))parts.Add(p.Uploader);if(!String.IsNullOrWhiteSpace(p.Duration))parts.Add(p.Duration);if(p.Width>0&&p.Height>0)parts.Add(p.Width+"×"+p.Height);if(p.Kind=="PLAYLIST")parts.Add(p.Count+" videa");previewMeta.Text=String.Join("  •  ",parts.ToArray());
  if(p.Kind=="PLAYLIST"&&detailed){PopulatePlaylist(p);}else if(p.Kind!="PLAYLIST"){playlistPanel.Visible=false;previewEntries.Text=detailed?L.T("ReadyForDownload",settings.Language):L.T("ReadingDetails",settings.Language);}
 }
 void PopulatePlaylist(PreviewInfo p){
  playlistEntries.Clear();playlistEntries.AddRange(p.Entries);populatingPlaylist=true;playlistList.BeginUpdate();playlistList.Items.Clear();
  foreach(var e in playlistEntries){var item=new ListViewItem(e.Index.ToString("000",CultureInfo.InvariantCulture));item.SubItems.Add(e.Title);item.SubItems.Add(e.Duration);item.Tag=e.Index;item.Checked=true;playlistList.Items.Add(item);}playlistList.EndUpdate();populatingPlaylist=false;
  int max=Math.Max(1,p.Count>0?p.Count:playlistEntries.Count);rangeFrom.Maximum=max;rangeTo.Maximum=max;rangeFrom.Value=1;rangeTo.Value=max;playlistPanel.Visible=playlist.Checked;previewEntries.Text=playlistEntries.Count>0?L.T("ChoosePlaylistItems",settings.Language):L.T("PlaylistRecognized",settings.Language);UpdatePlaylistSelectionSummary();
 }
 void SetAllPlaylistChecks(bool value){populatingPlaylist=true;foreach(ListViewItem i in playlistList.Items)i.Checked=value;populatingPlaylist=false;UpdatePlaylistSelectionSummary();}
 void ApplyPlaylistRange(){int from=(int)rangeFrom.Value,to=(int)rangeTo.Value;if(to<from){int t=from;from=to;to=t;}populatingPlaylist=true;foreach(ListViewItem i in playlistList.Items){int idx=(int)i.Tag;i.Checked=idx>=from&&idx<=to;}populatingPlaylist=false;UpdatePlaylistSelectionSummary();}
 void UpdatePlaylistSelectionSummary(){int checkedCount=0;foreach(ListViewItem i in playlistList.Items)if(i.Checked)checkedCount++;playlistSummary.Text=PlaylistSummaryText(checkedCount,playlistList.Items.Count);}
 string GetPlaylistItemSpec(){if(!playlist.Checked||playlistList.Items.Count==0)return "";var selected=new List<int>();foreach(ListViewItem i in playlistList.Items)if(i.Checked)selected.Add((int)i.Tag);if(selected.Count==playlistList.Items.Count)return "";return Core.CompressIndices(selected);}
 async Task LoadThumbnail(string address,CancellationToken token){if(String.IsNullOrWhiteSpace(address))return;try{using(var http=new HttpClient()){http.Timeout=TimeSpan.FromSeconds(15);http.DefaultRequestHeaders.UserAgent.ParseAdd("OcularOrifice/"+Core.Version);using(var r=await http.GetAsync(address,HttpCompletionOption.ResponseHeadersRead,token)){r.EnsureSuccessStatusCode();using(var s=await r.Content.ReadAsStreamAsync())using(var img=Image.FromStream(s)){var copy=new Bitmap(img);if(IsHandleCreated)BeginInvoke(new Action(()=>{var old=thumb.Image;thumb.Image=copy;if(old!=null)old.Dispose();}));}}}}catch{} }

 void SetBadge(string kind){previewBadge.Text=kind;previewBadge.ForeColor=Color.White;if(kind=="PLAYLIST")previewBadge.BackColor=Color.FromArgb(88,76,180);else if(kind=="SHORT")previewBadge.BackColor=Color.FromArgb(213,52,67);else if(kind=="VIDEO")previewBadge.BackColor=Color.FromArgb(36,120,192);else previewBadge.BackColor=Color.FromArgb(92,98,112);}
 static IEnumerable<Control> FindCreditControls(Control rootControl){foreach(Control c in rootControl.Controls){if(c.Tag!=null&&Convert.ToString(c.Tag)=="credit")yield return c;foreach(Control child in FindCreditControls(c))yield return child;}}

 public void ApplyTheme(){
  bool dark=settings.Theme=="dark";Color background=dark?Color.FromArgb(22,24,29):Color.FromArgb(244,246,250);Color surface=dark?Color.FromArgb(34,37,45):Color.White;Color foreground=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);Color border=dark?Color.FromArgb(70,75,88):Color.FromArgb(202,207,216);
  Action<Control> paint=null;paint=c=>{bool card=c.Tag!=null&&Convert.ToString(c.Tag)=="card";if(c is TextBox||c is ComboBox||c is NumericUpDown||c is ListView||c is PictureBox)c.BackColor=surface;else if(!(c is Button))c.BackColor=card?surface:background;c.ForeColor=foreground;var button=c as Button;if(button!=null){button.BackColor=surface;button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderColor=border;if(button is RoundedButton){((RoundedButton)button).BorderColor=border;}}var combo=c as ComboBox;if(combo!=null)combo.FlatStyle=FlatStyle.Flat;foreach(Control child in c.Controls)paint(child);};paint(this);
  BackColor=background;log.BackColor=surface;playlistList.BackColor=surface;
  foreach(var b in new[]{paste,manualPreview,browse,settingsButton,aboutButton,checkUpdateButton,logToggle,copyLog,update,cancel,openFolder}){b.BackColor=surface;b.ForeColor=foreground;if(b is RoundedButton){((RoundedButton)b).BorderColor=border;b.Invalidate();}}
  checkUpdateButton.BackColor=UiStyle.AccentRed;checkUpdateButton.ForeColor=Color.White;((RoundedButton)checkUpdateButton).BorderColor=UiStyle.AccentRed;checkUpdateButton.Invalidate();
  download.BackColor=UiStyle.AccentRed;download.ForeColor=Color.White;if(download is RoundedButton){((RoundedButton)download).BorderColor=UiStyle.AccentRed;download.Invalidate();}
  mainKofi.BackColor=UiStyle.AccentRed;mainKofi.ForeColor=Color.White;if(mainKofi is RoundedButton){((RoundedButton)mainKofi).BorderColor=UiStyle.AccentRed;mainKofi.Invalidate();}
  UpdateFormatButtons();if(transferTelemetryActive)UpdateTransferTelemetry();
  foreach(Control c in FindCreditControls(this))c.ForeColor=dark?Color.FromArgb(145,150,162):Color.FromArgb(125,130,140);SetBadge(currentPreview!=null?currentPreview.Kind:"PREVIEW");if(IsHandleCreated){try{int value=dark?1:0;DwmSetWindowAttribute(Handle,20,ref value,4);}catch{}}Invalidate(true);
 }
 void ToggleLog(){if(logBox==null)return;logBox.Visible=!logBox.Visible;logToggle.Text=logBox.Visible?L.T("HideDetails",settings.Language):L.T("Details",settings.Language);if(logBox.Visible)log.SelectionStart=log.TextLength;}
 void CopyWholeLog(){try{string text=log.Text;if(String.IsNullOrWhiteSpace(text))text=status.Text+Environment.NewLine+resultSummary.Text;Clipboard.SetText(text);string old=status.Text;status.Text=L.T("LogCopied",settings.Language);var t=new System.Windows.Forms.Timer{Interval=1800};t.Tick+=(s,e)=>{t.Stop();t.Dispose();if(!busy)status.Text=old;};t.Start();}catch{MessageBox.Show(this,L.T("LogCopyError",settings.Language),"Ocular Orifice");}}

 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);ApplyTheme();}
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);

 void Line(string s){
  if(String.IsNullOrWhiteSpace(s))return;s=Regex.Replace(s,@"\x1B\[[0-?]*[ -/]*[@-~]","");if(InvokeRequired){BeginInvoke(new Action<string>(Line),s);return;}
  var p=Regex.Match(s,@"^PROGRESS:\s*([0-9.]+)%\|([^|]*)\|([^|]*)");
  if(p.Success){double value;Double.TryParse(p.Groups[1].Value,NumberStyles.Any,CultureInfo.InvariantCulture,out value);string speed=p.Groups[2].Value.Trim();string eta=p.Groups[3].Value.Trim();DateTime now=DateTime.UtcNow;if(value!=lastTransferPercent||!IsZeroSpeed(speed))lastTransferActivityUtc=now;lastTransferPercent=value;lastTransferSpeed=speed;lastTransferEta=eta;transferTelemetryActive=true;progress.Style=ProgressBarStyle.Continuous;progress.Value=Math.Min(100,Math.Max(0,(int)value));status.Text=L.T("Downloading",settings.Language);UpdateTransferTelemetry();return;}
  var item=Regex.Match(s,@"^ITEM:([^:]*):(.*)$");if(item.Success){transferTelemetryActive=false;networkState.Text="";status.Text="Stavka "+item.Groups[1].Value+": "+item.Groups[2].Value;progress.Value=0;progressDetails.Text="";return;}
  if(s.StartsWith("[Merger]")||s.StartsWith("[VideoConvertor]")||s.StartsWith("[VideoRemuxer]")||s.StartsWith("[ExtractAudio]")){transferTelemetryActive=false;networkState.Text="";status.Text=L.T("Processing",settings.Language);progress.Style=ProgressBarStyle.Marquee;}
  if(log.TextLength>80000)log.Text=log.Text.Substring(log.TextLength-40000);log.AppendText(s+Environment.NewLine);
 }

 static bool IsZeroSpeed(string speed){if(String.IsNullOrWhiteSpace(speed)||speed.Equals("NA",StringComparison.OrdinalIgnoreCase))return true;var m=Regex.Match(speed,@"([0-9]+(?:\.[0-9]+)?)");double n;return !m.Success||!Double.TryParse(m.Groups[1].Value,NumberStyles.Any,CultureInfo.InvariantCulture,out n)||n<=0.0001;}
 bool NetworkAvailable(){try{return NetworkInterface.GetIsNetworkAvailable();}catch{return true;}}
 void BeginTransferTelemetry(){transferTelemetryActive=true;lastTransferActivityUtc=DateTime.UtcNow;lastTransferPercent=-1;lastTransferSpeed="";lastTransferEta="";progressDetails.Text="0%";UpdateTransferTelemetry();}
 void EndTransferTelemetry(bool clearDetails){transferTelemetryActive=false;networkState.Text="";if(clearDetails)progressDetails.Text="";}
 void UpdateTransferTelemetry(){
  if(!transferTelemetryActive){if(busy){bool connected=NetworkAvailable();networkState.Text="● "+L.T(connected?"Online":"Offline",settings.Language);networkState.ForeColor=connected?ForeColor:Color.FromArgb(232,73,82);}return;}
  bool online=NetworkAvailable();bool waiting=online&&lastTransferActivityUtc!=DateTime.MinValue&&(DateTime.UtcNow-lastTransferActivityUtc)>TimeSpan.FromSeconds(12);
  var parts=new List<string>();if(lastTransferPercent>=0)parts.Add(lastTransferPercent.ToString("0.0",CultureInfo.InvariantCulture)+"%");if(!online||waiting)parts.Add("0 KB/s");else if(!String.IsNullOrWhiteSpace(lastTransferSpeed)&&lastTransferSpeed!="NA")parts.Add(lastTransferSpeed);if(online&&!waiting&&!String.IsNullOrWhiteSpace(lastTransferEta)&&lastTransferEta!="NA")parts.Add("ETA "+lastTransferEta);progressDetails.Text=String.Join("  •  ",parts.ToArray());
  if(!online){networkState.Text="● "+L.T("Offline",settings.Language);networkState.ForeColor=Color.FromArgb(232,73,82);status.Text=L.T("WaitingForNetwork",settings.Language);}
  else if(waiting){networkState.Text="● "+L.T("WaitingForData",settings.Language);networkState.ForeColor=Color.FromArgb(224,174,62);status.Text=L.T("WaitingForData",settings.Language);}
  else{networkState.Text="● "+L.T("Online",settings.Language);networkState.ForeColor=Color.FromArgb(61,196,118);if(status.Text==L.T("WaitingForNetwork",settings.Language)||status.Text==L.T("WaitingForData",settings.Language))status.Text=L.T("Downloading",settings.Language);}
 }

 DialogResult AskExistingFileAction(string details){
  using(var f=new Form()){
   bool dark=settings.Theme=="dark";
   f.Text="Fajl već postoji";f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MinimizeBox=false;f.MaximizeBox=false;f.ShowInTaskbar=false;f.ClientSize=new Size(520,210);f.Font=new Font("Segoe UI",10);f.BackColor=dark?Color.FromArgb(34,37,45):Color.White;f.ForeColor=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);
   var rootPanel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=2};rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute,46));f.Controls.Add(rootPanel);
   var text=new Label{Text="Finalni fajl već postoji u izabranom folderu."+(String.IsNullOrWhiteSpace(details)?"":"\n\n"+details)+"\n\nDa li želiš da ga zameniš novim downloadom?",Dock=DockStyle.Fill,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft};rootPanel.Controls.Add(text,0,0);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,5,0,0)};
   var cancelBtn=new Button{Text="Otkaži",DialogResult=DialogResult.Cancel,Width=105,Height=34};
   var skipBtn=new Button{Text="Preskoči",DialogResult=DialogResult.No,Width=105,Height=34};
   var replaceBtn=new Button{Text="Zameni",DialogResult=DialogResult.Yes,Width=105,Height=34};
   foreach(var b in new[]{cancelBtn,skipBtn,replaceBtn}){b.FlatStyle=FlatStyle.Flat;b.Margin=new Padding(8,0,0,0);b.BackColor=dark?Color.FromArgb(48,52,62):Color.FromArgb(245,246,249);b.ForeColor=f.ForeColor;}
   replaceBtn.BackColor=UiStyle.AccentRed;replaceBtn.ForeColor=Color.White;replaceBtn.FlatAppearance.BorderSize=0;
   UiStyle.RoundButton(cancelBtn,9);UiStyle.RoundButton(skipBtn,9);UiStyle.RoundButton(replaceBtn,9);buttons.Controls.Add(cancelBtn);buttons.Controls.Add(skipBtn);buttons.Controls.Add(replaceBtn);rootPanel.Controls.Add(buttons,0,1);f.AcceptButton=replaceBtn;f.CancelButton=cancelBtn;
   return f.ShowDialog(this);
  }
 }

 internal static string CheckWritableDirectory(string value){
  if(String.IsNullOrWhiteSpace(value))throw new ArgumentException("Folder path is empty.");
  string path=Path.GetFullPath(value);Directory.CreateDirectory(path);
  string probe=Path.Combine(path,".ocular-write-"+Guid.NewGuid().ToString("N")+".tmp");
  using(var stream=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){stream.WriteByte(1);stream.Flush();}
  return path;
 }
 string ChooseWritableTarget(){
  while(true){
   try{return CheckWritableDirectory(folder.Text);}
   catch(Exception ex){
    Line("Download folder check: "+folder.Text+"\n"+ex.ToString());
    if(ShowFileRecovery(L.T("FolderWriteFailed",settings.Language)+"\n"+folder.Text+"\n\n"+ex.Message,null,false)!=DialogResult.Retry)return null;
    string choice=FolderPicker.Choose(Handle,folder.Text,settings.Language);if(choice==null)return null;folder.Text=choice;
   }
  }
 }
 DialogResult ShowFileRecovery(string message,string retainedFolder,bool completed){
  using(var dialog=new Form()){
   bool dark=settings.Theme=="dark";dialog.Text="Ocular Orifice";dialog.StartPosition=FormStartPosition.CenterParent;dialog.ClientSize=new Size(620,380);dialog.MinimumSize=new Size(460,340);dialog.Font=Font;dialog.AutoScaleMode=AutoScaleMode.Dpi;dialog.BackColor=dark?Color.FromArgb(22,24,29):Color.White;dialog.ForeColor=dark?Color.White:Color.Black;dialog.ShowInTaskbar=false;
   var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(18)};
   layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));for(int i=0;i<3;i++)layout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));dialog.Controls.Add(layout);
   var detail=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=dialog.BackColor,ForeColor=dialog.ForeColor,Text=message};layout.Controls.Add(detail,0,0);
   var save=new Button{Text=L.T(completed?"SaveElsewhere":"ChooseAnotherFolder",settings.Language),DialogResult=DialogResult.Retry};
   var open=new Button{Text=L.T("OpenTempFolder",settings.Language),Enabled=completed};
   var close=new Button{Text=L.T("Close",settings.Language),DialogResult=DialogResult.Cancel};
   int row=1;foreach(var button in new[]{save,open,close}){button.Dock=DockStyle.Fill;button.Margin=new Padding(0,6,0,0);button.FlatStyle=FlatStyle.Flat;button.BackColor=dark?Color.FromArgb(37,40,49):Color.FromArgb(244,246,250);button.ForeColor=dialog.ForeColor;layout.Controls.Add(button,0,row++);}
   save.BackColor=UiStyle.AccentRed;save.ForeColor=Color.White;
   open.Click+=(sender,args)=>{try{Process.Start(new ProcessStartInfo(retainedFolder){UseShellExecute=true});}catch(Exception ex){Line(ex.ToString());MessageBox.Show(dialog,ex.Message);}};
   dialog.CancelButton=close;return dialog.ShowDialog(this);
  }
 }
 async Task<string> SaveMediaWithRecovery(string media,string destination){
  while(true){
   try{await Task.Run(()=>PromoteStage(media,destination));return destination;}
   catch(Exception ex){
    if(!(ex is IOException)&&!(ex is UnauthorizedAccessException)&&!(ex is System.Security.SecurityException))throw;
    Line("Save media: "+destination+"\n"+ex.ToString());
    string message=L.T("SaveFailedRetained",settings.Language)+"\n\n"+destination+"\n\n"+ex.Message+"\n\n"+L.T("RetainedFile",settings.Language)+"\n"+media;
    if(ShowFileRecovery(message,Path.GetDirectoryName(media),true)!=DialogResult.Retry)return null;
    using(var picker=new SaveFileDialog{Title=L.T("SaveElsewhere",settings.Language),FileName=Path.GetFileName(destination),Filter="Media (*"+Path.GetExtension(media)+")|*"+Path.GetExtension(media),DefaultExt=Path.GetExtension(media).TrimStart('.'),AddExtension=true,OverwritePrompt=true,CheckPathExists=true}){
     if(picker.ShowDialog(this)!=DialogResult.OK)return null;
     destination=picker.FileName;
     if(Path.GetFullPath(destination).Equals(Path.GetFullPath(media),StringComparison.OrdinalIgnoreCase))return null;
    }
   }
  }
 }

 async Task Work(bool refresh){
  if(busy)return;
  if(!refresh&&!Core.ValidUrl(url.Text.Trim())){MessageBox.Show(this,"Unesi ispravan http/https link videa ili plejliste.");return;}
  string playlistItems="";
  if(!refresh&&playlist.Checked&&playlistList.Items.Count>0){int count=0;foreach(ListViewItem i in playlistList.Items)if(i.Checked)count++;if(count==0){MessageBox.Show(this,"Nije izabrana nijedna stavka plejliste.");return;}playlistItems=GetPlaylistItemSpec();}
  busy=true;currentWorkRefresh=refresh;if(previewCancellation!=null)previewCancellation.Cancel();cancellation=new CancellationTokenSource();var token=cancellation.Token;cancel.Text=refresh?L.T("Cancel",settings.Language):L.T("CancelDownload",settings.Language);SetBusyUi(true);EndTransferTelemetry(true);log.Clear();progress.Style=ProgressBarStyle.Marquee;progressDetails.Text="";resultSummary.Text=refresh?"Proveravam komponente…":"Proveravam kvalitet i YouTube pristup…";
  string stage=null;bool retainStage=false;string operation=L.T("CheckFolder",settings.Language),operationPath=folder.Text;
  try{
   string target=null;
   if(!refresh){target=ChooseWritableTarget();if(target==null){status.Text=L.T("Cancelled",settings.Language);resultSummary.Text=status.Text;return;}settings.DownloadFolder=target;SaveSettingsQuiet();}
   operation=L.T("PrepareComponents",settings.Language);operationPath=root;Directory.CreateDirectory(root);
   if(refresh){StopProviderServer();providerVerified=false;}
   await Bootstrap(refresh,true,token);
   if(refresh){settings.LastUpdateCheckUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);SaveSettingsQuiet();status.Text="Komponente su proverene i ažurirane.";resultSummary.Text="✓ Komponente su spremne.";progress.Style=ProgressBarStyle.Continuous;progress.Value=100;return;}

   string bin=Path.Combine(root,"bin"),provider=Path.Combine(root,"provider"),plugins=Path.Combine(bin,"yt-dlp-plugins");
   await EnsureProviderServer(bin,Path.Combine(provider,"server"),token);
   if(!await PingProvider(token))throw new InvalidOperationException("PO-token servis nije spreman. Download nije pokrenut.");

   string selectedMode=Convert.ToString(mode.SelectedItem),selectedQuality=Convert.ToString(quality.SelectedItem);
   if(playlist.Checked){
    status.Text="Preuzimam plejlistu…";resultSummary.Text="PO-token servis je spreman. Kvalitet se bira za svaku stavku prema izabranom preset-u.";
    var output=new StringBuilder();bool tokenFailure=false;
    Action<string> capture=s=>{lock(output)output.AppendLine(s);if(Core.HasPoTokenFailure(s))tokenFailure=true;Line(s);};
    string[] args=Core.Args(url.Text.Trim(),target,bin,provider,plugins,selectedMode,selectedQuality,true,playlistItems,settings.FilenameLength,false,false,false);
    BeginTransferTelemetry();int code=await Run(Path.Combine(bin,"yt-dlp.exe"),args,capture,token,null);EndTransferTelemetry(false);token.ThrowIfCancellationRequested();
    if(tokenFailure)throw new InvalidOperationException("PO-token servis je izgubio vezu tokom preuzimanja. Zaustavljeno je da aplikacija ne bi tiho prešla na lošiji kvalitet.");
    if(code!=0)throw new InvalidOperationException(Core.Friendly(output.ToString(),settings.Language));
    string optionalNote=await DownloadOptionalSidecars(url.Text.Trim(),target,bin,plugins,true,playlistItems,selectedMode,token);
    status.Text="Gotovo!";resultSummary.Text="✓ Plejlista je završena.\nIzabrani preset: "+selectedQuality+(String.IsNullOrWhiteSpace(optionalNote)?"":"\n"+optionalNote);EndTransferTelemetry(false);progressDetails.Text="100%";progress.Style=ProgressBarStyle.Continuous;progress.Value=100;return;
   }

   PreflightResult pre=await Preflight(url.Text.Trim(),target,bin,plugins,selectedMode,selectedQuality,token);
   if(selectedMode.StartsWith("Video",StringComparison.OrdinalIgnoreCase)&&Core.LowResolution(pre.Resolution,selectedQuality)){
    string warning=String.Format(CultureInfo.InvariantCulture,L.T("LowQualityPrompt",settings.Language),pre.Resolution,selectedQuality);
    Line("Quality warning: "+pre.Resolution+" / "+selectedQuality);
    if(MessageBox.Show(this,warning,"Ocular Orifice",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
     status.Text=L.T("Cancelled",settings.Language);resultSummary.Text=L.T("LowQualityCancelled",settings.Language);return;
    }
   }
   bool replaceApproved=false;
   if(!String.IsNullOrWhiteSpace(pre.PredictedFile)&&File.Exists(pre.PredictedFile)){
    DialogResult action=AskExistingFileAction("Novi izbor: "+PreflightDisplay(pre));
    if(action==DialogResult.Cancel){status.Text=L.T("Cancelled",settings.Language);resultSummary.Text="Postojeći fajl nije promenjen.";progressDetails.Text="";progress.Style=ProgressBarStyle.Continuous;progress.Value=0;return;}
    if(action==DialogResult.No){status.Text="Preskočeno.";resultSummary.Text="Postojeći fajl je zadržan.";progressDetails.Text="";progress.Style=ProgressBarStyle.Continuous;progress.Value=100;return;}
    replaceApproved=true;
   }

   if(!await PingProvider(token))throw new InvalidOperationException("PO-token servis više nije spreman. Download nije pokrenut.");
   if(String.IsNullOrWhiteSpace(pre.PredictedFile))throw new InvalidOperationException("Nije potvrđena završna putanja fajla. Download nije pokrenut.");
   operation=L.T("PrepareTemp",settings.Language);stage=CreateDownloadStage();operationPath=stage;Directory.CreateDirectory(stage);
   status.Text=L.T("Downloading",settings.Language);resultSummary.Text="Izabrano: "+PreflightDisplay(pre);progress.Style=ProgressBarStyle.Marquee;progress.Value=0;
   var downloadOutput=new StringBuilder();bool qualityFailure=false;string actualFormat=pre.FormatId;
   Action<string> downloadCapture=s=>{
    lock(downloadOutput)downloadOutput.AppendLine(s);
    if(Core.HasPoTokenFailure(s))qualityFailure=true;
    var fm=Regex.Match(s,@"Downloading\s+1\s+format\(s\):\s*(.+)$",RegexOptions.IgnoreCase);if(fm.Success)actualFormat=fm.Groups[1].Value.Trim();
    Line(s);
   };
   string[] downloadArgs=Core.StagedArgs(Core.Args(url.Text.Trim(),stage,bin,provider,plugins,selectedMode,selectedQuality,false,"",settings.FilenameLength,false,false,false));
   downloadArgs=Core.PinFormat(downloadArgs,pre.FormatId);
   BeginTransferTelemetry();int downloadCode=await Run(Path.Combine(bin,"yt-dlp.exe"),downloadArgs,downloadCapture,token,null);EndTransferTelemetry(false);token.ThrowIfCancellationRequested();
   string raw=downloadOutput.ToString();
   if(qualityFailure||Core.HasPoTokenFailure(raw))throw new InvalidOperationException("YouTube kvalitetni streamovi nisu potvrđeni. Privremeni download je odbačen; postojeći fajl nije promenjen.");
   if(downloadCode!=0){retainStage=true;throw new InvalidOperationException(Core.Friendly(raw,settings.Language));}

   retainStage=true; // Preserve completed media if validation or promotion fails.
   Line("Download staging folder: "+stage);
   string media=FindPrimaryMedia(stage,selectedMode);if(String.IsNullOrWhiteSpace(media))throw new InvalidOperationException("Download je završen, ali finalni media fajl nije pronađen. Ništa nije zamenjeno.");
   MediaSummary summary=await ProbeMedia(media,bin,token);summary.FormatId=actualFormat;
   if(selectedMode.StartsWith("Video",StringComparison.OrdinalIgnoreCase)){
    if(summary.Height<=0)throw new InvalidOperationException("Finalni video nije prošao proveru rezolucije. Ništa nije zamenjeno.");
    if(!Core.MatchesResolution(pre.Resolution,summary.Width,summary.Height))throw new InvalidOperationException("Finalna rezolucija "+summary.Width+"×"+summary.Height+" se ne poklapa sa proverenom "+pre.Resolution+". Privremeni fajl je sačuvan za proveru.");
   }
   string destination=Path.ChangeExtension(pre.PredictedFile,Path.GetExtension(media));
   string targetPrefix=Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   if(!Path.GetFullPath(destination).StartsWith(targetPrefix,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Finalna putanja nije u izabranom download folderu.");
   if(File.Exists(destination)&&!replaceApproved){
    DialogResult action=AskExistingFileAction("Novi fajl: "+SummaryOneLine(summary));
    if(action==DialogResult.Cancel){status.Text=L.T("Cancelled",settings.Language);resultSummary.Text="Novi download je odbačen. Postojeći fajl nije promenjen.";retainStage=false;return;}
    if(action==DialogResult.No){status.Text="Preskočeno.";resultSummary.Text="Novi download je odbačen. Postojeći fajl je zadržan.";retainStage=false;return;}
    replaceApproved=true;
   }

   operation=L.T("SaveMedia",settings.Language);operationPath=destination;
   destination=await SaveMediaWithRecovery(media,destination);
   if(destination==null){status.Text=L.T("MediaRetained",settings.Language);resultSummary.Text=status.Text+"\n"+media;return;}
   try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch{}
   stage=null;summary.FilePath=destination;
   string sidecarNote=destination==Path.ChangeExtension(pre.PredictedFile,Path.GetExtension(media))?await DownloadOptionalSidecars(url.Text.Trim(),target,bin,plugins,false,"",selectedMode,token):L.T("SidecarsSkipped",settings.Language);
   status.Text="Gotovo!";resultSummary.Text=BuildCompletionSummary(summary)+(String.IsNullOrWhiteSpace(sidecarNote)?"":"\n"+sidecarNote);EndTransferTelemetry(false);progressDetails.Text="100%";progress.Style=ProgressBarStyle.Continuous;progress.Value=100;
  }catch(OperationCanceledException){retainStage=true;EndTransferTelemetry(true);status.Text=L.T("Cancelled",settings.Language);resultSummary.Text=L.T("DownloadCancelledSafe",settings.Language);}
   catch(Exception ex){EndTransferTelemetry(true);status.Text=L.T("Failed",settings.Language);resultSummary.Text=L.T("DownloadFailedSafe",settings.Language);string message=operation+"\n"+operationPath+"\n\n"+ex.Message;Line(ex.ToString());Line(message);MessageBox.Show(this,message,"Ocular Orifice",MessageBoxButtons.OK,MessageBoxIcon.Information);}
  finally{EndTransferTelemetry(false);if(!String.IsNullOrWhiteSpace(stage)){if(retainStage)Line(L.T("PartialRetained",settings.Language)+" "+stage);else try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch{}}busy=false;currentWorkRefresh=false;if(cancellation!=null){cancellation.Dispose();cancellation=null;}cancel.Text=L.T("CancelDownload",settings.Language);SetBusyUi(false);if(progress.Style==ProgressBarStyle.Marquee){progress.Style=ProgressBarStyle.Continuous;progress.Value=0;}}
 }

 async Task<string> DownloadOptionalSidecars(string address,string target,string bin,string plugins,bool isPlaylist,string playlistItems,string selectedMode,CancellationToken token){
  if(selectedMode.StartsWith("Audio",StringComparison.OrdinalIgnoreCase)||(!settings.Subtitles&&!settings.Description))return "";
  status.Text="Čuvam dodatne informacije…";
  var output=new StringBuilder();
  try{
   string[] args=Core.SidecarArgs(address,target,bin,plugins,isPlaylist,playlistItems,settings.FilenameLength,settings.Subtitles,settings.Description);
   int code=await Run(Path.Combine(bin,"yt-dlp.exe"),args,s=>{lock(output)output.AppendLine(s);Line(s);},token,null);token.ThrowIfCancellationRequested();
   if(code==0)return "";
   string raw=output.ToString();
   if(raw.IndexOf("429",StringComparison.OrdinalIgnoreCase)>=0&&raw.IndexOf("subtitle",StringComparison.OrdinalIgnoreCase)>=0){Line("Opcioni titlovi nisu preuzeti zbog YouTube HTTP 429 ograničenja. Video je sačuvan normalno.");return "⚠ Video je sačuvan; titlovi trenutno nisu dostupni (YouTube 429).";}
   Line("Opcioni description/titlovi nisu završeni. Media fajl je već bezbedno sačuvan.");return "⚠ Video je sačuvan; neki opcioni dodatni fajlovi nisu preuzeti.";
  }catch(OperationCanceledException){throw;}
   catch(Exception ex){Line("Opcioni dodaci: "+ex.Message);return "⚠ Video je sačuvan; opcioni dodatni fajlovi nisu preuzeti.";}
 }

 async Task<PreflightResult> Preflight(string address,string target,string bin,string plugins,string selectedMode,string selectedQuality,CancellationToken token){
  status.Text="Proveravam najbolji dostupni kvalitet…";var output=new StringBuilder();string[] args=Core.PreflightArgs(address,target,bin,plugins,selectedMode,selectedQuality,settings.FilenameLength);
  int code=await Run(Path.Combine(bin,"yt-dlp.exe"),args,s=>{lock(output)output.AppendLine(s);Line(s);},token,null);token.ThrowIfCancellationRequested();string raw=output.ToString();
  if(Core.HasPoTokenFailure(raw))throw new InvalidOperationException("PO-token nije potvrđen. Download je zaustavljen pre preuzimanja da ne bi pao na 360p fallback.");
  if(code!=0)throw new InvalidOperationException(Core.Friendly(raw,settings.Language));
  var result=new PreflightResult();
  foreach(string line in raw.Replace("\r","").Split('\n')){
   if(line.StartsWith("PRECHECK:",StringComparison.Ordinal)){string[] q=line.Substring(9).Split('|');if(q.Length>0)result.FormatId=q[0].Trim();if(q.Length>1)result.Resolution=q[1].Trim();if(q.Length>2)result.VCodec=q[2].Trim();if(q.Length>3)result.ACodec=q[3].Trim();}
   else if(line.StartsWith("PREFILE:",StringComparison.Ordinal)){string f=line.Substring(8).Trim();if(!String.IsNullOrWhiteSpace(f)){if(!Path.IsPathRooted(f))f=Path.Combine(target,f);try{result.PredictedFile=Path.GetFullPath(f);}catch{result.PredictedFile=f;}}}
  }
  if(String.IsNullOrWhiteSpace(result.FormatId))throw new InvalidOperationException("Nije moguće potvrditi format pre downloada. Download nije pokrenut.");
  if(selectedMode.StartsWith("Video",StringComparison.OrdinalIgnoreCase)){
   int w,h;Core.ParseResolution(result.Resolution,out w,out h);
   if(w<=0||h<=0)throw new InvalidOperationException(L.T("UnknownResolution",settings.Language));
  }
  Line("Quality preflight: "+PreflightDisplay(result));return result;
 }

 string PreflightDisplay(PreflightResult p){
  var parts=new List<string>();if(!String.IsNullOrWhiteSpace(p.Resolution)&&p.Resolution!="NA")parts.Add(p.Resolution.Replace("x","×"));if(!String.IsNullOrWhiteSpace(p.VCodec)&&p.VCodec!="none"&&p.VCodec!="NA")parts.Add(FriendlyCodec(p.VCodec));if(!String.IsNullOrWhiteSpace(p.ACodec)&&p.ACodec!="none"&&p.ACodec!="NA")parts.Add(FriendlyCodec(p.ACodec));if(!String.IsNullOrWhiteSpace(p.FormatId))parts.Add("format "+p.FormatId.Replace("+"," + "));return String.Join(" · ",parts.ToArray());
 }

 static string FriendlyCodec(string codec){string c=(codec??"").ToLowerInvariant();if(c.StartsWith("h264")||c.StartsWith("avc1"))return "H.264";if(c.StartsWith("av01")||c=="av1")return "AV1";if(c.StartsWith("vp9"))return "VP9";if(c.StartsWith("aac")||c.StartsWith("mp4a"))return "AAC";if(c.StartsWith("opus"))return "Opus";if(c.StartsWith("mp3"))return "MP3";return (codec??"").ToUpperInvariant();}
 static int ResolutionHeight(string resolution){if(String.IsNullOrWhiteSpace(resolution))return 0;var m=Regex.Match(resolution,@"[x×](\d+)$");int h;return m.Success&&Int32.TryParse(m.Groups[1].Value,out h)?h:0;}
 static string SummaryOneLine(MediaSummary m){var p=new List<string>();if(m.Width>0&&m.Height>0)p.Add(m.Width+"×"+m.Height);if(!String.IsNullOrWhiteSpace(m.VideoCodec))p.Add(FriendlyCodec(m.VideoCodec));if(m.Fps>0)p.Add(m.Fps.ToString(m.Fps%1==0?"0":"0.##",CultureInfo.InvariantCulture)+" fps");if(!String.IsNullOrWhiteSpace(m.AudioCodec))p.Add("Audio "+FriendlyCodec(m.AudioCodec));if(!String.IsNullOrWhiteSpace(m.FormatId))p.Add("Formats "+m.FormatId.Replace("+"," + "));return String.Join(" · ",p.ToArray());}
 static string BuildCompletionSummary(MediaSummary m){var lines=new List<string>{"✓ Gotovo"};var video=new List<string>();if(m.Width>0&&m.Height>0)video.Add(m.Width+"×"+m.Height);if(!String.IsNullOrWhiteSpace(m.VideoCodec))video.Add(FriendlyCodec(m.VideoCodec));if(m.Fps>0)video.Add(m.Fps.ToString(m.Fps%1==0?"0":"0.##",CultureInfo.InvariantCulture)+" fps");if(video.Count>0)lines.Add(String.Join(" · ",video.ToArray()));if(!String.IsNullOrWhiteSpace(m.AudioCodec))lines.Add("Audio: "+FriendlyCodec(m.AudioCodec));if(!String.IsNullOrWhiteSpace(m.FormatId))lines.Add("Formats: "+m.FormatId.Replace("+"," + "));return String.Join(Environment.NewLine,lines.ToArray());}

 string DownloadStageRoot(){return Path.Combine(Path.GetTempPath(),"OcularOrifice","downloads");}
 string CreateDownloadStage(){
  string identity="short-stage-v1\n"+url.Text.Trim()+"\n"+Path.GetFullPath(folder.Text)+"\n"+mode.SelectedItem+"\n"+quality.SelectedItem+"\n"+settings.FilenameLength;
  using(var sha=SHA256.Create())return Path.Combine(DownloadStageRoot(),BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-",""));
 }

 static string FindPrimaryMedia(string stage,string selectedMode){
  string[] wanted=selectedMode.IndexOf("WAV",StringComparison.OrdinalIgnoreCase)>=0?new[]{".wav"}:selectedMode.IndexOf("MP3",StringComparison.OrdinalIgnoreCase)>=0?new[]{".mp3"}:new[]{".mp4",".mkv",".webm",".mov"};
  try{return Directory.GetFiles(stage,"media.*",SearchOption.TopDirectoryOnly).Where(f=>wanted.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase)&&Path.GetFileNameWithoutExtension(f).Equals("media",StringComparison.OrdinalIgnoreCase)).OrderByDescending(f=>new FileInfo(f).Length).FirstOrDefault();}
  catch(Exception ex){throw new IOException("Ne mogu da pročitam privremeni download folder: "+stage+". "+ex.Message,ex);}
 }
 static string RelativeTo(string rootPath,string fullPath){string r=Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;string f=Path.GetFullPath(fullPath);return f.StartsWith(r,StringComparison.OrdinalIgnoreCase)?f.Substring(r.Length):Path.GetFileName(f);}
 internal static void PromoteStage(string mainMedia,string destination){
  string mainDest=destination;Directory.CreateDirectory(Path.GetDirectoryName(mainDest));
  string temp=Path.Combine(Path.GetDirectoryName(mainDest),".ocular-new-"+Guid.NewGuid().ToString("N"));
  try{File.Copy(mainMedia,temp,false);
  if(File.Exists(mainDest)){
   string backup=Path.Combine(Path.GetDirectoryName(mainDest),".ocular-backup-"+Guid.NewGuid().ToString("N"));
   try{File.Replace(temp,mainDest,backup);try{if(File.Exists(backup))File.Delete(backup);}catch{}}
   catch{
    if(!File.Exists(temp))throw;
    File.Move(mainDest,backup);
    try{File.Move(temp,mainDest);try{File.Delete(backup);}catch{}}
    catch{try{if(File.Exists(mainDest))File.Delete(mainDest);if(File.Exists(backup))File.Move(backup,mainDest);}catch{}throw;}
   }
  }else File.Move(temp,mainDest);
  }finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
 }

 async Task<MediaSummary> ProbeMedia(string file,string bin,CancellationToken token){
  var output=new StringBuilder();int code=await Run(Path.Combine(bin,"ffprobe.exe"),new[]{"-v","quiet","-print_format","json","-show_streams","--",file},s=>{lock(output)output.AppendLine(s);},token,null);if(code!=0)throw new InvalidOperationException("ffprobe nije uspeo da proveri finalni fajl.");
  var result=new MediaSummary{FilePath=file};var js=new JavaScriptSerializer();js.MaxJsonLength=Int32.MaxValue;var data=js.Deserialize<Dictionary<string,object>>(output.ToString());object streamsObj;if(data!=null&&data.TryGetValue("streams",out streamsObj)){var streams=streamsObj as IEnumerable;if(streams!=null)foreach(object o in streams){var d=o as Dictionary<string,object>;if(d==null)continue;string type=GetDictString(d,"codec_type"),codec=GetDictString(d,"codec_name");if(type=="video"){result.VideoCodec=codec;result.Width=(int)GetLong(d,"width");result.Height=(int)GetLong(d,"height");result.Fps=ParseRate(GetDictString(d,"avg_frame_rate"));if(result.Fps<=0)result.Fps=ParseRate(GetDictString(d,"r_frame_rate"));}else if(type=="audio"&&String.IsNullOrWhiteSpace(result.AudioCodec))result.AudioCodec=codec;}}
  return result;
 }
 static double ParseRate(string value){if(String.IsNullOrWhiteSpace(value))return 0;string[] p=value.Split('/');double a,b;if(p.Length==2&&Double.TryParse(p[0],NumberStyles.Any,CultureInfo.InvariantCulture,out a)&&Double.TryParse(p[1],NumberStyles.Any,CultureInfo.InvariantCulture,out b)&&b!=0)return a/b;double x;return Double.TryParse(value,NumberStyles.Any,CultureInfo.InvariantCulture,out x)?x:0;}

 void SetBusyUi(bool value){formatMp4.Enabled=formatMp3.Enabled=formatWav.Enabled=formatSubs.Enabled=!value;download.Enabled=update.Enabled=openFolder.Enabled=browse.Enabled=paste.Enabled=manualPreview.Enabled=url.Enabled=folder.Enabled=mode.Enabled=playlist.Enabled=settingsButton.Enabled=aboutButton.Enabled=checkUpdateButton.Enabled=!value;quality.Enabled=!value&&mode.SelectedIndex==0;cancel.Enabled=value;playlistList.Enabled=rangeFrom.Enabled=rangeTo.Enabled=selectAll.Enabled=selectNone.Enabled=applyRange.Enabled=!value;}

 public static async Task<int> Run(string exe,string[] args,Action<string> line,CancellationToken token,string workDir){
  var info=new ProcessStartInfo(exe,String.Join(" ",args.Select(Core.Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};if(!String.IsNullOrWhiteSpace(workDir))info.WorkingDirectory=workDir;if(Path.GetFileName(exe).Equals("deno.exe",StringComparison.OrdinalIgnoreCase)&&!String.IsNullOrWhiteSpace(workDir))ConfigureProviderEnvironment(info,workDir);
  token.ThrowIfCancellationRequested();
  using(var p=new Process{StartInfo=info}){p.Start();using(token.Register(()=>{try{using(var kill=Process.Start(new ProcessStartInfo("taskkill.exe","/PID "+p.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true})){if(kill!=null&&!kill.WaitForExit(5000)){try{p.Kill();}catch{}}}}catch{}})){var a=Pump(p.StandardOutput,line);var b=Pump(p.StandardError,line);await Task.Run(()=>p.WaitForExit());await Task.WhenAll(a,b);token.ThrowIfCancellationRequested();return p.ExitCode;}}
 }
 public static Task<int> Run(string exe,string[] args,Action<string> line,CancellationToken token){return Run(exe,args,line,token,null);}
 static async Task Pump(StreamReader reader,Action<string> line){string s;while((s=await reader.ReadLineAsync())!=null)line(s);}

 async Task<bool> PingProvider(CancellationToken token){
  try{using(var http=new HttpClient()){http.Timeout=TimeSpan.FromSeconds(2);using(var response=await http.GetAsync("http://127.0.0.1:4416/ping",token))return response.IsSuccessStatusCode;}}catch{return false;}
 }
 async Task<bool> StartProviderServerOnce(string bin,string server,CancellationToken token){
  StopProviderServer();
  string deno=Path.Combine(bin,"deno.exe"),nodeModules=Path.Combine(server,"node_modules"),script=Path.Combine(server,"src","main.ts");
  if(!File.Exists(deno)||!Directory.Exists(nodeModules)||!File.Exists(script))return false;
  status.Text="Pokrećem YouTube PO-token servis…";
  // Run from the provider server root. This keeps Deno/package resolution stable on clean PCs.
  var args=new[]{"run","--frozen","--no-prompt","--node-modules-dir=auto","--allow-env","--allow-net","--allow-ffi="+nodeModules,"--allow-read="+server,"--allow-write="+server,"src/main.ts","--host","127.0.0.1","--port","4416"};
  var info=new ProcessStartInfo(deno,String.Join(" ",args.Select(Core.Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=server};
  ConfigureProviderEnvironment(info,server);
  var p=new Process{StartInfo=info,EnableRaisingEvents=true};p.OutputDataReceived+=(s,e)=>{if(!String.IsNullOrWhiteSpace(e.Data))Line("[provider] "+e.Data);};p.ErrorDataReceived+=(s,e)=>{if(!String.IsNullOrWhiteSpace(e.Data))Line("[provider] "+e.Data);};
  try{p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();providerServer=p;providerServerOwned=true;}catch(Exception ex){Line("[provider] Start failed: "+ex.Message);try{p.Dispose();}catch{}return false;}
  // A clean machine may need time to warm the Deno/npm cache. Allow up to ~30 s.
  for(int i=0;i<120;i++){token.ThrowIfCancellationRequested();if(p.HasExited)break;if(await PingProvider(token)){Line("bgutil HTTP provider: pokrenut i potvrđen.");return true;}await Task.Delay(250,token);}
  if(p.HasExited)Line("bgutil HTTP provider je prerano završen (exit "+p.ExitCode+").");else Line("bgutil HTTP provider nije odgovorio u roku od 30 s.");
  StopProviderServer();return false;
 }
 async Task EnsureProviderServer(string bin,string server,CancellationToken token){
  if(await PingProvider(token)){Line("bgutil HTTP provider: spreman na 127.0.0.1:4416.");return;}
  if(await StartProviderServerOnce(bin,server,token))return;
  Line("PO-token servis nije startovao iz prvog pokušaja. Automatski popravljam Deno zavisnosti…");
  if(await RepairProviderDependencies(bin,server,token) && await StartProviderServerOnce(bin,server,token))return;
  throw new InvalidOperationException("PO-token servis nije uspeo da se pokrene ni posle automatske popravke. Download je zaustavljen da ne bi pao na lošiji kvalitet. Otvori Detalji i klikni Kopiraj log za dijagnostiku.");
 }
 void StopProviderServer(){
  if(providerServer==null)return;try{if(providerServerOwned&&!providerServer.HasExited){using(var kill=Process.Start(new ProcessStartInfo("taskkill.exe","/PID "+providerServer.Id+" /T /F"){UseShellExecute=false,CreateNoWindow=true}))if(kill!=null)kill.WaitForExit(2000);}}catch{try{if(!providerServer.HasExited)providerServer.Kill();}catch{}}try{providerServer.Dispose();}catch{}providerServer=null;providerServerOwned=false;
 }

 async Task Bootstrap(bool refresh,bool full,CancellationToken token){
  await bootstrapLock.WaitAsync(token);try{string bin=Path.Combine(root,"bin");Directory.CreateDirectory(bin);using(var http=new HttpClient()){http.Timeout=TimeSpan.FromMinutes(20);http.DefaultRequestHeaders.UserAgent.ParseAdd("OcularOrifice/"+Core.Version);if(refresh||!File.Exists(Path.Combine(bin,"yt-dlp.exe")))await InstallYtDlp(http,bin,refresh,token);if(refresh||!File.Exists(Path.Combine(bin,"deno.exe")))await InstallDeno(http,bin,refresh,token);if(full){if(refresh||!File.Exists(Path.Combine(bin,"ffmpeg.exe"))||!File.Exists(Path.Combine(bin,"ffprobe.exe")))await InstallFfmpeg(http,bin,refresh,token);await EnsureProvider(http,bin,refresh,token);}}}finally{bootstrapLock.Release();}
 }
 async Task InstallYtDlp(HttpClient http,string bin,bool refresh,CancellationToken token){
  status.Text="Proveravam yt-dlp nightly…";string meta=await GetText(http,"https://api.github.com/repos/yt-dlp/yt-dlp-nightly-builds/releases/latest",token);var m=Regex.Match(meta,"\"tag_name\"\\s*:\\s*\"([^\"]+)\"");if(!m.Success)throw new Exception("Ne mogu da pronađem yt-dlp nightly izdanje.");string tag=m.Groups[1].Value,marker=Path.Combine(bin,"yt-dlp.version");if(File.Exists(Path.Combine(bin,"yt-dlp.exe"))&&ReadMarker(marker)==tag){Line("yt-dlp: već aktuelan ("+tag+").");return;}string baseUrl="https://github.com/yt-dlp/yt-dlp-nightly-builds/releases/download/"+Uri.EscapeDataString(tag)+"/";string sums=await GetText(http,baseUrl+"SHA2-256SUMS",token);var hash=Regex.Match(sums,@"(?m)^([a-fA-F0-9]{64})\s+\*?yt-dlp\.exe\s*$");if(!hash.Success)throw new Exception("Nedostaje yt-dlp kontrolni zbir.");await InstallBinary(http,baseUrl+"yt-dlp.exe",hash.Groups[1].Value,"yt-dlp",bin,new[]{"yt-dlp.exe"},false,token);File.WriteAllText(marker,tag,Encoding.UTF8);
 }
 async Task InstallDeno(HttpClient http,string bin,bool refresh,CancellationToken token){
  status.Text="Proveravam Deno…";string metadata=await GetText(http,"https://api.github.com/repos/denoland/deno/releases/latest",token);var tagMatch=Regex.Match(metadata,"\"tag_name\"\\s*:\\s*\"([^\"]+)\"");if(!tagMatch.Success)throw new Exception("Ne mogu da pronađem Deno izdanje.");string tag=tagMatch.Groups[1].Value,marker=Path.Combine(bin,"deno.version");if(File.Exists(Path.Combine(bin,"deno.exe"))&&ReadMarker(marker)==tag){Line("Deno: već aktuelan ("+tag+").");return;}string endpoint="https://github.com/denoland/deno/releases/download/"+Uri.EscapeDataString(tag)+"/deno-x86_64-pc-windows-msvc.zip";var release=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(metadata);string digest=null;foreach(var item in (IEnumerable)release["assets"]){var asset=(Dictionary<string,object>)item;if(Convert.ToString(asset["name"])=="deno-x86_64-pc-windows-msvc.zip"&&asset.ContainsKey("digest"))digest=asset["digest"] as string;}if(digest==null||!Regex.IsMatch(digest,"^sha256:[a-fA-F0-9]{64}$"))throw new Exception("Deno izdanje nema SHA-256 digest.");await InstallBinary(http,endpoint,digest.Substring(7),"deno",bin,new[]{"deno.exe"},true,token);File.WriteAllText(marker,tag,Encoding.UTF8);
 }
 async Task InstallFfmpeg(HttpClient http,string bin,bool refresh,CancellationToken token){
  status.Text="Proveravam FFmpeg…";string endpoint="https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";string hash=Regex.Match(await GetText(http,endpoint+".sha256",token),"[a-fA-F0-9]{64}").Value;if(hash.Length!=64)throw new Exception("Nedostaje FFmpeg kontrolni zbir.");string marker=Path.Combine(bin,"ffmpeg.sha256");if(File.Exists(Path.Combine(bin,"ffmpeg.exe"))&&File.Exists(Path.Combine(bin,"ffprobe.exe"))&&ReadMarker(marker).Equals(hash,StringComparison.OrdinalIgnoreCase)){Line("FFmpeg: već aktuelan.");return;}await InstallBinary(http,endpoint,hash,"ffmpeg",bin,new[]{"ffmpeg.exe","ffprobe.exe"},true,token);File.WriteAllText(marker,hash,Encoding.UTF8);
 }
 async Task<bool> VerifyProvider(string bin,string server,CancellationToken token){
  if(providerVerified)return true;
  string script=Path.Combine(server,"src","generate_once.ts"),nodeModules=Path.Combine(server,"node_modules");
  if(!File.Exists(script)||!Directory.Exists(nodeModules)){Line("[provider check] Missing script or node_modules: "+server);return false;}
  string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);if(String.IsNullOrWhiteSpace(home))home=root;
  string cache=Path.Combine(home,".cache","bgutil-ytdlp-pot-provider");Directory.CreateDirectory(cache);
  var verifyArgs=new[]{"run","--frozen","--no-prompt","--node-modules-dir=auto","--allow-env","--allow-net","--allow-ffi="+nodeModules,"--allow-write="+cache,"--allow-read="+cache+","+server,script,"--version"};
  var verifyOutput=new StringBuilder();int code=await Run(Path.Combine(bin,"deno.exe"),verifyArgs,s=>{lock(verifyOutput)verifyOutput.AppendLine(s);},token,server);
  string text=verifyOutput.ToString();providerVerified=code==0&&Regex.IsMatch(text,@"(?m)^\s*\d+\.\d+\.\d+\s*$");
  if(providerVerified)Line("bgutil Deno provider: provera uspešna.");
  else {Line("[provider check] Exit code: "+code);Line(text);Line("bgutil Deno provider: provera nije uspela; pokušavam popravku zavisnosti…");}
  return providerVerified;
 }
 async Task<bool> PrepareProviderDependencies(string bin,string server,CancellationToken token){
  string deno=Path.Combine(bin,"deno.exe");
  int code=await Run(deno,new[]{"install","--node-modules-dir=auto","--allow-scripts=npm:canvas","--frozen"},Line,token,server);
  if(code!=0)return false;
  // Warm Deno/npm resolution before the HTTP service starts. This is especially useful on a clean PC.
  code=await Run(deno,new[]{"cache","--node-modules-dir=auto","--frozen","src/main.ts"},Line,token,server);
  if(code!=0){Line("Deno cache warm-up nije uspeo; nastavljam sa direktnom proverom providera.");}
  return await VerifyProvider(bin,server,token);
 }
 static string ProviderCache(string server){return Path.Combine(server,".ocular-deno-cache");}
 internal static void ConfigureProviderEnvironment(ProcessStartInfo info,string server){
  info.EnvironmentVariables["DENO_DIR"]=ProviderCache(server);
  info.EnvironmentVariables["DENO_NO_UPDATE_CHECK"]="1";
 }
 async Task<bool> RepairProviderDependencies(string bin,string server,CancellationToken token){
  StopProviderServer();providerVerified=false;status.Text=L.T("RepairProvider",settings.Language);
  // Isolate both the local links and the app-owned cache. Never clear the user's global Deno cache.
  string suffix=".repair-"+Guid.NewGuid().ToString("N");
  var backups=new List<string>();
  foreach(string old in new[]{Path.Combine(server,"node_modules"),ProviderCache(server)}){
   token.ThrowIfCancellationRequested();
   if(!Directory.Exists(old))continue;
   try{Directory.Move(old,old+suffix);backups.Add(old+suffix);Line("Provider backup: "+old+suffix);}
   catch(Exception ex){throw new IOException("Provider dependency repair: "+old+". "+ex.Message,ex);}
  }
  Line("Provider repair: fresh node_modules and isolated DENO_DIR: "+ProviderCache(server));
  bool ready=await PrepareProviderDependencies(bin,server,token);
  if(ready)foreach(string backup in backups)try{Directory.Delete(backup,true);}catch(Exception ex){Line("Provider backup retained: "+backup+". "+ex.Message);}
  return ready;
 }
 async Task EnsureProvider(HttpClient http,string bin,bool refresh,CancellationToken token){
  string provider=Path.Combine(root,"provider"),server=Path.Combine(provider,"server"),plugins=Path.Combine(bin,"yt-dlp-plugins"),wheel=Path.Combine(plugins,"bgutil-ytdlp-pot-provider.whl"),marker=Path.Combine(provider,"version.txt");
  bool complete=File.Exists(wheel)&&File.Exists(Path.Combine(server,"src","generate_once.ts"))&&Directory.Exists(Path.Combine(server,"node_modules"))&&File.Exists(marker);
  if(!refresh&&complete){if(await VerifyProvider(bin,server,token))return;}
  providerVerified=false;status.Text="Proveravam YouTube PO-token provider…";string json=await GetText(http,"https://pypi.org/pypi/bgutil-ytdlp-pot-provider/json",token);var js=new JavaScriptSerializer();js.MaxJsonLength=Int32.MaxValue;var data=js.Deserialize<Dictionary<string,object>>(json);var info=(Dictionary<string,object>)data["info"];string version=Convert.ToString(info["version"],CultureInfo.InvariantCulture);
  if(complete&&ReadMarker(marker)==version){if(await VerifyProvider(bin,server,token)){Line("bgutil: već aktuelan i proveren ("+version+").");return;}if(await RepairProviderDependencies(bin,server,token)){Line("bgutil: zavisnosti popravljene ("+version+").");return;}}
  var releases=(Dictionary<string,object>)data["releases"];object itemsObj;if(!releases.TryGetValue(version,out itemsObj))throw new Exception("Ne mogu da pronađem bgutil paket.");string wheelUrl=null,wheelHash=null;foreach(object item in (IEnumerable)itemsObj){var f=item as Dictionary<string,object>;if(f==null)continue;string file=GetDictString(f,"filename");if(file.EndsWith(".whl",StringComparison.OrdinalIgnoreCase)){wheelUrl=GetDictString(f,"url");object digObj;Dictionary<string,object> digs=f.TryGetValue("digests",out digObj)?digObj as Dictionary<string,object>:null;wheelHash=GetDictString(digs,"sha256");break;}}
  if(String.IsNullOrWhiteSpace(wheelUrl)||!Regex.IsMatch(wheelHash??"","^[a-fA-F0-9]{64}$"))throw new Exception("bgutil wheel ili SHA-256 nisu dostupni.");
  string stage=Path.Combine(root,".provider-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
  string previous=null;bool installed=false,switched=false;
  try{
   string w=Path.Combine(stage,"provider.whl");await DownloadFileAsync(http,wheelUrl,w,token);VerifySha(w,wheelHash,"bgutil plugin");
   string source=Path.Combine(stage,"source.zip");await DownloadFileAsync(http,"https://github.com/Brainicism/bgutil-ytdlp-pot-provider/archive/refs/tags/"+Uri.EscapeDataString(version)+".zip",source,token);
   string unpack=Path.Combine(stage,"unpack");ZipFile.ExtractToDirectory(source,unpack);
   string repo=Directory.GetDirectories(unpack).FirstOrDefault(d=>Directory.Exists(Path.Combine(d,"server")));
   if(repo==null)throw new Exception("Neočekivan sadržaj bgutil source paketa.");
   StopProviderServer();providerVerified=false;
   // Keep the prior installation intact; do not recursively delete its dependency tree.
   if(Directory.Exists(provider)){previous=Path.Combine(root,".provider-previous-"+Guid.NewGuid().ToString("N"));Directory.Move(provider,previous);Line("Previous provider retained: "+previous);}
   switched=true;
   Directory.CreateDirectory(provider);CopyDirectory(Path.Combine(repo,"server"),server);
   status.Text="Priprema bgutil zavisnosti preko Deno…";
   if(!await PrepareProviderDependencies(bin,server,token)&&!await RepairProviderDependencies(bin,server,token))throw new Exception("PO-token provider nije prošao proveru ni posle automatske popravke. Download je zaustavljen. Kopiraj ceo log za dijagnostiku.");
   File.WriteAllText(marker,version,Encoding.UTF8);
   // Replace the plugin only after the matching server has verified successfully.
   PromoteStage(w,wheel);installed=true;Line("bgutil "+version+": spremno i provereno.");
  }catch{
   providerVerified=false;StopProviderServer();
   if(switched)try{
    if(Directory.Exists(provider)){string failed=Path.Combine(root,".provider-failed-"+Guid.NewGuid().ToString("N"));Directory.Move(provider,failed);Line("Failed provider retained for diagnosis: "+failed);}
    if(previous!=null&&Directory.Exists(previous)){Directory.Move(previous,provider);previous=null;Line("Previous provider restored. Verification is required before use.");}
   }catch(Exception restoreError){Line("Provider restore failed: "+restoreError.ToString()+". Previous folder: "+previous);}
   throw;
  }finally{
   if(installed&&previous!=null)try{Directory.Delete(previous,true);}catch(Exception cleanup){Line("Previous provider backup retained: "+previous+". "+cleanup.Message);}
   try{Directory.Delete(stage,true);}catch{}
  }

 }
 static string ReadMarker(string path){try{return File.Exists(path)?File.ReadAllText(path).Trim():"";}catch{return "";}}
 static void CopyDirectory(string source,string dest){Directory.CreateDirectory(dest);foreach(string f in Directory.GetFiles(source))File.Copy(f,Path.Combine(dest,Path.GetFileName(f)),true);foreach(string d in Directory.GetDirectories(source))CopyDirectory(d,Path.Combine(dest,Path.GetFileName(d)));}
 static async Task<string> GetText(HttpClient http,string address,CancellationToken token){using(var r=await http.GetAsync(address,token)){r.EnsureSuccessStatusCode();return await r.Content.ReadAsStringAsync();}}
 async Task DownloadFileAsync(HttpClient http,string endpoint,string dest,CancellationToken token){using(var r=await http.GetAsync(endpoint,HttpCompletionOption.ResponseHeadersRead,token)){r.EnsureSuccessStatusCode();using(var input=await r.Content.ReadAsStreamAsync())using(var output=File.Create(dest)){byte[] buffer=new byte[81920];int n;long total=0;while((n=await input.ReadAsync(buffer,0,buffer.Length,token))>0){await output.WriteAsync(buffer,0,n,token);total+=n;if(r.Content.Headers.ContentLength.HasValue&&IsHandleCreated)BeginInvoke(new Action(()=>{progress.Style=ProgressBarStyle.Continuous;progress.Value=(int)Math.Min(100,total*100/r.Content.Headers.ContentLength.Value);}));}}}}
 static void VerifySha(string file,string expected,string name){string actual;using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))actual=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new Exception("Kontrolni zbir za "+name+" se ne poklapa.");}
 async Task InstallBinary(HttpClient http,string endpoint,string expected,string name,string bin,string[] files,bool zip,CancellationToken token){
  string stage=Path.Combine(root,".setup-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);try{status.Text="Preuzimam "+name+"…";string archive=Path.Combine(stage,"payload");await DownloadFileAsync(http,endpoint,archive,token);VerifySha(archive,expected,name);if(zip){using(var z=ZipFile.OpenRead(archive)){foreach(string file in files){var entries=z.Entries.Where(e=>e.Name.Equals(file,StringComparison.OrdinalIgnoreCase)).ToArray();if(entries.Length!=1)throw new Exception("Neočekivan sadržaj paketa: "+name);entries[0].ExtractToFile(Path.Combine(stage,file));}}}else File.Move(archive,Path.Combine(stage,files[0]));foreach(string file in files){token.ThrowIfCancellationRequested();int code=await Run(Path.Combine(stage,file),new[]{file=="ffmpeg.exe"||file=="ffprobe.exe"?"-version":"--version"},Line,token,null);if(code!=0)throw new Exception("Komponenta ne može da se pokrene: "+file);}foreach(string file in files){string dest=Path.Combine(bin,file);if(File.Exists(dest)){try{File.Replace(Path.Combine(stage,file),dest,null);}catch{File.Delete(dest);File.Move(Path.Combine(stage,file),dest);}}else File.Move(Path.Combine(stage,file),dest);}Line(name+": spremno (SHA-256 proveren).");}finally{try{Directory.Delete(stage,true);}catch{}}
 }

 bool HasFullRuntime(){string bin=Path.Combine(root,"bin"),provider=Path.Combine(root,"provider");return File.Exists(Path.Combine(bin,"yt-dlp.exe"))&&File.Exists(Path.Combine(bin,"deno.exe"))&&File.Exists(Path.Combine(bin,"ffmpeg.exe"))&&File.Exists(Path.Combine(bin,"ffprobe.exe"))&&File.Exists(Path.Combine(provider,"server","src","generate_once.ts"))&&File.Exists(Path.Combine(bin,"yt-dlp-plugins","bgutil-ytdlp-pot-provider.whl"));}
 async Task MaybeAutoUpdate(){
  if(!settings.AutoUpdate||!HasFullRuntime())return;DateTime last;bool due=!DateTime.TryParse(settings.LastUpdateCheckUtc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out last)||DateTime.UtcNow-last.ToUniversalTime()>TimeSpan.FromDays(1);if(!due)return;
  await Task.Delay(2200);if(busy)return;await Work(true);
 }


 async Task ManualAppUpdateCheck(){
  if(busy)return;
  string source=UpdateService.GetManifestUrl(root);
  if(String.IsNullOrWhiteSpace(source)){MessageBox.Show(this,L.T("UpdateChannelMissing",settings.Language),"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
  checkUpdateButton.Enabled=false;status.Text=L.T("CheckingNewVersion",settings.Language);
  try{
   var m=await UpdateService.CheckAsync(root,CancellationToken.None);
   settings.LastAppUpdateCheckUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);SaveSettingsQuiet();
   if(m==null){status.Text=L.T("ManifestUnavailable",settings.Language);MessageBox.Show(this,L.T("ManifestUnavailable",settings.Language),"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
   if(!UpdateService.IsNewer(m.version,Core.Version)){string latest=L.T("LatestVersion",settings.Language)+" ("+Core.Version+").";status.Text=latest;MessageBox.Show(this,latest,"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   string prompt;if(settings.Language=="sr")prompt="Nova verzija Ocular Orifice "+m.version+" je dostupna.\nTrenutna verzija: "+Core.Version;else if(settings.Language=="es")prompt="Hay una nueva versión de Ocular Orifice "+m.version+" disponible.\nVersión actual: "+Core.Version;else if(settings.Language=="fr")prompt="Une nouvelle version d’Ocular Orifice "+m.version+" est disponible.\nVersion actuelle : "+Core.Version;else prompt="A new Ocular Orifice version "+m.version+" is available.\nCurrent version: "+Core.Version;
   if(!String.IsNullOrWhiteSpace(m.notes))prompt+="\n\n"+m.notes;
   prompt+=settings.Language=="sr"?"\n\nPreuzeti i instalirati sada?":settings.Language=="es"?"\n\n¿Descargar e instalar ahora?":settings.Language=="fr"?"\n\nTélécharger et installer maintenant ?":"\n\nDownload and install now?";
   status.Text=String.Format(L.T("NewVersionAvailable",settings.Language),m.version);
   if(MessageBox.Show(this,prompt,"Ocular Orifice update",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
   status.Text=L.T("DownloadVerifyInstaller",settings.Language);
   string setup=await UpdateService.DownloadAndVerifyAsync(m,CancellationToken.None);
   status.Text=L.T("VerifiedLaunching",settings.Language);
   UpdateService.LaunchInstaller(setup);
  }catch(Exception ex){status.Text=L.T("UpdateCheckFailed",settings.Language);Line("Manual app update check: "+ex.Message);MessageBox.Show(this,ex.Message,"Ocular Orifice update",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  finally{if(!IsDisposed)checkUpdateButton.Enabled=true;}
 }

 async Task MaybeAutoAppUpdate(){
  if(!settings.AutoAppUpdate)return;
  string source=UpdateService.GetManifestUrl(root);if(String.IsNullOrWhiteSpace(source))return;
  DateTime last;bool due=!DateTime.TryParse(settings.LastAppUpdateCheckUtc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out last)||DateTime.UtcNow-last.ToUniversalTime()>TimeSpan.FromHours(24);if(!due)return;
  try{await Task.Delay(3000);if(busy)return;var m=await UpdateService.CheckAsync(root,CancellationToken.None);settings.LastAppUpdateCheckUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);SaveSettingsQuiet();if(m!=null&&UpdateService.IsNewer(m.version,Core.Version)){string prompt;if(settings.Language=="sr")prompt="Nova verzija Ocular Orifice "+m.version+" je dostupna.\n\n"+(m.notes??"")+"\n\nDa li želiš da je preuzmeš sada?";else if(settings.Language=="es")prompt="Hay una nueva versión de Ocular Orifice "+m.version+" disponible.\n\n"+(m.notes??"")+"\n\n¿Descargarla ahora?";else if(settings.Language=="fr")prompt="Une nouvelle version d’Ocular Orifice "+m.version+" est disponible.\n\n"+(m.notes??"")+"\n\nLa télécharger maintenant ?";else prompt="A new Ocular Orifice version "+m.version+" is available.\n\n"+(m.notes??"")+"\n\nDownload it now?";var r=MessageBox.Show(this,prompt,"Ocular Orifice update",MessageBoxButtons.YesNo,MessageBoxIcon.Information);if(r==DialogResult.Yes){status.Text=L.T("DownloadVerifyInstaller",settings.Language);string setup=await UpdateService.DownloadAndVerifyAsync(m,CancellationToken.None);UpdateService.LaunchInstaller(setup);status.Text=L.T("InstallerLaunched",settings.Language);}}}
  catch(Exception ex){Line("App update check: "+ex.Message);}
 }

 void ReceiveUrl(string incoming){if(!Core.ValidUrl(incoming))return;if(InvokeRequired){BeginInvoke(new Action<string>(ReceiveUrl),incoming);return;}WindowState=FormWindowState.Normal;Show();Activate();BringToFront();url.Text=incoming;url.SelectionStart=url.TextLength;if(!settings.AutoPreview)BeginPreview();}
 void StartPipeServer(){if(String.IsNullOrWhiteSpace(pipeName))return;pipeCancellation=new CancellationTokenSource();CancellationToken t=pipeCancellation.Token;Task.Run(()=>{while(!t.IsCancellationRequested){try{using(var server=new NamedPipeServerStream(pipeName,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.None)){server.WaitForConnection();using(var r=new StreamReader(server,Encoding.UTF8)){string s=r.ReadLine();if(!String.IsNullOrWhiteSpace(s))ReceiveUrl(s);}}}catch{if(t.IsCancellationRequested)break;Thread.Sleep(100);}}});}
}
}
