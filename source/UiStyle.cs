using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OcularOrifice {
static class UiStyle {
 public static readonly Color AccentRed=Color.FromArgb(190,30,38);
 public static readonly Color LightBorder=Color.FromArgb(214,218,228);
 public static readonly Color DarkBorder=Color.FromArgb(74,78,88);

 public static GraphicsPath CreateRoundRect(Rectangle rect,int radius) {
  int d=Math.Max(2,Math.Min(radius*2,Math.Min(rect.Width,rect.Height)));
  var path=new GraphicsPath();
  path.AddArc(rect.X,rect.Y,d,d,180,90);
  path.AddArc(rect.Right-d,rect.Y,d,d,270,90);
  path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
  path.AddArc(rect.X,rect.Bottom-d,d,d,90,90);
  path.CloseFigure();
  return path;
 }

 public static Color Shift(Color c,int delta) {
  int r=Math.Max(0,Math.Min(255,c.R+delta));
  int g=Math.Max(0,Math.Min(255,c.G+delta));
  int b=Math.Max(0,Math.Min(255,c.B+delta));
  return Color.FromArgb(c.A,r,g,b);
 }

 public static void ConfigureTextButton(Button button,int minWidth,int height,int horizontalPadding) {
  if(button==null)return;
  button.AutoSize=true;
  button.AutoSizeMode=AutoSizeMode.GrowAndShrink;
  button.MinimumSize=new Size(minWidth,height);
  button.Padding=new Padding(horizontalPadding,0,horizontalPadding,0);
 }

 public static void RoundButton(Button button,int radius) {
  if(button==null)return;
  var rounded=button as RoundedButton;
  if(rounded!=null){rounded.CornerRadius=radius;rounded.Invalidate();return;}
  button.FlatStyle=FlatStyle.Flat;
  ApplyRoundedRegion(button,radius);
  button.Resize+=(s,e)=>ApplyRoundedRegion(button,radius);
 }
 public static void RoundButtons(Control root,int radius) {
  if(root==null)return;
  foreach(Control c in root.Controls){
   var b=c as Button;
   if(b!=null)RoundButton(b,radius);
   if(c.HasChildren)RoundButtons(c,radius);
  }
 }
 static void ApplyRoundedRegion(Control c,int radius) {
  if(c.Width<=1||c.Height<=1)return;
  using(var path=CreateRoundRect(new Rectangle(0,0,c.Width-1,c.Height-1),radius)){
   var old=c.Region;
   c.Region=new Region(path);
   if(old!=null)old.Dispose();
  }
 }
}

class RoundedButton : Button {
 public int CornerRadius {get;set;}
 public Color BorderColor {get;set;}
 public bool SolidAccent {get;set;}
 public bool Selected {get;set;}
 bool hover,pressed;
 public RoundedButton() {
  CornerRadius=10;
  BorderColor=UiStyle.LightBorder;
  FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; UseVisualStyleBackColor=false;
  SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Color.White; ForeColor=Color.FromArgb(25,29,38);
 }
 public override Size GetPreferredSize(Size proposedSize) {
  if(String.IsNullOrEmpty(Text))return base.GetPreferredSize(proposedSize);
  Size measured=TextRenderer.MeasureText(Text,Font,new Size(Int32.MaxValue,Int32.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
  int width=Math.Max(MinimumSize.Width,measured.Width+Padding.Horizontal+22);
  int height=Math.Max(MinimumSize.Height,measured.Height+Padding.Vertical+12);
  return new Size(width,height);
 }
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);} 
 protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);} 
 protected override void OnMouseDown(MouseEventArgs mevent){pressed=true;Invalidate();base.OnMouseDown(mevent);} 
 protected override void OnMouseUp(MouseEventArgs mevent){pressed=false;Invalidate();base.OnMouseUp(mevent);} 
 protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);} 
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
  e.Graphics.Clear(Parent!=null?Parent.BackColor:SystemColors.Control);
  var rect=new Rectangle(0,0,Width-1,Height-1);
  Color fill=BackColor; Color border=BorderColor; Color text=ForeColor;
  if(!Enabled){fill=UiStyle.Shift(fill,10); border=UiStyle.Shift(border,10); text=BackColor.GetBrightness()<0.5f?Color.FromArgb(160,166,178):Color.FromArgb(100,106,118);} 
  else if(pressed){fill=UiStyle.Shift(fill,-18);} else if(hover){fill=UiStyle.Shift(fill,12);} 
  if(Selected){fill=SolidAccent?UiStyle.AccentRed:UiStyle.Shift(UiStyle.AccentRed,60); border=UiStyle.AccentRed; text=SolidAccent?Color.White:UiStyle.AccentRed;}
  using(var path=UiStyle.CreateRoundRect(rect,CornerRadius)){
   using(var b=new SolidBrush(fill))e.Graphics.FillPath(b,path);
   using(var p=new Pen(border,1f))e.Graphics.DrawPath(p,path);
  }
  Rectangle textRect=Rectangle.Inflate(rect,-8,-2);
  var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
  TextRenderer.DrawText(e.Graphics,Text,Font,textRect,text,flags);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(rect,-4,-4),text,fill);
 }
}

class DownloadButton : RoundedButton {
 public DownloadButton() {
  Text="";
  AccessibleName="Check for updates";
  CornerRadius=10;
 }
 protected override void OnPaint(PaintEventArgs e) {
  base.OnPaint(e);
  e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  Color icon=Enabled?ForeColor:Color.FromArgb(140,ForeColor);
  float cx=Width/2f;
  float top=Math.Max(7f,Height*0.20f);
  float shaftBottom=Height*0.58f;
  float trayY=Height*0.76f;
  float half=7.2f;
  using(var pen=new Pen(icon,2.1f)) {
   pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   e.Graphics.DrawLine(pen,cx,top,cx,shaftBottom);
   e.Graphics.DrawLine(pen,cx,shaftBottom,cx-5.2f,shaftBottom-5.2f);
   e.Graphics.DrawLine(pen,cx,shaftBottom,cx+5.2f,shaftBottom-5.2f);
   e.Graphics.DrawLine(pen,cx-half,trayY,cx+half,trayY);
  }
 }
}

class RefreshButton : RoundedButton {
 public RefreshButton(){Text="";AccessibleName="Check for updates";}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  float x=Width/2f,y=Height/2f,r=Math.Min(Width,Height)*0.23f;
  using(var pen=new Pen(Enabled?ForeColor:Color.Gray,2f)){
   pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
   e.Graphics.DrawArc(pen,x-r,y-r,r*2,r*2,45,285);
   e.Graphics.DrawLines(pen,new[]{new PointF(x+r-5,y-r),new PointF(x+r,y-r+3),new PointF(x+r+1,y-r-3)});
  }
 }
}

}
