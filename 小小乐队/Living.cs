using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class Band {
 readonly Dictionary<int,string> banter=new Dictionary<int,string> {
  {1,"这回音准了吧？|生，你调弦都调出前奏啦！"},
  {2,"亮，借我看一眼谱～|夹在风箱里了，等我拉开！"},
  {3,"我的拨片去哪了？|嘻嘻，在你耳朵上呀！"},
  {4,"独奏前有点紧张…|看着我，慢慢弹就好～"},
  {5,"刚才那个尾音帅吗？|嗯。再帅一次，我没录。"},
  {12,"亮，给我起个调！|咪——别跟着风箱喘气呀。"},
  {13,"糊，说好一起进的呢？|我在等你喊三二一呀！"},
  {14,"这句高音我能行吗？|放心唱，我给你垫和声。"},
  {15,"远，你也来个转音？|刚转过了。心里。"},
  {23,"谁在谱上画了猫？|那是休止符，睡着啦～"},
  {24,"风箱快拉不动了…|歇一拍，我接住你。"},
  {25,"听见手风琴的呼吸吗？|听见了，比我肺活量大。"},
  {34,"虎，我又抢拍啦！|没事，下一拍一起走～"},
  {35,"远，笑一个嘛！|刚笑了。你眨眼了。"},
  {45,"今天也辛苦啦，远。|嗯。最后一首，送给你。"}
 };
 readonly string[] mishapLines={
  "啪！吉他弦断啦！|换好弦了，接着弹！","咦？麦克风没电了！|换好电池，喂喂～",
  "哎呀，风箱卡住了！|顺啦，听这段手风琴～","糟糕，麦克风拿反啦！|嘿嘿，这头才是对的！",
  "蕾丝袖口勾住线了…|解开了，大家继续吧～","空调把风衣下摆吹翻了…|整理好了。刚才是特效。"
 };
 int sceneA=-1,sceneB=-1,bubbleRole=-1,offer=-1,hoverRole=-1,fiveRole=-1;
 double sceneStart,nextChat,nextMishap,hoverStart,offerEnd,nextFive,fiveAt=-10,proximityTilt;
 bool replied;
 string reply;
 UIElement ownedLine;
 readonly double[] lookBias=new double[6];
 bool Available { get { return IdleAllowed && !walking && !frozen && !dndHidden && curtain==null; } }
 Seat Member(int r) { return ensembleCount>1 ? seats.Find(s=>s.id==r) : null; }
 double BubbleCenter() {
  Seat s=Member(bubbleRole);
  return s==null ? Width/2 : s.cx;
 }
 void Say(int r,string line,double duration,Emote mood) {
  ShowBubble(line,duration);
  ownedLine=companionBubble.Child;
  bubbleRole=r;
  PlaceBubble();
  Seat s=Member(r);
  double until=clock.Elapsed.TotalSeconds+duration;
  if(s!=null) { s.activeEmote=mood; s.emoteUntil=until; }
  else { activeEmote=mood; emoteUntil=until; }
 }
 void CancelScene() {
  if(sceneA>=0 || offer>=0) {
   if(ownedLine==companionBubble.Child) HideBubble();
   foreach(Seat s in seats) if(s.id==sceneA || s.id==sceneB || s.id==offer) s.emoteUntil=0;
   if(ensembleCount==1) emoteUntil=0;
   Array.Clear(lookBias,0,6);
   sceneA=sceneB=offer=-1;
   ownedLine=null;
  }
  hoverRole=-1;
 }
 void StartScene(int a,int b,string lines) {
  CancelScene();
  sceneStart=clock.Elapsed.TotalSeconds;
  sceneA=a; sceneB=b; replied=false;
  string[] pair=lines.Split('|');
  reply=pair[1];
  if(b>=0) {
   Seat x=Member(a),y=Member(b);
   if(x!=null && y!=null) {
    lookBias[a]=Math.Sign(y.cx-x.cx)*3;
    lookBias[b]=-lookBias[a];
    y.activeEmote=Emote.Surprised; y.emoteUntil=sceneStart+2.3;
   }
  }
  Say(a,pair[0],b<0?2.1:2.4,b<0?(a%2==0?Emote.Surprised:Emote.Pout):Emote.Happy);
 }
 public void TriggerBanterForTest(int roleA,int roleB) {
  int a=Math.Min(roleA,roleB),b=Math.Max(roleA,roleB);
  StartScene(a,b,banter[a*10+b]);
 }
 public void TriggerMishapForTest(int r) { StartScene(r,-1,mishapLines[r]); }
 void AdvanceScene(double t) {
  bool mishap=sceneB<0;
  double age=t-sceneStart;
  if(ownedLine!=companionBubble.Child || age>=(mishap?3.8:4.6)) { CancelScene(); return; }
  if(!replied && age>=(mishap?2:2.3)) {
   replied=true;
   Say(mishap?sceneA:sceneB,reply,mishap?1.8:2.3,Emote.Happy);
   if(mishap) { mishaps++; Progress636(); }
  }
 }
 void Proximity(Seat s,Vector delta,double speed,bool enabled,double t,double dt) {
  int r=s==null?id:s.id;
  bool near=enabled && Available && sceneA<0 && speed<.65 && delta.Length<side*.41 && delta.Y<side*.22;
  proximityTilt+=((near?3*Math.Tanh(delta.X*6/side+.25):0)-proximityTilt)*(1-Math.Exp(-dt*7));
  if(!near || hoverRole!=r) { hoverStart=t; hoverRole=near?r:-1; return; }
  if(!through && t-hoverStart>=2.4 && t>=nextFive && offer<0 && companionBubble.Visibility!=Visibility.Visible) {
   offer=r; offerEnd=t+4; nextFive=t+45;
   Say(r,"✋ 击个掌！",4,Emote.Happy);
  }
 }
 bool ConsumeFive(Point p) {
  double t=clock.Elapsed.TotalSeconds;
  if(offer<0 || !Available || t>=offerEnd || ownedLine!=companionBubble.Child) return false;
  Seat s=ensembleCount>1?SeatAtX(p.X):null;
  int r=s==null?id:s.id;
  if(r!=offer || (p-HeadAt(s)).Length>side*.69) return false;
  CancelScene(); Wake(); fiveAt=t; fiveRole=r;
  GrantSnack(r,2); Save(); highFives++; Progress636();
  if(sound) PlayRole(Chime);
  Say(r,"耶！击掌成功 ✋✨",2.6,Emote.Happy);
  pId=-1;
  return true;
 }
 void LivingPose(Seat s,double t,ref double rotation,ref double lift) {
  int r=s==null?id:s.id;
  rotation+=lookBias[r]+(r==hoverRole?proximityTilt:0);
  if(sceneA==r && sceneB<0 && !replied) rotation+=6*Math.Sin((t-sceneStart)*32)*Math.Exp(-(t-sceneStart)*2);
  if(r==fiveRole && t-fiveAt<.65) lift-=side*.16*Math.Sin(Math.PI*(t-fiveAt)/.65);
  if(curtain!=null) {
   double u=curtain.Age;
   double bow=Math.Sin(Math.PI*ClampRange((u-.45)/1.85,0,1));
   rotation+=13*bow;
   lift+=side*(.08*bow-.17*Math.Sin(Math.PI*ClampRange((u-2.45)/.8,0,1)));
  }
 }
 enum Routine { None,Morning,Noon,AfternoonTea,Night,Weekend }
 Routine routine;
 string lastTea="",lastWeekend="";
 static bool Weekend(DateTime d) { return d.DayOfWeek==DayOfWeek.Saturday || d.DayOfWeek==DayOfWeek.Sunday; }
 static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
 static Routine Phase(DateTime d) {
  WindowTime w=TimeWindows(d);
  if(w==WindowTime.Morning) return Routine.Morning;
  if(w==WindowTime.Lunch) return Routine.Noon;
  if(w==WindowTime.Night) return Routine.Night;
  int m=d.Hour*60+d.Minute;
  if(m>=900 && m<990) return Routine.AfternoonTea;
  return Weekend(d)?Routine.Weekend:Routine.None;
 }
 void GreetRoutine(DateTime d,string date) {
  WindowTime w=TimeWindows(d);
  Routine phase=Phase(d);
  if(phase==Routine.Morning && lastGreetDate!=date) {
   lastGreetDate=date; Gesture(GestureKind.Stretch); ShowBubble("☕ 早安～喝口咖啡，一起开嗓吧！");
  } else if(phase==Routine.Noon && lastLunchDate!=date) {
   lastLunchDate=date; ShowBubble("🍚 午饭时间到啦，记得好好吃饭休息～");
  } else if(phase==Routine.AfternoonTea && lastTea!=date) {
   lastTea=date; ShowBubble("🍰 下午茶时间！充好电，再来一曲～");
  } else if((w&WindowTime.Dinner)!=0 && lastDinnerDate!=date) {
   lastDinnerDate=date; ShowBubble("🍜 晚饭时间到啦，去吃点好吃的吧～");
  } else if((w&WindowTime.Friday)!=0 && lastFridayDate!=date) {
   lastFridayDate=date; CelebrateDay(false); ShowBubble("周五啦！下班快乐 🎉");
  } else if(phase==Routine.Night && lastNightDate!=date) {
   lastNightDate=date; ShowBubble("🌙 给你留盏小灯，早点休息呀～");
  } else if(phase==Routine.Weekend && lastWeekend!=date) {
   lastWeekend=date; ShowBubble(d.DayOfWeek==DayOfWeek.Saturday?"周六慢半拍，今天准许赖床～":"周日休止符，和我一起发会儿呆吧～");
  }
 }

 public enum WeatherMode { Off,Rain,Cold,Hot }
 bool autoWeatherEnabled=false;
 WeatherMode manualWeather=WeatherMode.Off,activeWeather=WeatherMode.Off;
 string lastWeatherSummary="",lastWeatherDate="",pendingWeather="";
 double nextWeather;
 bool weatherRetried;
 int weatherGeneration;
 const int WeatherByteLimit=128*1024;
 static string ReadWeather(Stream stream) {
  byte[] bytes=new byte[WeatherByteLimit+1];
  int used=0;
  while(used<bytes.Length) {
   int n=stream.Read(bytes,used,bytes.Length-used);
   if(n==0) return System.Text.Encoding.UTF8.GetString(bytes,0,used).TrimStart('\uFEFF');
   used+=n;
  }
  return null;
 }
 static string CleanWeather(string text) {
  int length=Math.Min(text.Length,64);
  if(length>0 && char.IsHighSurrogate(text[length-1])) length--;
  return text.Substring(0,length).Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
 }
 public static bool ParseWttrJson(string json,out WeatherMode mode,out int tempC,out string desc) {
  mode=WeatherMode.Off; tempC=0; desc="";
  if(string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{") || !json.TrimEnd().EndsWith("}")) return false;
  Match current=Regex.Match(json,@"""current_condition""\s*:\s*\[\s*\{([^{}]*(?:\{[^{}]*\}[^{}]*)*)\}\s*\]");
  if(!current.Success) return false;
  string body=current.Groups[1].Value;
  Match temp=Regex.Match(body,@"""temp_C""\s*:\s*(""?)(-?\d+)\1\s*(?:,|$)");
  Match weather=Regex.Match(body,@"""weatherDesc""\s*:\s*\[\s*\{\s*""value""\s*:\s*""([^""]+)""");
  int value;
  if(!weather.Success || !int.TryParse(temp.Groups[2].Value,out value)) return false;
  desc=CleanWeather(weather.Groups[1].Value);
  if(desc.Length==0) return false;
  tempC=value;
  mode=Regex.IsMatch(desc,"rain|drizzle|snow|storm|thunder|shower|sleet",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)?
   WeatherMode.Rain:value<=10?WeatherMode.Cold:value>=29?WeatherMode.Hot:WeatherMode.Off;
  return true;
 }
 void RedrawProps() { RefreshFacingVisuals(); }
 double NextWeatherDelay() {
  bool isRetry = weatherRetried;
  weatherRetried = !isRetry;
  return isRetry ? 3600 : 120;
 }
 void WeatherSucceeded() {
  weatherRetried=false;
  nextWeather=pomoClock.Elapsed.TotalSeconds+3600;
 }
 void FetchWeather(bool force) {
  nextWeather = pomoClock.Elapsed.TotalSeconds + NextWeatherDelay();
  int generation=++weatherGeneration;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate {
   try {
    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
    var request=(HttpWebRequest)WebRequest.Create("https://wttr.in/?format=j1");
    request.Timeout=request.ReadWriteTimeout=6000;
    request.AllowAutoRedirect=false;
    WeatherMode mode; int c; string desc;
    using(var response=(HttpWebResponse)request.GetResponse())
    using(var stream=response.GetResponseStream())
     if(response.StatusCode!=HttpStatusCode.OK || !ParseWttrJson(ReadWeather(stream),out mode,out c,out desc)) return;
    Dispatcher.BeginInvoke((Action)delegate {
     if(!autoWeatherEnabled || generation!=weatherGeneration || hwnd==IntPtr.Zero) return;
     WeatherSucceeded();
     activeWeather=mode; RedrawProps();
     string summary=CleanWeather(mode+" "+desc);
     if(force || lastWeatherDate!=DayKey(DateTime.Now) || summary!=lastWeatherSummary) {
      lastWeatherSummary=summary;
      pendingWeather=mode==WeatherMode.Rain?"🌧 外面有雨雪，出门记得带伞呀～":
       mode==WeatherMode.Cold?"🧣 今天有点冷（"+c+"°C），多穿点哦～":
       mode==WeatherMode.Hot?"🍧 天气热（"+c+"°C），来根冰棍吧～":"🌤 今天天气不错（"+c+"°C），适合排练～";
     }
    });
   } catch(Exception) { }
  });
 }
 void ChooseWeather(int index) {
  weatherGeneration++; pendingWeather="";
  autoWeatherEnabled=index==4 && !autoWeatherEnabled;
  if(index<4) manualWeather=(WeatherMode)index;
  if(autoWeatherEnabled) {
   weatherRetried=false;
   activeWeather=WeatherMode.Off;
   RedrawProps();
   FetchWeather(true);
  }
  else { activeWeather=manualWeather; RedrawProps(); }
  Save636(); RefreshTrayMenu();
 }
 bool offWorkAutoEnabled=true;
 int offWorkHour=18,offWorkMinute=0;
 string lastOffWorkDate="",today636="";
 bool DueOffWork(DateTime d) {
  return offWorkAutoEnabled && !Weekend(d) && d.Hour==offWorkHour && d.Minute==offWorkMinute && lastOffWorkDate!=DayKey(d);
 }
 void LivingTick(double now) {
  if(dndHidden || !IsVisible) { CancelScene(); if(curtain!=null) curtain.Close(); return; }
  DateTime d=DateTime.Now;
  Routine phase=Phase(d);
  if(phase!=routine) { routine=phase; RedrawProps(); }
  if(autoWeatherEnabled && now>=nextWeather) FetchWeather(false);
  if(DueOffWork(d) && !forceSleep && !dragging && !draggingEnsemble && !armed && !wide && !frozen) {
   StartCurtain(true); return;
  }
  if(!Available) { CancelScene(); return; }
  if(today636!=DayKey(d) || (!nightSeen && phase==Routine.Night)) {
   today636=DayKey(d);
   AddDay(today636);
   nightSeen|=phase==Routine.Night;
   Progress636();
  }
  double t=clock.Elapsed.TotalSeconds;
  if(offer>=0 && (t>=offerEnd || ownedLine!=companionBubble.Child)) CancelScene();
  if(sceneA>=0) { AdvanceScene(t); return; }
  if(ensembleCount<2) nextChat=0;
  else if(nextChat==0) nextChat=t+random.Next(55,96);
  if(nextMishap==0) nextMishap=t+random.Next(90,161);
  if(now<bubbleUntil || offer>=0 || t-last<1) return;
  if(pendingWeather!="") {
   ShowBubble(pendingWeather); pendingWeather=""; lastWeatherDate=DayKey(d); Save636();
  } else if(t>=nextMishap) {
   TriggerMishapForTest(ensembleCount==1?id:seats[random.Next(seats.Count)].id);
   nextMishap=t+random.Next(90,161);
  } else if(ensembleCount>=2 && t>=nextChat) {
   int a=random.Next(seats.Count),b=(a+random.Next(1,seats.Count))%seats.Count;
   TriggerBanterForTest(seats[a].id,seats[b].id);
   nextChat=t+random.Next(55,96);
  }
 }

 CurtainWindow curtain;
 void StartCurtain(bool automatic=false) {
  if(curtain!=null || dndHidden) return;
  CancelScene();
  if(frozen) Pause();
  Wake();
  curtain=new CurtainWindow(DockWork());
  curtain.Closed+=delegate { curtain=null; };
  curtain.Show();
  if(automatic) lastOffWorkDate=DayKey(DateTime.Now);
  curtainCalls++; Progress636();
  if(sound) PlayRole(8);
 }
 sealed class CurtainWindow : Window {
  readonly System.Diagnostics.Stopwatch timer=System.Diagnostics.Stopwatch.StartNew();
  readonly DispatcherTimer pulse=new DispatcherTimer();
  public double Age { get { return timer.Elapsed.TotalSeconds; } }
  public CurtainWindow(Rect area) {
   Left=area.Left; Top=area.Top; Width=area.Width; Height=area.Height;
   WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
   AllowsTransparency=true; Background=Brushes.Transparent;
   ShowActivated=false; ShowInTaskbar=false; Topmost=true; IsHitTestVisible=false;
   SourceInitialized+=delegate {
    IntPtr h=new WindowInteropHelper(this).Handle;
    SetWindowLong(h,-20,GetWindowLong(h,-20)|0x08000000|0x20|0x80);
   };
   pulse.Interval=TimeSpan.FromMilliseconds(33);
   pulse.Tick+=delegate { if(Age>=5.2) Close(); else InvalidateVisual(); };
   Closed+=delegate { pulse.Stop(); };
   pulse.Start();
  }
  protected override void OnRender(DrawingContext g) { PaintCurtain(g,Width,Height,Age); }
 }
 static void PaintCurtain(DrawingContext g,double w,double h,double t) {
  double open=Ease(Math.Min(t,5.2-t)/1.25);
  g.PushOpacity(ClampRange(Math.Min(t,5.2-t)*3,0,1));
  for(int i=0;i<2;i++) {
   g.PushTransform(new MatrixTransform(i==0?1:-1,0,0,1,i*w,0));
   var beam=new LinearGradientBrush(Color.FromArgb(0,255,212,106),Color.FromArgb(0,255,212,106),0);
   beam.GradientStops.Add(new GradientStop(Color.FromArgb(108,255,224,139),.5));
   g.PushTransform(new SkewTransform(16,0,w*.25,0));
   var cone=new StreamGeometry();
   using(var c=cone.Open()) {
    c.BeginFigure(new Point(.25*w,0),true,true);
    c.LineTo(new Point(.53*w,h),true,false); c.LineTo(new Point(-.03*w,h),true,false);
   }
   g.DrawGeometry(beam,null,cone);
   g.Pop();
   double edge=w*(.44-.33*open);
   var velvet=new LinearGradientBrush(Color.FromRgb(66,6,25),Color.FromRgb(89,5,23),0);
   velvet.GradientStops.Add(new GradientStop(Color.FromRgb(179,28,51),.52));
   velvet.GradientStops.Add(new GradientStop(Color.FromRgb(215,52,64),.72));
   for(int j=0;j<9;j++) {
    double x=edge*j/9,step=edge/9;
    var fold=new StreamGeometry();
    using(var c=fold.Open()) {
     c.BeginFigure(new Point(x*1.6,0),true,true);
     c.LineTo(new Point((x+step)*1.6,0),true,false);
     c.QuadraticBezierTo(new Point((x+step)*.12,h*.72),new Point((x+step)*1.1,h),true,false);
     c.LineTo(new Point(x*1.1,h),true,false);
     c.QuadraticBezierTo(new Point(x*.12,h*.72),new Point(x*1.6,0),true,false);
    }
    g.DrawGeometry(velvet,null,fold);
   }
   var gold=new Pen(Ink("#E5B358"),4);
   g.DrawLine(gold,new Point(0,.59*h),new Point(.78*edge,.62*h));
   g.DrawEllipse(Ink("#AE671C"),gold,new Point(.78*edge,.62*h),8,11);
   g.DrawLine(gold,new Point(.78*edge,.62*h),new Point(.94*edge,.71*h));
   g.DrawEllipse(Ink("#FFC862"),null,new Point(.94*edge,.71*h),5,12);
   g.Pop();
  }
  var rng=new Random(636);
  Brush[] palette={Brushes.Gold,Brushes.Coral,Brushes.MediumTurquoise,Brushes.HotPink,Brushes.Orange,Brushes.Plum};
  for(int i=0;i<145;i++) {
   double x=rng.NextDouble()*w+25*Math.Sin(t*2+i),y=(rng.NextDouble()+t*(.12+rng.NextDouble()*.16))%1*h;
   g.PushTransform(new RotateTransform(i*27+t*124,x,y));
   g.DrawRectangle(palette[i%6],null,new Rect(x,y,3+4*Math.Abs(Math.Cos(i+t*4)),12));
   g.Pop();
  }
  var title=new FormattedText("🎪 今日演出圆满落幕 · 辛苦啦！",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
   new Typeface(new FontFamily("Georgia, SimSun"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),Math.Min(38,w/29),Ink("#FFE4A0"),1.0);
  double left=(w-title.Width)/2,top=h*.16;
  g.DrawRoundedRectangle(Ink("#84152D"),new Pen(Ink("#E6AF53"),3),new Rect(left-36,top-18,title.Width+72,title.Height+36),32,32);
  g.DrawText(title,new Point(left,top));
  g.Pop();
 }
 public void RenderCurtainToPng(string path) {
  var v=new DrawingVisual();
  using(var g=v.RenderOpen()) PaintCurtain(g,1280,720,2.4);
  Snapshot636(v,1280,720,path);
 }
}
