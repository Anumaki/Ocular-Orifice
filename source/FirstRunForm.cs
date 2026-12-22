using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OcularOrifice {
class FirstRunForm : Form {
 readonly string root;
 string language;
 readonly Label intro=new Label(),title=new Label(),body=new Label(),feedback=new Label(),caption=new Label(),pinHelp=new Label();
 readonly PictureBox picture=new PictureBox();
 readonly Button previous=new RoundedButton(),next=new RoundedButton{SolidAccent=true},close=new RoundedButton(),imageButton=new RoundedButton(),textButton=new RoundedButton();
 readonly FlowLayoutPanel folderActions=new FlowLayoutPanel(),browserActions=new FlowLayoutPanel();
 readonly List<Button> translatedButtons=new List<Button>();
 readonly string[] screenshots={"0002.png","0003.png","0003.png","0004.png",null};
 readonly Panel scroll=new Panel();
 int step;
 string ImagePath {get{return screenshots[step]==null?null:Path.Combine(root,"help","browser-extension",screenshots[step]);}}
 string T(string key){return L.T(key,language);}
 public FirstRunForm(string appRoot,bool dark,string lang){
  root=appRoot;language=L.Normalize(lang)=="sr"?"sr":"en";Font=new Font("Segoe UI",10);
  AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(940,760);MinimumSize=new Size(600,460);
  StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MinimizeBox=false;
  scroll.Dock=DockStyle.Fill;scroll.AutoScroll=true;Controls.Add(scroll);
  var layout=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(20),ColumnCount=1,RowCount=11};
  layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<11;i++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));scroll.Controls.Add(layout);
  var languages=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=150,Anchor=AnchorStyles.Right,Margin=new Padding(0,0,0,10),AccessibleName="Guide language / Jezik uputstva"};
  languages.Items.AddRange(new object[]{"English","Srpski"});languages.SelectedIndex=language=="sr"?1:0;layout.Controls.Add(languages,0,0);
  foreach(Label label in new[]{intro,title,body,feedback,caption,pinHelp}){label.AutoSize=true;label.Dock=DockStyle.Top;label.Margin=new Padding(0,0,0,10);}
  layout.Controls.Add(intro,0,1);title.Font=new Font("Segoe UI",17,FontStyle.Bold);layout.Controls.Add(title,0,2);layout.Controls.Add(body,0,3);
  ConfigureFlow(folderActions);ConfigureFlow(browserActions);
  AddAction(folderActions,"OpenExtensionFolder",()=>OpenFile(Path.Combine(root,"browser-extension")));
  AddAction(folderActions,"GuideCopy",()=>{try{Clipboard.SetText(Path.Combine(root,"browser-extension"));feedback.Text=T("GuideCopied");}catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}});
  foreach(string browser in new[]{"Chrome","Edge","Brave"}){
   string selected=browser;var b=new RoundedButton{Text=browser+" Extensions",Margin=new Padding(0,0,8,8)};UiStyle.ConfigureTextButton(b,160,38,12);
   b.Click+=(s,e)=>OpenBrowser(selected);browserActions.Controls.Add(b);
  }
  var actions=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,RowCount=2,Margin=new Padding(0)};
  actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  actions.Controls.Add(folderActions,0,0);actions.Controls.Add(browserActions,0,1);layout.Controls.Add(actions,0,4);
  picture.SizeMode=PictureBoxSizeMode.Zoom;picture.Dock=DockStyle.Top;picture.Height=300;picture.Margin=new Padding(0,4,0,8);picture.TabStop=false;layout.Controls.Add(picture,0,5);
  pinHelp.Font=new Font("Segoe UI",13);pinHelp.Padding=new Padding(18);pinHelp.Margin=new Padding(0,4,0,12);layout.Controls.Add(pinHelp,0,6);
  caption.Font=new Font("Segoe UI",9);layout.Controls.Add(caption,0,7);
  var help=new FlowLayoutPanel();ConfigureFlow(help);
  ConfigureTranslated(imageButton,"GuideImage",()=>OpenFile(ImagePath));help.Controls.Add(imageButton);
  ConfigureTranslated(textButton,"GuideText",()=>OpenFile(Path.Combine(root,"help","browser-extension","GUIDE-"+language+".txt")));help.Controls.Add(textButton);layout.Controls.Add(help,0,8);
  layout.Controls.Add(feedback,0,9);
  var navigation=new FlowLayoutPanel();ConfigureFlow(navigation);navigation.FlowDirection=FlowDirection.RightToLeft;navigation.Margin=new Padding(0,8,0,0);
  foreach(Button b in new[]{next,previous,close}){UiStyle.ConfigureTextButton(b,120,38,14);b.Margin=new Padding(6,0,0,6);navigation.Controls.Add(b);}
  layout.Controls.Add(navigation,0,10);AcceptButton=next;CancelButton=close;close.DialogResult=DialogResult.Cancel;
  previous.Click+=(s,e)=>{if(step>0){step--;ShowStep();}};next.Click+=(s,e)=>{if(step==4)Close();else{step++;ShowStep();}};close.Click+=(s,e)=>Close();
  languages.SelectedIndexChanged+=(s,e)=>{language=languages.SelectedIndex==1?"sr":"en";ApplyLanguage();};
  layout.SizeChanged+=(s,e)=>{int width=Math.Max(200,layout.ClientSize.Width-layout.Padding.Horizontal-6);foreach(Label label in new[]{intro,title,body,feedback,caption,pinHelp})label.MaximumSize=new Size(width,0);};
  Shown+=(s,e)=>{Rectangle area=Screen.FromControl(this).WorkingArea;Size=new Size(Math.Min(Width,area.Width-24),Math.Min(Height,area.Height-24));Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);};
  try{using(Stream icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("AppIcon")){if(icon!=null)Icon=new Icon(icon);}}catch{}
  Color bg=dark?Color.FromArgb(24,26,32):Color.FromArgb(246,248,252),surface=dark?Color.FromArgb(37,40,49):Color.White,fg=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);
  Action<Control> paint=null;paint=c=>{c.BackColor=c is Button?surface:bg;c.ForeColor=fg;var rounded=c as RoundedButton;if(rounded!=null)rounded.BorderColor=dark?UiStyle.DarkBorder:UiStyle.LightBorder;foreach(Control child in c.Controls)paint(child);};paint(this);pinHelp.BackColor=surface;
  next.BackColor=UiStyle.AccentRed;next.ForeColor=Color.White;UiStyle.RoundButtons(this,10);ApplyLanguage();
 }
 static void ConfigureFlow(FlowLayoutPanel panel){panel.Dock=DockStyle.Top;panel.AutoSize=true;panel.WrapContents=true;panel.Margin=new Padding(0);}
 void ConfigureTranslated(Button b,string key,Action action){b.Tag=key;b.Margin=new Padding(0,0,8,8);UiStyle.ConfigureTextButton(b,160,38,12);b.Click+=(s,e)=>action();translatedButtons.Add(b);}
 void AddAction(FlowLayoutPanel panel,string key,Action action){var b=new RoundedButton();ConfigureTranslated(b,key,action);panel.Controls.Add(b);}
 void ApplyLanguage(){Text=T("ExtensionGuide");intro.Text=T("GuideOptional");previous.Text=T("GuidePrevious");close.Text=T("Close");foreach(Button b in translatedButtons)b.Text=T((string)b.Tag);ShowStep();}
 void ShowStep(){
  title.Text=T("Guide"+(step+1));body.Text=T("GuideBody"+(step+1));feedback.Text="";previous.Enabled=step>0;next.Text=T(step==4?"GuideDone":"GuideNext");
  folderActions.Visible=step==0||step==3;browserActions.Visible=step==1;
  Image old=picture.Image;picture.Image=null;if(old!=null)old.Dispose();
  bool hasImage=ImagePath!=null;picture.Visible=hasImage;imageButton.Visible=hasImage;pinHelp.Visible=!hasImage;pinHelp.Text=T("GuidePinSteps");caption.Text=T("GuideCaption"+(step+1));
  if(hasImage){try{using(Image source=Image.FromFile(ImagePath))picture.Image=new Bitmap(source);}catch{feedback.Text=T("GuideMissing");}}
  scroll.AutoScrollPosition=Point.Empty;
 }
 void OpenFile(string path){try{if(String.IsNullOrEmpty(path)||(!File.Exists(path)&&!Directory.Exists(path))){MessageBox.Show(this,T("GuideMissing"),Text);return;}using(var process=Process.Start(new ProcessStartInfo(path){UseShellExecute=true})){} }catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}}
 void OpenBrowser(string browser){
  string uri=BrowserExtensionLauncher.Address(browser);
  try{BrowserExtensionLauncher.Open(browser);feedback.Text=String.Format(T("GuideBrowserSent"),browser,uri);}
  catch(Exception ex){MessageBox.Show(this,String.Format(T("GuideBrowserFailed"),browser,uri)+"\n\n"+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}
 }
 protected override void Dispose(bool disposing){if(disposing&&picture.Image!=null){picture.Image.Dispose();picture.Image=null;}base.Dispose(disposing);}
}

