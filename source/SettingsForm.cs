using System;
using System.Drawing;
using System.Windows.Forms;

namespace OcularOrifice {
class SettingsForm : Form {
 readonly AppSettings working;
 readonly TextBox folder=new TextBox();
 readonly ComboBox theme=new ComboBox();
 readonly CheckBox remember=new CheckBox(),subs=new CheckBox(),description=new CheckBox(),autoPreview=new CheckBox(),autoUpdate=new CheckBox(),autoAppUpdate=new CheckBox();
 readonly NumericUpDown filenameLength=new NumericUpDown();
 readonly Button browse=new RoundedButton(),save=new RoundedButton{SolidAccent=true},cancel=new RoundedButton();
 public AppSettings ResultSettings { get { return working; } }

 public SettingsForm(AppSettings current) {
  working=current.Clone();string lang=L.Normalize(working.Language);
  Text=L.T("Settings",lang);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(780,600);MinimumSize=MaximumSize=Size;StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;Font=new Font("Segoe UI",10);

  var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=7};
  root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(root);

  var title=new Label{Text=L.T("Settings",lang),Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true,Margin=new Padding(0,0,0,16)};root.Controls.Add(title,0,0);
  var folderGrid=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=3,RowCount=2,Height=72,Margin=new Padding(0,0,0,8)};
  folderGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));folderGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));folderGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  folderGrid.Controls.Add(MakeLabel(L.T("DefaultFolder",lang)),0,0);folderGrid.SetColumnSpan(folderGrid.GetControlFromPosition(0,0),3);
  folder.Dock=DockStyle.Fill;folder.Text=working.DownloadFolder;folder.Margin=new Padding(0,2,10,0);folderGrid.Controls.Add(folder,0,1);folderGrid.SetColumnSpan(folder,2);
  browse.Text=L.T("ChooseFolder",lang);UiStyle.ConfigureTextButton(browse,120,36,14);browse.Dock=DockStyle.Fill;browse.Height=36;folderGrid.Controls.Add(browse,2,1);root.Controls.Add(folderGrid,0,1);

  var topGrid=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=4,RowCount=2,Height=88,Margin=new Padding(0,0,0,10)};
  topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,16));topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));
  topGrid.Controls.Add(MakeLabel(L.T("Theme",lang)),0,0);topGrid.Controls.Add(MakeLabel(L.T("FilenameLength",lang)),2,0);
  theme.DropDownStyle=ComboBoxStyle.DropDownList;theme.Items.AddRange(new object[]{L.T("LightTheme",lang),L.T("DarkTheme",lang)});theme.SelectedIndex=working.Theme=="dark"?1:0;theme.Dock=DockStyle.Fill;topGrid.Controls.Add(theme,0,1);
  filenameLength.Minimum=48;filenameLength.Maximum=180;filenameLength.Value=working.FilenameLength;filenameLength.Width=100;filenameLength.Dock=DockStyle.Left;topGrid.Controls.Add(filenameLength,2,1);root.Controls.Add(topGrid,0,2);

  var card=new Panel{Dock=DockStyle.Fill,Padding=new Padding(14),BorderStyle=BorderStyle.FixedSingle,Tag="card",Margin=new Padding(0,0,0,10)};
  var checks=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,AutoScroll=true};
  for(int i=0;i<6;i++)checks.RowStyles.Add(new RowStyle(SizeType.AutoSize));
  remember.Text=L.T("RememberMode",lang);remember.AutoSize=true;remember.Checked=working.RememberMode;
  subs.Text=L.T("AutoSubs",lang);subs.AutoSize=true;subs.Checked=working.Subtitles;
  description.Text=L.T("SaveDescription",lang);description.AutoSize=true;description.Checked=working.Description;
  autoPreview.Text=L.T("AutoPreview",lang);autoPreview.AutoSize=true;autoPreview.Checked=working.AutoPreview;
  autoUpdate.Text=L.T("AutoComponentUpdate",lang);autoUpdate.AutoSize=true;autoUpdate.Checked=working.AutoUpdate;
  autoAppUpdate.Text=L.T("AutoAppUpdate",lang);autoAppUpdate.AutoSize=true;autoAppUpdate.Checked=working.AutoAppUpdate;
  foreach(var c in new Control[]{remember,subs,description,autoPreview,autoUpdate,autoAppUpdate}){c.Margin=new Padding(0,0,0,10);checks.Controls.Add(c);}card.Controls.Add(checks);root.Controls.Add(card,0,4);

  var note=new Label{Text=L.T("SettingsNote",lang),AutoSize=true,MaximumSize=new Size(650,0),ForeColor=Color.DimGray,Margin=new Padding(0,0,0,12)};root.Controls.Add(note,0,5);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,AutoSize=true,Margin=new Padding(0)};
  save.Text=L.T("Save",lang);UiStyle.ConfigureTextButton(save,120,38,14);save.Height=38;cancel.Text=L.T("Cancel",lang);UiStyle.ConfigureTextButton(cancel,120,38,14);cancel.Height=38;buttons.Controls.Add(save);buttons.Controls.Add(cancel);root.Controls.Add(buttons,0,6);

  browse.Click+=(s,e)=>{try{string selected=FolderPicker.Choose(Handle,folder.Text,lang);if(selected!=null)folder.Text=selected;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Ocular Orifice");}};
  cancel.Click+=(s,e)=>{DialogResult=DialogResult.Cancel;Close();};
  save.Click+=(s,e)=>{if(String.IsNullOrWhiteSpace(folder.Text)){MessageBox.Show(this,L.T("ChooseDefaultFolder",lang));return;}working.DownloadFolder=folder.Text.Trim();working.Theme=theme.SelectedIndex==1?"dark":"white";working.RememberMode=remember.Checked;working.FilenameLength=(int)filenameLength.Value;working.Subtitles=subs.Checked;working.Description=description.Checked;working.AutoPreview=autoPreview.Checked;working.AutoUpdate=autoUpdate.Checked;working.AutoAppUpdate=autoAppUpdate.Checked;DialogResult=DialogResult.OK;Close();};
  ApplyTheme(working.Theme=="dark");UiStyle.RoundButtons(this,12);
 }
 static Label MakeLabel(string text){return new Label{Text=text,AutoSize=true,Margin=new Padding(0,0,0,6)};}
 void ApplyTheme(bool dark){Color bg=dark?Color.FromArgb(24,26,32):Color.FromArgb(246,248,252);Color surface=dark?Color.FromArgb(37,40,49):Color.White;Color fg=dark?Color.FromArgb(236,238,244):Color.FromArgb(25,29,38);Color border=dark?UiStyle.DarkBorder:UiStyle.LightBorder;Action<Control> paint=null;paint=c=>{bool card=c.Tag!=null&&Convert.ToString(c.Tag)=="card";if(c is TextBox||c is ComboBox||c is NumericUpDown)c.BackColor=surface;else if(!(c is Button))c.BackColor=card?surface:bg;c.ForeColor=fg;if(c is Button){var b=(Button)c;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=border;if(b is RoundedButton)((RoundedButton)b).BorderColor=border;}foreach(Control child in c.Controls)paint(child);};paint(this);save.BackColor=UiStyle.AccentRed;save.ForeColor=Color.White;if(save is RoundedButton)((RoundedButton)save).BorderColor=UiStyle.AccentRed;cancel.BackColor=surface;cancel.ForeColor=fg;browse.BackColor=surface;browse.ForeColor=fg;}
}
}
