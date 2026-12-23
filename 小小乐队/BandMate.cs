using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Band {
 // Inherit the Window interaction pipeline without starting another tray, input or render loop.
 sealed class BandMate : Band {
  public BandMate(Band parent,int seat) : base(false,parent,seat) {}
 }
 readonly Band owner;
 Band Leader { get { return owner ?? this; } }
 readonly double phase;
 bool IsMenuOpen { get { return chooser!=null || trayMenu!=null; } }
 int ensembleCount=1, ensembleNoteCursor;
 readonly List<BandMate> mates=new List<BandMate>();
 Band Member(int i) { return i==0 ? this : mates[i-1]; }
 Band OnStage(int role) {
  if(id==role) return this;
  foreach(Band m in mates) if(m.id==role) return m;
  return null;
 }
 bool AnyMateActive(double now) {
  foreach(Band m in mates)
   if(m.armed || m.dragging || m.fileHover || m.eatActive || m.moving || m.cursorNear ||
      m.activeNotes>0 || m.Blinking(now) || now-m.lastActiveTime<1.35 ||
      Math.Abs(m.peekProgress-m.PeekTarget)>.005) return true;
  return false;
 }
 static int NormalizeCount(int n) { return n==2 || n==3 || n==6 ? n : 1; }
 static int ReadCount(string[] lines) {
  int n;
  return lines.Length>=8 && int.TryParse(lines[7],out n) ? NormalizeCount(n) : 1;
 }
 void CloseMates(int keep=0) {
  while(mates.Count>keep) {
   Band m=mates[mates.Count-1];
   mates.RemoveAt(mates.Count-1);
   m.EndDragLift(false);
   m.Close();
  }
 }
 void SetEnsemble(int count,bool save=true) {
  if(wide) return;
  ensembleCount=NormalizeCount(count);
  ensembleNoteCursor=0;
  CloseMates(ensembleCount-1);
  RenderOptions.SetBitmapScalingMode(art,ensembleCount>1?BitmapScalingMode.LowQuality:BitmapScalingMode.HighQuality);
  if(ensembleCount>1) {
   while(mates.Count<ensembleCount-1) mates.Add(new BandMate(this,mates.Count+1));
   int start=ensembleCount==6 ? 0 : Array.IndexOf(order,id);
   for(int i=0;i<ensembleCount;i++) Member(i).LoadPet(order[(start+i)%6]);
   for(int i=0;i<ensembleCount;i++) {
    int r=Member(i).id;
    if(r!=0 && r!=2) { SingerLayer(r,false); SingerLayer(r,true); }
   }
   ArrangeEnsemble();
   if(IsLoaded) foreach(Band m in mates) if(!m.IsVisible) m.Show();
  }
  if(save) Save();
  if(trayMenu!=null) RefreshTrayMenu();
 }
 bool arranging;
 void ArrangeEnsemble() {
  Rect work=DockWork();
  int fit=(int)(work.Width/(DockWidth(DockMode.Taskbar)/side+.86*(ensembleCount-1)));
  if(side>fit) {
   arranging=true;
   try { ResizePet(fit); } finally { arranging=false; }
  }
  double half=DockWidth(DockMode.Taskbar)/2;
  double slotStep=Math.Min(side*.86,(work.Width-side*1.15)/Math.Max(1,ensembleCount-1));
  slotStep=Math.Min(slotStep,(work.Width-2*half)/(ensembleCount-1));
  for(int i=0;i<ensembleCount;i++) {
   Band b=Member(i);
   b.EndDragLift(false);
   b.dockMode=DockMode.Taskbar;
   if(b.side!=side) b.ResizePet(side);
   b.Left=work.Right-half-slotStep*(ensembleCount-1-i)-b.Width/2;
   b.Top=work.Bottom-b.SeatY;
   b.UpdateDockVisual(0);
   b.lastActiveTime=clock.Elapsed.TotalSeconds;
  }
 }
 void Cheer() {
  if(frozen) return;
  Touch(new Point(Canvas.GetLeft(art)+art.Width*.5,Canvas.GetTop(art)+art.Height*.7),true);
  altitude=16; bounceScale=2;
 }
 void EnsembleFlourish() {
  for(int i=0;i<ensembleCount;i++) Member(i).Cheer();
 }
 void EnsembleDoubleClick() {
  if(ensembleCount==1) Switch(NextRole(id));
  else if(ensembleCount==6) EnsembleFlourish();
  else { LoadPet(NextRole(id)); SetEnsemble(ensembleCount); }
 }
 Border GroupStrip(bool compact) {
  var row=TrayRow(0);
  string[] labels=compact ? new[]{"单人","2人","3人","全员6人"} : new[]{"单人","2人合奏","3人合奏","全员6人"};
  for(int i=0;i<4;i++) {
   int n=i==3?6:i+1;
   bool active=ensembleCount==n;
   row.Children.Add(TrayButton(labels[i],compact?68.5:85.5,28,delegate {
    SetEnsemble(n);
    if(chooser!=null) RefreshBoard(false);
   },active?"#E4D6FF":"#00FFFFFF",active?"#7644BF":"#44354F"));
  }
  return new Border { Background=Ink("#F6F0FC"), CornerRadius=new CornerRadius(11), Child=row, Margin=new Thickness(0,5,0,0) };
 }
 void CheckEnsemble() {
  SetEnsemble(6);
  Rect work=DockWork();
  double lastX=work.Left,half=DockWidth(DockMode.Taskbar)/2;
  if(mates.Count!=5) throw new Exception("Seats");
  for(int i=0;i<6;i++) {
   Band b=Member(i);
   double cx=b.Left+b.Width/2;
   if(b.id!=order[i] || cx<=lastX || cx<work.Left+half-.001 || cx>work.Right-half+.001 ||
      Math.Abs(b.Top+b.SeatY-work.Bottom)>.001) throw new Exception("Seat "+i);
   lastX=cx;
  }
  string[] lines=File.ReadAllLines(prefs);
  if(lines.Length!=8 || ReadCount(lines)!=6) throw new Exception("Group save");
  Array.Resize(ref lines,7);
  File.WriteAllLines(prefs,lines);
  if(ReadCount(File.ReadAllLines(prefs))!=1) throw new Exception("Legacy settings");
  var sheet=new DrawingVisual();
  using(var g=sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#DAE6FA"),null,new Rect(0,0,1600,360));
   g.DrawRectangle(Ink("#303445"),null,new Rect(0,245,1600,115));
   for(int i=0;i<6;i++) {
    double x=150+i*260;
    g.PushTransform(new TranslateTransform(x-134,245-268*845.0/1024));
    g.PushTransform(new ScaleTransform(268.0/N,268.0/N));
    RenderRoleFrame(g,Member(i).id,true,.14,-14,1,1,.92,0);
    g.Pop();g.Pop();
    g.DrawText(new FormattedText(i%2==0?"♪":"♫",System.Globalization.CultureInfo.InvariantCulture,
     FlowDirection.LeftToRight,new Typeface(symbolFont,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),36,
     Ink(new[]{"#DC4175","#7644BF","#007F89"}[i%3]),1.0),new Point(x+80,12+i%3*14));
   }
  }
  var bmp=new RenderTargetBitmap(1600,360,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc=new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create("ensemble_check.png")) enc.Save(file);
  for(int i=0;i<6;i++) {
   last=-10;
   Hit(true);
   for(int j=0;j<6;j++)
    if(Member(j).activeNotes!=(j<=i?1:0) || Member(j).last!=last)
     throw new Exception("Note rotation");
  }
  last=-10;
  SetEnsemble(2); EnsembleDoubleClick();
  if(id!=1 || Member(1).id!=3) throw new Exception("Duo");
  SetEnsemble(3);
  if(mates.Count!=2 || Member(2).id!=5) throw new Exception("Trio");
  SetEnsemble(1);
  if(mates.Count!=0) throw new Exception("Solo");
  LoadPet(0);
 }
}