// Launch the selected executable directly so Windows protocol associations cannot
// discard the internal URL or send it to the default browser.
static class BrowserExtensionLauncher {
 internal static string Address(string browser){switch(browser){case "Chrome":return "chrome://extensions/";case "Edge":return "edge://extensions/";case "Brave":return "brave://extensions/";default:throw new ArgumentException("Unknown browser");}}
 internal static string ExecutableName(string browser){switch(browser){case "Chrome":return "chrome.exe";case "Edge":return "msedge.exe";case "Brave":return "brave.exe";default:throw new ArgumentException("Unknown browser");}}
 internal static ProcessStartInfo CreateStartInfo(string browser,string executable){return new ProcessStartInfo(executable,"--new-window "+Core.Quote(Address(browser))){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(executable)};}
 internal static void Open(string browser){string executable=FindExecutable(browser);if(executable==null)throw new FileNotFoundException(ExecutableName(browser));using(var process=Process.Start(CreateStartInfo(browser,executable))){} }
 internal static string FindExecutable(string browser){
  string name=ExecutableName(browser);
  foreach(RegistryHive hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})foreach(RegistryView view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
   try{using(var baseKey=RegistryKey.OpenBaseKey(hive,view))using(var key=baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+name)){
    string value=key==null?null:key.GetValue(null) as string;
    if(!String.IsNullOrWhiteSpace(value)){string path=Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));if(File.Exists(path)&&String.Equals(Path.GetFileName(path),name,StringComparison.OrdinalIgnoreCase))return path;}
   }}catch{}
  }
  string relative=browser=="Chrome"?@"Google\Chrome\Application\chrome.exe":browser=="Edge"?@"Microsoft\Edge\Application\msedge.exe":@"BraveSoftware\Brave-Browser\Application\brave.exe";
  foreach(string folder in new[]{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}){
   if(String.IsNullOrWhiteSpace(folder))continue;string candidate=Path.Combine(folder,relative);if(File.Exists(candidate))return candidate;
  }
  return null;
 }
}
}
