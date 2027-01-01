using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Band {
 class ReminderItem {
  public int Id;
  public double DueAt;
  public string Text;
 }
 const string DefaultReminder = "喝口水伸个懒腰～";
 readonly List<ReminderItem> reminders = new List<ReminderItem>();
 readonly Queue<Action> alerts = new Queue<Action>();
 int reminderId;
 Window reminderDialog;
 StackPanel pendingList;

 int AddReminder(double minutes, string text) {
  double due = pomoClock.Elapsed.TotalSeconds + minutes * 60;
  if (!(minutes > 0) || double.IsInfinity(due)) throw new ArgumentOutOfRangeException("minutes");
  var item = new ReminderItem { Id = ++reminderId, DueAt = due,
   Text = string.IsNullOrWhiteSpace(text) ? DefaultReminder : text.Trim() };
  reminders.Add(item);
  reminders.Sort((a,b) => a.DueAt.CompareTo(b.DueAt));
  RefreshPending();
  return item.Id;
 }
 void CancelReminder(int key) {
  reminders.RemoveAll(item => item.Id == key);
  RefreshPending();
 }
 void AdvanceRemindersForTest(double now) {
  if (dndHidden) return;
  while (reminders.Count > 0 && reminders[0].DueAt <= now) {
   string message = reminders[0].Text;
   reminders.RemoveAt(0);
   RefreshPending();
   AlertBounce();
   if (sound) PlayRole(Chime);
   alerts.Enqueue(() => ShowBubble("⏰ 提醒：" + message,15.0,"#FFF4E8","#F3C391","#8F4A10",true));
   ShowNextAlert();
  }
 }
 void ShowNextAlert() {
  if (!companionBubble.IsHitTestVisible && alerts.Count > 0) alerts.Dequeue()();
 }
 void AlertBounce() {
  Wake(true);
  TriggerEmote(Emote.Surprised,clock.Elapsed.TotalSeconds,1.4);
  if (ensembleCount > 1) EnsembleFlourish();
  else { altitude = 18; bounceScale = 2.2; }
 }
 string PendingCaption(ReminderItem item) {
  return Math.Ceiling(Math.Max(0,item.DueAt-pomoClock.Elapsed.TotalSeconds)/60) + " 分后 · " + item.Text;
 }
 void RefreshPending() {
  if (pendingList == null) return;
  pendingList.Children.Clear();
  if (reminders.Count == 0) pendingList.Children.Add(Label("暂无待办提醒",12,"#927F98"));
  foreach (ReminderItem item in reminders) {
   int key = item.Id;
   var caption = Label(PendingCaption(item),12,"#584361");
   caption.Width = 218;
   caption.TextTrimming = TextTrimming.CharacterEllipsis;
   caption.ToolTip = item.Text;
   var row = TrayRow(6,caption,TrayButton("取消",50,26,()=>CancelReminder(key)));
   row.Margin = new Thickness(0,2,0,2);
   pendingList.Children.Add(row);
  }
 }
 void OpenReminders() {
  if (reminderDialog != null) { reminderDialog.Activate(); return; }
  var body = new StackPanel();
  var w = reminderDialog = new Window {
   Owner=this, Topmost=true, WindowStyle=WindowStyle.None, AllowsTransparency=true,
   Background=Brushes.Transparent, ShowInTaskbar=false, ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterScreen, SizeToContent=SizeToContent.WidthAndHeight,
   Content=new Border { Width=336, Child=body, Background=Ink("#FFF9F1"), Padding=new Thickness(20),
    BorderThickness=new Thickness(1), BorderBrush=Ink("#E4D4E0"), CornerRadius=new CornerRadius(20) }
  };
  var header=Label("⏰ 提醒我",18,"#44354F");
  header.MouseLeftButtonDown += delegate { w.DragMove(); };
  body.Children.Add(header);
  var minutes=new TextBox { Text="15", Width=80, Padding=new Thickness(6), MaxLength=7 };
  var message=new TextBox { Text=DefaultReminder, Padding=new Thickness(8), MaxLength=48,
   Margin=new Thickness(0,10,0,12) };
  var chips=TrayRow(0);
  chips.Margin=new Thickness(0,12,0,10);
  foreach (int n in new[]{5,15,30,60}) {
   var chip=TrayButton(n+"分",69,30,()=>minutes.Text=n.ToString());
   chip.Margin=new Thickness(0,0,6,0);
   chips.Children.Add(chip);
  }
  body.Children.Add(chips);
  var hint=Label("分钟后提醒我",12,"#7951AF");
  body.Children.Add(TrayRow(10,minutes,hint));
  body.Children.Add(message);
  body.Children.Add(TrayRow(8,TrayButton("添加提醒",194,34,delegate {
   int n;
   if (!int.TryParse(minutes.Text,out n) || n<=0) { hint.Text="请输入正整数分钟"; return; }
   AddReminder(n,message.Text);
   hint.Text="分钟后提醒我";
  },"#7951AF","#FFFFFF","#69429F"),TrayButton("关闭",92,34,w.Close)));
  body.Children.Add(TrayDivider());
  pendingList=new StackPanel();
  body.Children.Add(new ScrollViewer { Content=pendingList, MaxHeight=180, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
  RefreshPending();
  w.KeyDown += (s,e)=> { if (e.Key==Key.Escape) w.Close(); };
  w.Closed += delegate { reminderDialog=null; pendingList=null; EnsureAboveTaskbar(); };
  w.Show();
  message.Focus();
  message.SelectAll();
 }

 [StructLayout(LayoutKind.Sequential)]
 struct LASTINPUTINFO { public uint cbSize, dwTime; }
 [DllImport("user32.dll")]
 static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
 bool sedentaryEnabled=true, sedentaryAlerted;
 double activeAccumSec, lastToolsTick;
 void StepSedentary(double dt,double idleGapSec,bool enabled) {
  if (!enabled || idleGapSec>=300 || dt>=300) { activeAccumSec=0; sedentaryAlerted=false; return; }
  if (dt<=0 || dt>15 || dndHidden || sedentaryAlerted) return;
  activeAccumSec+=dt;
  if (activeAccumSec<3600) return;
  sedentaryAlerted=true;
  activeAccumSec=0;
  AlertBounce();
  alerts.Enqueue(()=>ShowBubble("💧 坐满 1 小时啦！喝口水站起来动一动～",12,"#ECF8FC","#B2DDEC","#1E6680",true));
  ShowNextAlert();
 }
 void ToolsTick(double now) {
  AdvanceRemindersForTest(now);
  double dt=now-lastToolsTick;
  if (dt>=1) {
   lastToolsTick=now;
   var info=new LASTINPUTINFO { cbSize=(uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
   if (sedentaryEnabled && GetLastInputInfo(ref info))
    StepSedentary(dt,unchecked((uint)Environment.TickCount-info.dwTime)/1000.0,true);
   if (pendingList!=null) for (int i=0;i<reminders.Count;i++) {
    var row=(StackPanel)pendingList.Children[i];
    ((TextBlock)row.Children[0]).Text=PendingCaption(reminders[i]);
   }
  }
  if (nowPlayingEnabled && !mediaUnavailable && !mediaBusy && now>=nextMediaPoll) {
   nextMediaPoll=now+3.5;
   mediaBusy=true;
   ThreadPool.QueueUserWorkItem(PollMedia,mediaGeneration);
  }
 }

 bool nowPlayingEnabled=true, mediaBusy, mediaUnavailable;
 readonly ManualResetEventSlim mediaStop=new ManualResetEventSlim();
 int mediaGeneration;
 int mediaFailures;
 void ToggleMediaPolling() {
  nowPlayingEnabled=!nowPlayingEnabled;
  mediaGeneration++;
  mediaFailures=0;
  nextMediaPoll=0;
  lastAnnouncedTrack = "";
  UpdateTrack("","");
 }
 double nextMediaPoll;
 string nowPlayingText="";
 string lastAnnouncedTrack = "";
 TextBlock trackSubtitle;
 void StartTools() {
  lastToolsTick=pomoClock.Elapsed.TotalSeconds;
  Closed += delegate { mediaStop.Set(); zGuard.Stop(); };
 }
 string TraySubtitle() { return nowPlayingText.Length==0 ? "当前值班 · "+names[id] : "♪ "+nowPlayingText; }
 static string CleanMetadata(string value) {
  return (value??"").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
 }
 static string ShortTrack(string value,int limit) {
  if (value.Length<=limit) return value;
  int end=limit-1;
  if (char.IsHighSurrogate(value[end-1])) end--;
  return value.Substring(0,end)+"…";
 }
 void UpdateTrack(string title,string artist) {
  title=CleanMetadata(title);
  artist=CleanMetadata(artist);
  string track=title.Length==0 ? "" : "《"+title+"》"+(artist.Length>0 ? " - "+artist : "");
  track=ShortTrack(track,38);
  if (track==nowPlayingText) return;
  nowPlayingText=track;
  if (trackSubtitle!=null) trackSubtitle.Text=TraySubtitle();
  if (track.Length>0 && track!=lastAnnouncedTrack && !Sleeping && !dndHidden && !frozen &&
      !companionBubble.IsHitTestVisible) {
   string brief=ShortTrack(track,26);
   ShowBubble("🎵 正在播放："+brief,4.2,"#F2EEFF","#D0C0F5","#5B3B9E");
   lastAnnouncedTrack = track;
  }
 }
 void SimulateTrackChangeForTest(string title,string artist) { UpdateTrack(title,artist); }

 // WinRT objects can be projected as __ComObject. Use the declared metadata
 // types for reflection, including IAsyncInfo for the inherited status.
 Type managerType, asyncInfo;
 object mediaManager;
 static MethodInfo MediaMethod(Type type,string name) {
  var method=type.GetMethod(name);
  if (method==null) throw new MissingMethodException(type.FullName,name);
  return method;
 }
 static PropertyInfo MediaProperty(Type type,string name) {
  var property=type.GetProperty(name);
  if (property==null) throw new MissingMemberException(type.FullName,name);
  return property;
 }
 object AwaitMedia(MethodInfo method,object target) {
  var status=MediaProperty(asyncInfo,"Status");
  var cancel=MediaMethod(asyncInfo,"Cancel");
  var close=MediaMethod(asyncInfo,"Close");
  var results=MediaMethod(method.ReturnType,"GetResults");
  if (mediaStop.IsSet) throw new OperationCanceledException();
  object op=method.Invoke(target,null);
  try {
   var watch=Stopwatch.StartNew();
   while (Convert.ToInt32(status.GetValue(op,null))==0) {
    if (watch.ElapsedMilliseconds>=1400 || mediaStop.Wait(40)) {
     cancel.Invoke(op,null);
     throw new OperationCanceledException();
    }
   }
   return results.Invoke(op,null);
  } finally {
   close.Invoke(op,null);
  }
 }
 void PollMedia(object generation) {
  string title="", artist="";
  bool failed=false, unsupported=false;
  try {
   if (mediaStop.IsSet) return;
   if (mediaManager==null) {
    managerType=Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType=WindowsRuntime",true);
    asyncInfo=Type.GetType("Windows.Foundation.IAsyncInfo, Windows.Foundation, ContentType=WindowsRuntime",true);
    mediaManager=AwaitMedia(MediaMethod(managerType,"RequestAsync"),null);
   }
   MethodInfo current=MediaMethod(managerType,"GetCurrentSession");
   object session=current.Invoke(mediaManager,null);
   if (session!=null && !mediaStop.IsSet) {
    MethodInfo playback=MediaMethod(current.ReturnType,"GetPlaybackInfo");
    object info=playback.Invoke(session,null);
    if (info!=null && MediaProperty(playback.ReturnType,"PlaybackStatus").GetValue(info,null).ToString()=="Playing") {
     MethodInfo read=MediaMethod(current.ReturnType,"TryGetMediaPropertiesAsync");
     object props=AwaitMedia(read,session);
     Type metadata=read.ReturnType.GetGenericArguments()[0];
     if (props!=null) {
      title=(string)MediaProperty(metadata,"Title").GetValue(props,null);
      artist=(string)MediaProperty(metadata,"Artist").GetValue(props,null);
     }
    }
   }
  } catch (TypeLoadException) { unsupported=true; }
  catch (MissingMemberException) { unsupported=true; }
  catch (Exception) {
   // Invoke wraps session/COM errors. Reacquire the manager on the next attempt.
   mediaManager=null;
   failed=true;
  }
  if (!mediaStop.IsSet && !Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(delegate {
   mediaBusy=false;
   if (mediaStop.IsSet || (int)generation!=mediaGeneration || !nowPlayingEnabled) return;
   HandleMediaPoll(failed,unsupported,title,artist);
  }));
 }

 void HandleMediaPoll(bool failed,bool unsupported,string title,string artist) {
  mediaUnavailable=unsupported;
  if (unsupported) {
   mediaFailures=0;
   UpdateTrack("","");
  } else if (failed) {
   mediaFailures++;
   nextMediaPoll=pomoClock.Elapsed.TotalSeconds+8;
   if (mediaFailures>=3) UpdateTrack("","");
  } else {
   mediaFailures=0;
   UpdateTrack(title,artist);
  }
 }

 sealed class TestMediaOperation {
  public int Status { get; set; }
  public int closes, cancels;
  public TestMediaOperation Start() { return this; }
  public int GetResults() { return 42; }
  public void Cancel() { cancels++; }
  public void Close() { closes++; }
 }
 void CheckTools(BitmapSource trayShot) {
  asyncInfo=typeof(TestMediaOperation);
  var start=MediaMethod(asyncInfo,"Start");
  var complete=new TestMediaOperation { Status=1 };
  if ((int)AwaitMedia(start,complete)!=42 || complete.closes!=1 || complete.cancels!=0)
   throw new Exception("Media completion");
  var pending=new TestMediaOperation();
  try { AwaitMedia(start,pending); }
  catch (OperationCanceledException) { }
  if (pending.closes!=1 || pending.cancels!=1) throw new Exception("Media timeout");
  asyncInfo=null;
  for (int i=0;i<6;i++) affection[i]=i+1;
  accessoryMode=AccessoryMode.Party;
  walkEnabled=sedentaryEnabled=nowPlayingEnabled=false;
  Save();
  string[] saved=System.IO.File.ReadAllLines(prefs);
  for (int n=7;n<=16;n++) {
   var lines=new string[n];
   Array.Copy(saved,lines,n);
   ReadCompanionPrefs(lines);
   if (string.Join(",",affection)!=(n>=12?"1,2,3,4,5,6":"0,0,0,0,0,0") ||
       accessoryMode!=(n>=13?AccessoryMode.Party:AccessoryMode.Auto) ||
       walkEnabled!=(n<14) || sedentaryEnabled!=(n<15) || nowPlayingEnabled!=(n<16))
    throw new Exception("Tools prefs "+n);
  }
  sound=false;
  dndHidden=false;
  HideBubble();
  int key=AddReminder(5,"cancel");
  AddReminder(15,DefaultReminder);
  CancelReminder(key);
  if (reminders.Count!=1 || reminders[0].Id==key) throw new Exception("Cancel reminder");
  double due=reminders[0].DueAt;
  if (!frozen) Pause();
  AdvanceRemindersForTest(due-.01);
  if (reminders.Count!=1) throw new Exception("Early reminder");
  dndHidden=true;
  forceSleep=true;
  AdvanceRemindersForTest(due);
  if (!forceSleep || reminders.Count!=1 || alerts.Count!=0) throw new Exception("DND reminder");
  dndHidden=false;
  AdvanceRemindersForTest(due);
  if (reminders.Count!=0 || !companionBubble.IsHitTestVisible || !double.IsPositiveInfinity(bubbleUntil)
      || ((TextBlock)companionBubble.Child).Text!="⏰ 提醒："+DefaultReminder) throw new Exception("Due reminder");
  var badge=CaptureToolBubble();
  companionBubble.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left)
   { RoutedEvent=UIElement.MouseLeftButtonDownEvent });
  if (companionBubble.Visibility!=Visibility.Collapsed) throw new Exception("Dismiss reminder");
  if (frozen) Pause();
  StepSedentary(0,300,true);
  StepSedentary(10,0,true);
  StepSedentary(16,0,true);
  if (activeAccumSec!=10) throw new Exception("Stall counted");
  StepSedentary(3600,0,true);
  if (activeAccumSec!=0 || sedentaryAlerted) throw new Exception("Suspend counted");
  for (int i=0;i<3599;i++) StepSedentary(1,0,true);
  if (activeAccumSec!=3599 || sedentaryAlerted) throw new Exception("Active time");
  StepSedentary(1,300,true);
  if (activeAccumSec!=0 || sedentaryAlerted) throw new Exception("Idle reset");
  for (int i=0;i<360;i++) StepSedentary(10,0,true);
  if (!sedentaryAlerted || activeAccumSec!=0 || !companionBubble.IsHitTestVisible) throw new Exception("Water");
  SetThrough(true);
  DismissAlert();
  SetThrough(false);
  for (int i=0;i<360;i++) StepSedentary(10,0,true);
  if (companionBubble.Visibility==Visibility.Visible) throw new Exception("Repeated water");
  StepSedentary(1,300,true);
  if (sedentaryAlerted) throw new Exception("Water rearm");
  nowPlayingEnabled=true;
  Wake(true);
  mediaFailures=2;
  nextMediaPoll=100;
  ToggleMediaPolling();
  ToggleMediaPolling();
  if (!nowPlayingEnabled || mediaFailures!=0 || nextMediaPoll!=0) throw new Exception("Media retry reset");
  SimulateTrackChangeForTest("T\rA\nB","X\t"+new string('Y',50));
  if (nowPlayingText.Length!=38 || !nowPlayingText.StartsWith("《T A B》 - X ") || !nowPlayingText.EndsWith("…"))
   throw new Exception("Metadata display");
  SimulateTrackChangeForTest("Title","Artist");
  var song=companionBubble.Child;
  if (nowPlayingText!="《Title》 - Artist" || trackSubtitle.Text!="♪ 《Title》 - Artist" ||
      ((TextBlock)song).Text!="🎵 正在播放：《Title》 - Artist" || companionBubble.IsHitTestVisible)
   throw new Exception("Song display");
  SimulateTrackChangeForTest("Title","Artist");
  if (song!=companionBubble.Child) throw new Exception("Song repeated");
  SimulateTrackChangeForTest("","");
  if (nowPlayingText!="" || trackSubtitle.Text!="当前值班 · "+names[id] || lastAnnouncedTrack!="《Title》 - Artist")
   throw new Exception("Song pause");
  SimulateTrackChangeForTest("Title","Artist");
  if (nowPlayingText!="《Title》 - Artist" || trackSubtitle.Text!="♪ 《Title》 - Artist" || song!=companionBubble.Child)
   throw new Exception("Song resume");
  for (int failure=1;failure<=2;failure++) {
   HandleMediaPoll(true,false,"","");
   if (mediaFailures!=failure || nowPlayingText!="《Title》 - Artist" || song!=companionBubble.Child)
    throw new Exception("Transient media failure");
  }
  HandleMediaPoll(true,false,"","");
  if (nowPlayingText!="" || trackSubtitle.Text!="当前值班 · "+names[id] || lastAnnouncedTrack!="《Title》 - Artist")
   throw new Exception("Stale media metadata");
  HandleMediaPoll(false,false,"Title","Artist");
  if (mediaFailures!=0 || nowPlayingText!="《Title》 - Artist" || trackSubtitle.Text!="♪ 《Title》 - Artist" ||
      song!=companionBubble.Child) throw new Exception("Media recovery");
  frozen=true;
  SimulateTrackChangeForTest("星光乐队","小小乐队");
  if (nowPlayingText!="《星光乐队》 - 小小乐队" || song!=companionBubble.Child || lastAnnouncedTrack!="《Title》 - Artist")
   throw new Exception("Suppressed song announcement");
  frozen=false;
  SimulateTrackChangeForTest("","");
  SimulateTrackChangeForTest("星光乐队","小小乐队");
  if (song==companionBubble.Child || lastAnnouncedTrack!=nowPlayingText ||
      ((TextBlock)companionBubble.Child).Text!="🎵 正在播放：《星光乐队》 - 小小乐队")
   throw new Exception("Song change");
  var music=CaptureToolBubble();
  var sheet=new DrawingVisual();
  using (var g=sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#F5EEF9"),null,new Rect(0,0,1100,400));
   g.DrawRectangle(Ink("#302C43"),null,new Rect(0,296,1100,104));
   for (int i=0;i<2;i++) {
    double x=225+i*425;
    var bubble=i==0?badge:music;
    g.DrawImage(bubble,new Rect(x-bubble.Width/2,42,bubble.Width,bubble.Height));
    g.PushTransform(new TranslateTransform(x-124,296-248*845.0/1024));
    g.PushTransform(new ScaleTransform(248.0/N,248.0/N));
    RenderRoleFrame(g,i*3,true,1,0,0,0,0,0,false,0,0,i==0?Emote.Surprised:Emote.Happy);
    g.Pop(); g.Pop();
   }
   g.DrawImage(trayShot,new Rect(875,4,392*trayShot.Width/trayShot.Height,392));
  }
  var bmp=new RenderTargetBitmap(1100,400,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc=new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using (var file=System.IO.File.Create("tools_check.png")) enc.Save(file);
 }
 BitmapSource CaptureToolBubble() {
  companionBubble.Measure(new Size(400,200));
  Size size=companionBubble.DesiredSize;
  companionBubble.Arrange(new Rect(size));
  var shot=new RenderTargetBitmap((int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height),96,96,PixelFormats.Pbgra32);
  shot.Render(companionBubble);
  return shot;
 }
}
