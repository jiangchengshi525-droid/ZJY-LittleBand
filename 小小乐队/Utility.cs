using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Band {
 string StatePath { get { return Path.ChangeExtension(prefs,"v636.dat"); } }
 int highFives,patsTotal,feedsTotal,trashTotal,countdowns,mishaps,curtainCalls,focusDone;
 bool nightSeen,ensemble6Seen,stickyFolded;
 string stickyText="";
 readonly List<string> daysSeen=new List<string>();
 readonly Dictionary<string,string> unlocked=new Dictionary<string,string>();
 readonly Queue<string> awards=new Queue<string>();
 static readonly string[] badgeIds={"first_five","five_buddy","pat_master","snack_tycoon","trash_hero","focus_pro","on_time","full_band","stage_saver","curtain_star","night_owl","best_friend"};
 static readonly string[] badgeNames={"初次击掌","击掌老铁","摸头狂魔","零食大亨","废稿粉碎机","专注达人","守时大师","全员集结","舞台救场王","完美谢幕","深夜陪练","七日乐队挚友"};
 static readonly string[] hints={"和成员击掌","累计击掌","摸摸脑袋","投喂零食","回收废稿","完成番茄钟","完成倒计时","六人同台","化解舞台意外","参加下班庆祝","夜间陪伴 22:30–05:00","不同日期相伴"};
 static readonly int[] goals={1,10,20,15,10,3,3,1,5,1,1,7};
 int[] Counts() {
  return new[]{highFives,highFives,patsTotal,feedsTotal,trashTotal,focusDone,countdowns,ensemble6Seen?1:0,mishaps,curtainCalls,nightSeen?1:0,daysSeen.Count};
 }
 static bool ValidDay(string value) {
  DateTime d;
  return DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d);
 }
 void AddDay(string date) {
  if(!ValidDay(date) || daysSeen.Contains(date)) return;
  daysSeen.Add(date); daysSeen.Sort(StringComparer.Ordinal);
  if(daysSeen.Count>30) daysSeen.RemoveAt(0);
 }
 void Progress636() {
  int[] values=Counts();
  for(int i=0;i<goals.Length;i++) if(values[i]>=goals[i] && !unlocked.ContainsKey(badgeIds[i])) {
   unlocked[badgeIds[i]]=DayKey(DateTime.Now);
   awards.Enqueue(badgeNames[i]);
  }
  Save636();
 }
 static string Escape636(string value) {
  try { return Uri.EscapeDataString(value); }
  catch(UriFormatException) { return ""; }
 }
 enum RoleForm { Vocal = 0, Instrument = 1 }
 static readonly RoleForm[] defaultMemberForms = {
  RoleForm.Instrument, RoleForm.Vocal, RoleForm.Instrument, RoleForm.Vocal, RoleForm.Vocal, RoleForm.Vocal
 };
 readonly RoleForm[] memberForm = (RoleForm[])defaultMemberForms.Clone();
 bool IsAltForm(int r) { return memberForm[r] != defaultMemberForms[r]; }
 void SetGlobalForm(RoleForm form) {
  for(int r=0;r<6;r++) memberForm[r]=form;
  FormsChanged();
 }
 void ResetDefaultForms() {
  defaultMemberForms.CopyTo(memberForm,0);
  FormsChanged();
 }
 void ToggleMemberForm(int r) {
  memberForm[r]=memberForm[r]==RoleForm.Vocal ? RoleForm.Instrument : RoleForm.Vocal;
  FormsChanged();
 }
 void FormsChanged() {
  Save636();
  RefreshFacingVisuals();
  RefreshTrayMenu();
 }
 void Save636() {
  if(measuring) return;
  try {
   var lines=new List<string>{
    "memberForm="+string.Join(",",Array.ConvertAll(memberForm,m=>((int)m).ToString())),
    "manualWeather="+manualWeather,"autoWeatherEnabled="+autoWeatherEnabled,
    "offWorkAutoEnabled="+offWorkAutoEnabled,"offWorkHour="+offWorkHour,"offWorkMinute="+offWorkMinute,
    "lastOffWorkDate="+lastOffWorkDate,"lastWeatherDate="+lastWeatherDate,
    "lastWeatherSummary="+Escape636(CleanWeather(lastWeatherSummary)),
    "stickyText="+Escape636(stickyText),"stickyFolded="+stickyFolded,
    "highFives="+highFives,"patsTotal="+patsTotal,"feedsTotal="+feedsTotal,"trashTotal="+trashTotal,
    "countdowns="+countdowns,"mishaps="+mishaps,"curtainCalls="+curtainCalls,"focusDone="+focusDone,
    "nightSeen="+nightSeen,"ensemble6Seen="+ensemble6Seen,"daysSeen="+string.Join(",",daysSeen)
   };
   foreach(var item in unlocked) lines.Add("unlock."+item.Key+"="+item.Value);
   File.WriteAllLines(StatePath,lines,new UTF8Encoding(false));
  } catch(IOException) {} catch(UnauthorizedAccessException) {}
 }
 void Load636() {
  defaultMemberForms.CopyTo(memberForm,0);
  if(!File.Exists(StatePath)) return;
  var data=new Dictionary<string,string>();
  try {
   foreach(string line in File.ReadAllLines(StatePath)) {
    int pos=line.IndexOf('=');
    if(pos>0) data[line.Substring(0,pos)]=line.Substring(pos+1);
   }
  } catch(IOException) { return; } catch(UnauthorizedAccessException) { return; }
  Func<string,string> get=k=>data.ContainsKey(k)?data[k]:"";
  Func<string,int> count=delegate(string k) { int n; return int.TryParse(get(k),out n)?Math.Max(0,n):0; };
  var forms=get("memberForm").Split(',');
  if(forms.Length==6 && Array.TrueForAll(forms,v=>v=="0" || v=="1"))
   for(int r=0;r<6;r++) memberForm[r]=forms[r]=="1" ? RoleForm.Instrument : RoleForm.Vocal;
  WeatherMode m;
  manualWeather=Enum.TryParse(get("manualWeather"),out m) && Enum.IsDefined(typeof(WeatherMode),m)?m:WeatherMode.Off;
  autoWeatherEnabled=get("autoWeatherEnabled")=="True";
  activeWeather=autoWeatherEnabled ? WeatherMode.Off : manualWeather;
  offWorkAutoEnabled=get("offWorkAutoEnabled")!="False";
  int value;
  offWorkHour=int.TryParse(get("offWorkHour"),out value)&&value>=0&&value<24?value:18;
  offWorkMinute=int.TryParse(get("offWorkMinute"),out value)&&value>=0&&value<60?value:0;
  lastOffWorkDate=get("lastOffWorkDate"); lastWeatherDate=get("lastWeatherDate");
  lastWeatherSummary=CleanWeather(Uri.UnescapeDataString(get("lastWeatherSummary")));
  stickyText=CleanNote(Uri.UnescapeDataString(get("stickyText"))); stickyFolded=get("stickyFolded")=="True";
  highFives=count("highFives"); patsTotal=count("patsTotal"); feedsTotal=count("feedsTotal"); trashTotal=count("trashTotal");
  countdowns=count("countdowns"); mishaps=count("mishaps"); curtainCalls=count("curtainCalls"); focusDone=count("focusDone");
  nightSeen=get("nightSeen")=="True"; ensemble6Seen=get("ensemble6Seen")=="True";
  daysSeen.Clear(); unlocked.Clear();
  foreach(string date in get("daysSeen").Split(',')) AddDay(date);
  foreach(string key in badgeIds) if(ValidDay(get("unlock."+key))) unlocked[key]=get("unlock."+key);
 }

 Window timerPill,notePaper,utilityDialog;
 TextBlock timerPillText;
 double deadline,pausedSeconds;
 string timerLabel="";
 bool paused;
 void StartCountdown(int minutes,string label,double now) {
  if(minutes<=0) throw new ArgumentOutOfRangeException("minutes");
  deadline=now+60.0*minutes; paused=false;
  timerLabel=Limit(label.Trim(),16);
  if(timerLabel=="") timerLabel=minutes+"分钟";
 }
 double Remaining636(double now) { return paused?pausedSeconds:Math.Max(0,deadline-now); }
 string CountdownCaption(double now) {
  long seconds=(long)Math.Ceiling(Remaining636(now));
  return (paused?"▶ ":"⏱ ")+(seconds/60).ToString("00")+":"+(seconds%60).ToString("00")+" "+timerLabel;
 }
 void ToggleCountdown(double now) {
  if(paused) deadline=now+pausedSeconds;
  else pausedSeconds=Remaining636(now);
  paused=!paused;
 }
 void PlayGong() { if(sound) PlayRole(7); }
 void AdvanceCountdown(double now) {
  if(deadline==0 || paused || now<deadline) return;
  deadline=0;
  string message="🔔 倒计时结束啦："+timerLabel;
  AlertBounce(); PlayGong();
  alerts.Enqueue(()=>ShowBubble(message,10,"#FFF5D9","#EFB547","#91491A",true));
  ShowNextAlert();
  countdowns++; Progress636();
 }
 static string Limit(string text,int max) {
  if(text.Length<=max) return text.Length>0 && char.IsHighSurrogate(text[text.Length-1])?text.Substring(0,text.Length-1):text;
  return text.Substring(0,char.IsHighSurrogate(text[max-1])?max-1:max);
 }
 static string CleanNote(string text) {
  string[] lines=text.Replace("\r\n","\n").Replace('\r','\n').Trim().Split('\n');
  return Limit(string.Join("\n",lines,0,Math.Min(lines.Length,3)),80);
 }
 void SetNote(string text,bool folded) {
  stickyText=CleanNote(text); stickyFolded=folded;
  if(notePaper!=null) { notePaper.Close(); notePaper=null; }
  Save636();
 }
 void FoldNote() { SetNote(stickyText,!stickyFolded); }
 Window Floating(FrameworkElement child,string tip) {
  child.ToolTip=tip; child.Cursor=Cursors.Hand;
  var w=new Window { Owner=this,WindowStyle=WindowStyle.None,AllowsTransparency=true,
   Background=Brushes.Transparent,ShowActivated=false,Topmost=true,ShowInTaskbar=false,
   ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,Content=child };
  w.SourceInitialized+=delegate {
   if(w.ShowActivated) return;
   const int GWL_EXSTYLE=-20, WS_EX_NOACTIVATE=0x08000000;
   IntPtr handle=new WindowInteropHelper(w).Handle;
   SetWindowLong(handle,GWL_EXSTYLE,GetWindowLong(handle,GWL_EXSTYLE)|WS_EX_NOACTIVATE);
  };
  return w;
 }
 Window NewPaper() {
  var label=Label(stickyFolded?"📝":stickyText,14,"#65411F");
  label.TextWrapping=TextWrapping.Wrap; label.MaxWidth=204;
  var card=new Border { Background=Ink("#FFF6BF"),CornerRadius=new CornerRadius(7),
   Padding=new Thickness(stickyFolded?8:14),Child=label,Margin=new Thickness(9,13,9,9),
   Effect=new System.Windows.Media.Effects.DropShadowEffect { BlurRadius=9,ShadowDepth=3,Opacity=.23 } };
  var grid=new Grid { LayoutTransform=new RotateTransform(-1.5) };
  grid.Children.Add(card);
  if(!stickyFolded) grid.Children.Add(new Border { Background=Ink("#F4DFA1"),Opacity=.72,Width=54,Height=16,
   Margin=new Thickness(0,5,0,0),VerticalAlignment=VerticalAlignment.Top });
  grid.MouseLeftButtonUp+=delegate { FoldNote(); };
  grid.MouseRightButtonUp+=delegate { NoteEditor(); };
  var w=Floating(grid,"单击折叠或展开 · 右键编辑");
  w.Closed+=delegate { if(notePaper==w) notePaper=null; };
  return w;
 }
 Window NewPill() {
  timerPillText=Label("",13,"#73431E");
  var card=new Border { Background=Ink("#FFF7E7"),CornerRadius=new CornerRadius(17),Child=timerPillText,
   BorderThickness=new Thickness(1),BorderBrush=Ink("#E6BD83"),Padding=new Thickness(12,6,12,6) };
  card.MouseLeftButtonUp+=delegate { ToggleCountdown(pomoClock.Elapsed.TotalSeconds); };
  card.MouseRightButtonUp+=delegate { deadline=0; paused=false; };
  var w=Floating(card,"单击暂停或继续 · 右键取消");
  w.Closed+=delegate {
   if(timerPill!=w) return;
   timerPill=null;
   if(deadline>0 && hwnd!=IntPtr.Zero) { deadline=0; paused=false; }
  };
  return w;
 }
 Rect PlaceUtility(Window w,double offset,Rect pill) {
  var content=(FrameworkElement)w.Content;
  content.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  // SizeToContent rounds fractional text metrics to whole device pixels.
  Size size=new Size(Math.Ceiling(content.DesiredSize.Width),Math.Ceiling(content.DesiredSize.Height));
  Rect area=DockWork();
  Point head=HeadAt(ensembleCount>1?seats[0]:null);
  double x=Left+head.X-side*.47-size.Width;
  if(x<area.Left) x=Left+HeadAt(ensembleCount>1?seats[seats.Count-1]:null).X+side*.47;
  w.Left=ClampRange(x,area.Left,area.Right-size.Width);
  w.Top=ClampRange(Top+head.Y+offset,area.Top,area.Bottom-size.Height);
  if(!pill.IsEmpty && w.Left<pill.Right && w.Left+size.Width>pill.Left && w.Top<pill.Bottom+4) {
   w.Top=ClampRange(pill.Bottom+4,area.Top,area.Bottom-size.Height);
   if(w.Top<pill.Bottom+4) timerPill.Top=Math.Max(area.Top,w.Top-4-pill.Height);
  }
  if(!w.IsVisible) w.Show();
  return new Rect(w.Left,w.Top,Math.Max(size.Width,w.ActualWidth),Math.Max(size.Height,w.ActualHeight));
 }
 void UtilityTick(double now) {
  if(dndHidden || !IsVisible) {
   if(timerPill!=null) timerPill.Hide();
   if(notePaper!=null) notePaper.Hide();
   if(utilityDialog!=null) utilityDialog.Hide();
   return;
  }
  if(utilityDialog!=null && !utilityDialog.IsVisible) utilityDialog.Show();
  AdvanceCountdown(now);
  Rect pill=Rect.Empty;
  if(deadline>0) {
   if(timerPill==null) timerPill=NewPill();
   string caption=CountdownCaption(now);
   if(timerPillText.Text!=caption) timerPillText.Text=caption;
   pill=PlaceUtility(timerPill,-42,Rect.Empty);
  } else if(timerPill!=null) { timerPill.Close(); timerPill=null; }
  if(stickyText!="") {
   if(notePaper==null) notePaper=NewPaper();
   PlaceUtility(notePaper,0,pill);
  }
  if(awards.Count>0 && Available && now>=bubbleUntil) {
   ShowBubble("🏆 解锁成就 · "+awards.Dequeue(),3,"#FFF7D6","#D79B29","#86450F");
   Gesture(GestureKind.Hop);
   if(sound) PlayRole(Chime);
  }
 }
 void CloseUtilities() {
  weatherGeneration++;
  foreach(Window w in new Window[]{curtain,notePaper,timerPill,utilityDialog,reminderDialog}) if(w!=null) w.Close();
 }
 static Border Cream(FrameworkElement child) {
  return new Border { Child=child,Padding=new Thickness(20),Background=Ink("#FFFAEE"),
   CornerRadius=new CornerRadius(20),BorderThickness=new Thickness(1),BorderBrush=Ink("#EBD1AC") };
 }
 void OpenUtility(FrameworkElement body) {
  if(utilityDialog!=null) utilityDialog.Close();
  Window w=utilityDialog=Floating(body,null);
  body.Cursor=Cursors.Arrow;
  w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
  w.ShowActivated=true;
  w.KeyDown+=(s,e)=>{ if(e.Key==Key.Escape) w.Close(); };
  w.Closed+=delegate { utilityDialog=null; };
  w.Show();
 }
 static TextBox Field(string text,int length,double width) {
  return new TextBox { Text=text,MaxLength=length,Width=width,Padding=new Thickness(6),
   Margin=new Thickness(0,7,0,7),FontSize=14,BorderBrush=Ink("#DFCBAF") };
 }
 void NoteEditor() {
  var panel=new StackPanel();
  panel.Children.Add(Label("📝 便利贴  ·  最多 80 字 / 3 行",16,"#614020"));
  var box=Field(stickyText,80,300);
  box.AcceptsReturn=true; box.TextWrapping=TextWrapping.Wrap; box.Height=108;
  panel.Children.Add(box);
  panel.Children.Add(TrayRow(6,TrayButton("保存",132,32,delegate { SetNote(box.Text,false); utilityDialog.Close(); },"#FFE48D"),
   TrayButton("清空",78,32,delegate { SetNote("",false); utilityDialog.Close(); }),TrayButton("取消",78,32,()=>utilityDialog.Close())));
  OpenUtility(Cream(panel)); box.Focus();
 }
 void TimerEditor() {
  var panel=new StackPanel();
  panel.Children.Add(Label("⏱ 倒计时",18,"#614020"));
  var minutes=Field("3",9,90);
  var label=Field("泡面",16,286);
  var chips=TrayRow(0);
  chips.Margin=new Thickness(0,12,0,6);
  foreach(int n in new[]{3,5,10,15}) {
   var chip=TrayButton(n==3?"3分 泡面":n+"分",n==3?88:61,30,delegate {
    minutes.Text=n.ToString(); label.Text=n==3?"泡面":"";
   });
   chip.Margin=new Thickness(0,0,4,0); chips.Children.Add(chip);
  }
  panel.Children.Add(chips);
  var hint=Label("分钟",13,"#865222");
  panel.Children.Add(TrayRow(8,minutes,hint));
  panel.Children.Add(Label("名称（选填，最多 16 字）",12,"#745434"));
  panel.Children.Add(label);
  panel.Children.Add(TrayRow(6,TrayButton(deadline==0?"开始计时":"替换当前计时",188,32,delegate {
   int n;
   if(!int.TryParse(minutes.Text,out n)||n<=0) { hint.Text="请输入正整数分钟"; return; }
   StartCountdown(n,label.Text,pomoClock.Elapsed.TotalSeconds); utilityDialog.Close();
  },"#FFE48D"),TrayButton("取消",92,32,()=>utilityDialog.Close())));
  OpenUtility(Cream(panel));
 }

 void SaveOffWork(DateTime time,bool enabled) {
  if(offWorkHour!=time.Hour || offWorkMinute!=time.Minute) lastOffWorkDate="";
  offWorkHour=time.Hour; offWorkMinute=time.Minute; offWorkAutoEnabled=enabled;
  Save636();
 }
 Border AchievementBoard() {
  var stack=new StackPanel();
  stack.Children.Add(TrayRow(12,Label("🏆 乐队成就手册",21,"#59331B"),Label(unlocked.Count+" / 12",17,"#AB6922")));
  stack.Children.Add(TrayDivider());
  var grid=new System.Windows.Controls.Primitives.UniformGrid { Columns=2 };
  int[] counts=Counts();
  for(int i=0;i<12;i++) {
   string date;
   bool won=unlocked.TryGetValue(badgeIds[i],out date);
   int value=Math.Min(goals[i],counts[i]);
   var text=new StackPanel();
   text.Children.Add(TrayRow(8,Label(badgeNames[i],14,"#573821"),Label(won?date:value+" / "+goals[i],11,"#946338")));
   text.Children.Add(Label(hints[i],11,"#85694D"));
   var track=new Border { Background=Ink("#EFE3CF"),Height=4,Width=189,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,5,0,0) };
   track.Child=new Border { Background=Ink(won?"#DE962B":"#AE89BF"),Width=189.0*value/goals[i],
    HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2) };
   text.Children.Add(track);
   var medal=new Border { CornerRadius=new CornerRadius(17),Width=34,Height=34,Background=Ink(won?"#FFDB78":"#EDE7DF"),
    Child=new TextBlock { Text=won?"★":(i+1).ToString("00"),FontSize=16,Foreground=Ink(won?"#99551A":"#978574"),
     HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center } };
   grid.Children.Add(new Border { Child=TrayRow(10,medal,text),Padding=new Thickness(10),Margin=new Thickness(4),
    Background=Ink(won?"#FFF1CC":"#FFFEFA"),BorderBrush=Ink(won?"#E7BB68":"#EEE2CF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13) });
  }
  stack.Children.Add(grid);
  stack.Children.Add(TrayDivider());
  var auto=new CheckBox { Content="工作日自动谢幕",IsChecked=offWorkAutoEnabled,VerticalAlignment=VerticalAlignment.Center };
  var time=Field(string.Format("{0:00}:{1:00}",offWorkHour,offWorkMinute),5,68);
  var hint=Label("HH:MM",12,"#99673B");
  stack.Children.Add(TrayRow(12,auto,time,hint,TrayButton("保存",96,32,delegate {
   DateTime d;
   if(!DateTime.TryParseExact(time.Text,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)) {
    hint.Text="时间无效"; return;
   }
   SaveOffWork(d,auto.IsChecked==true); utilityDialog.Close();
  },"#FFDF8D"),TrayButton("关闭",84,32,()=>utilityDialog.Close())));
  return Cream(stack);
 }
 static void Snapshot636(Visual v,int width,int height,string path) {
  var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
  bmp.Render(v);
  var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create(path)) png.Save(file);
 }
 public void RenderAchievementsToPng(string path) {
  var b=AchievementBoard();
  b.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  b.Arrange(new Rect(b.DesiredSize)); b.UpdateLayout();
  Snapshot636(b,(int)Math.Ceiling(b.ActualWidth),(int)Math.Ceiling(b.ActualHeight),path);
 }
 void AddUtilityRows(StackPanel stack) {
  var row=TrayRow(0);
  string[] weatherLabels={"无","雨伞","耳罩","冰棍","自动"};
  string[] tips={"关闭天气配饰","雨雪 · 撑伞","天冷 · 戴耳罩","天热 · 吃冰棍","自动天气 · 开启后每小时访问 wttr.in（失败时最多补试一次），按 IP 估算所在地"};
  for(int i=0;i<5;i++) {
   int index=i;
   bool selected=autoWeatherEnabled?i==4:i==(int)manualWeather;
   var chip=TrayButton(weatherLabels[i],54.8,26,()=>ChooseWeather(index),selected?"#E4D6FF":"#F8F4FC");
   chip.ToolTip=tips[i]; row.Children.Add(chip);
  }
  row.Margin=new Thickness(0,3,0,3);
  stack.Children.Add(row);
  stack.Children.Add(TrayRow(5,TrayButton("⏰ 提醒我",88,28,AfterTrayClose(OpenReminders)),
   TrayButton("⏱ 倒计时",88,28,AfterTrayClose(TimerEditor)),TrayButton("📝 便利贴",88,28,AfterTrayClose(NoteEditor))));
  var second=TrayRow(5,TrayButton("🏆 成就",79,28,AfterTrayClose(()=>OpenUtility(AchievementBoard()))),
   TrayButton("🎉 下班庆祝",101,28,AfterTrayClose(()=>StartCurtain(false)),"#FFF1DF","#8F4A10"),
   companionBubble.IsHitTestVisible?TrayButton("✓ 收起提醒",84,28,DismissAlert):TrayButton("回右下角",84,28,Home));
  second.Margin=new Thickness(0,3,0,0); stack.Children.Add(second);
 }
}
