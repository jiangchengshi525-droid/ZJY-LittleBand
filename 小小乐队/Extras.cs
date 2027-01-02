using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

partial class Band {
 static readonly string[] tones = { "#FFE6E3", "#FFF1CB", "#DFF0FF", "#FFE3EF", "#F6EADB", "#E5E6FA" };
 static readonly System.Collections.Generic.Dictionary<string, Brush> inks = new System.Collections.Generic.Dictionary<string, Brush>();
 static Brush Ink(string s) {
  Brush b;
  if (!inks.TryGetValue(s, out b)) {
   b = (Brush)new BrushConverter().ConvertFromString(s);
   b.Freeze();
   inks[s] = b;
  }
  return b;
 }

 static readonly FontFamily uiFont = new FontFamily("Microsoft YaHei UI");
 static TextBlock Label(string s, double size, string color) {
  return new TextBlock { Text = s, FontSize = size, Foreground = Ink(color), FontFamily = uiFont, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
 }

 static Border Chip(string text, double width, Action action, bool active = true) {
  var label = Label(text, 13, "#44354F");
  label.HorizontalAlignment = HorizontalAlignment.Center;
  var b = new Border { Child = label, Width = width, Height = 34, CornerRadius = new CornerRadius(12), Background = Ink("#F2ECF5"), Cursor = Cursors.Hand, Margin = new Thickness(3) };
  if (active) {
   b.MouseEnter += delegate { b.Background = Ink("#E4D6FF"); };
   b.MouseLeave += delegate { b.Background = Ink("#F2ECF5"); };
  } else {
   b.Cursor = Cursors.Arrow;
   b.Opacity = 0.35;
  }
  b.MouseLeftButtonUp += (sender, e) => { e.Handled = true; if (active) action(); };
  return b;
 }

 Window chooser;
 bool editingOrder;
 int swapSlot = -1;

 void RefreshBoard(bool edit, int selected = -1) {
  editingOrder = edit;
  swapSlot = selected;
  LayoutPicker();
 }

 Border MoveChip(int slot, int delta) {
  var chip = Chip(delta < 0 ? "◀" : "▶", 36, () => {
   MoveOrder(slot, delta);
   RefreshBoard(true);
  }, slot + delta >= 0 && slot + delta < 6);
  chip.Height = 24;
  return chip;
 }
 BitmapSource[] thumbs = new BitmapSource[6];
 BitmapSource Thumb(int i) {
  if (thumbs[i] == null) {
   using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pet" + i)) {
    var b = new BitmapImage();
    b.BeginInit();
    b.CacheOption = BitmapCacheOption.OnLoad;
    b.StreamSource = s;
    b.DecodePixelWidth = 180;
    b.EndInit();
    b.Freeze();
    thumbs[i] = b;
   }
  }
  return thumbs[i];
 }

 Border Board() {
  var stack = new StackPanel();
  var header = new DockPanel { Margin = new Thickness(5, 0, 3, 10) };
  var buttons = new StackPanel { Orientation = Orientation.Horizontal };
  if (editingOrder) {
   buttons.Children.Add(Chip("恢复默认", 74, () => { ResetOrder(); RefreshBoard(true); }));
   buttons.Children.Add(Chip("完成", 56, () => RefreshBoard(false)));
  } else {
   buttons.Children.Add(Chip("调顺序", 66, () => RefreshBoard(true)));
   buttons.Children.Add(Chip("随机接唱", 78, () => Pick((id + random.Next(1, 6)) % 6)));
  }
  DockPanel.SetDock(buttons, Dock.Right);
  header.Children.Add(buttons);
  header.Children.Add(Label(editingOrder ? "调整顺序" : "小小乐队", 21, "#352841"));
  stack.Children.Add(header);

  var cards = new WrapPanel { Width = 342 };
  for (int slot = 0; slot < 6; slot++) {
   int pos = slot, r = order[slot];
   bool selected = editingOrder ? swapSlot == pos : IsOnStage(r);
   int size = editingOrder ? 62 : 78;
   var content = new StackPanel();
   var pic = new Image { Source = Thumb(r), Width = size, Height = size, RenderTransformOrigin = new Point(0.5, 0.8) };
   content.Children.Add(pic);
   var name = Label((editingOrder ? (slot + 1) + ". " : id == r ? "● " : (slot + 1) + "  ") + names[r], 13, id == r ? "#7644BF" : "#3D3144");
   name.HorizontalAlignment = HorizontalAlignment.Center;
   content.Children.Add(name);
   var badge = Label("♥ Lv." + AffectionLevel(affection[r]), 11, "#A63C64");
   badge.HorizontalAlignment = HorizontalAlignment.Center;
   content.Children.Add(badge);
   if (editingOrder) {
    var moves = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    moves.Children.Add(MoveChip(pos, -1));
    moves.Children.Add(MoveChip(pos, 1));
    content.Children.Add(moves);
   }
   var tile = new Border {
    Width = 106, Height = editingOrder ? 144 : 130, Padding = new Thickness(2, 4, 2, 2), Margin = new Thickness(4),
    CornerRadius = new CornerRadius(17), Background = Ink(tones[r]), BorderThickness = new Thickness(2),
    BorderBrush = selected ? Ink("#8957CB") : Brushes.Transparent, Child = content, Cursor = Cursors.Hand, ToolTip = names[r]
   };
   tile.MouseMove += (s, e) => { var p = e.GetPosition(tile); pic.RenderTransform = new RotateTransform((p.X - 53) / 9); if (!selected) tile.BorderBrush = Ink("#AE87E4"); };
   tile.MouseLeave += delegate { pic.RenderTransform = Transform.Identity; tile.BorderBrush = selected ? Ink("#8957CB") : Brushes.Transparent; };
   tile.MouseLeftButtonUp += delegate {
    if (!editingOrder) { Pick(r); return; }
    if (swapSlot < 0) { RefreshBoard(true, pos); return; }
    SwapOrder(swapSlot, pos);
    RefreshBoard(true);
   };
   cards.Children.Add(tile);
  }
  stack.Children.Add(cards);
  if (!editingOrder) {
   var row = new WrapPanel { Width = 342, Margin = new Thickness(0, 10, 0, 0) };
   row.Children.Add(Chip("－", 42, () => ResizePet(side - 20)));
   row.Children.Add(Chip("＋", 42, () => ResizePet(side + 20)));
   row.Children.Add(Chip(sound ? "关闭声音" : "开启声音", 82, () => { sound = !sound; LayoutPicker(); Save(); if (sound) Play(); }));
   row.Children.Add(Chip(frozen ? "继续" : "暂停", 64, () => { Pause(); LayoutPicker(); }));
   row.Children.Add(Chip("更多…", 80, ShowTrayMenu));
   stack.Children.Add(row);
   var docks = new WrapPanel { Width = 342 };
   var modes = new[] { DockMode.Taskbar, DockMode.PeekTop, DockMode.PeekLeft, DockMode.PeekRight };
   var titles = new[] { "坐任务栏", "顶缘露头", "左缘露头", "右缘露头" };
   for (int i = 0; i < modes.Length; i++) {
    DockMode mode = modes[i];
    var chip = Chip(titles[i], 79, () => { ToggleDock(mode); LayoutPicker(); });
    if (mode == dockMode) {
     chip.Background = Ink("#E4D6FF");
     ((TextBlock)chip.Child).Foreground = Ink("#7644BF");
     chip.MouseLeave += delegate { chip.Background = Ink("#E4D6FF"); };
    }
    docks.Children.Add(chip);
   }
   stack.Children.Add(docks);
   stack.Children.Add(GroupStrip(false));
  }
  var tip = Label(editingOrder ? "点击两位互换，或点 ◀ ▶ 调整\n" + FormatOrderNames()
   : "顺序：" + FormatOrderNames() + "\n双击换人 · 长按拖动拎起 · 拖文件进回收站", 11, "#766883");
  tip.TextAlignment = TextAlignment.Center;
  tip.MaxWidth = 342;
  tip.TextWrapping = TextWrapping.Wrap;
  tip.HorizontalAlignment = HorizontalAlignment.Center;
  tip.Margin = new Thickness(0, 10, 0, 0);
  stack.Children.Add(tip);
  return new Border { Background = Ink("#FFFDFC"), CornerRadius = new CornerRadius(23), BorderThickness = new Thickness(1), BorderBrush = Ink("#D9CCE5"), Padding = new Thickness(14), Child = stack };
 }

 void Pick(int r) { if (chooser != null) chooser.Close(); Switch(r); }

 static double MenuScale(Size size, Rect work) {
  return Math.Min(1, Math.Min((work.Width - 12) / size.Width, (work.Height - 12) / size.Height));
 }
 static Point PlacePicker(double cx, double cy, double w, double h, Rect work) {
  return new Point(ClampRange(cx - w / 2, work.Left + 6, work.Right - w - 6),
   ClampRange(cy - h, work.Top + 6, work.Bottom - h - 6));
 }
 void LayoutPicker() {
  double cx = Left + Width / 2;
  Rect work = WorkAreaAt(cx, Top + side * 1.28);
  var board = Board();
  board.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
  Size natural = board.DesiredSize;
  double scale = MenuScale(natural, work);
  if (scale < 1) board.LayoutTransform = new ScaleTransform(scale, scale);
  Point pos = PlacePicker(cx, Top + side * .65, natural.Width * scale, natural.Height * scale, work);
  chooser.Content = board;
  chooser.Left = pos.X;
  chooser.Top = pos.Y;
 }
 void Choose(bool editOrder = false) {
  AbortWalk();
  if (chooser != null) { RefreshBoard(editOrder); chooser.Activate(); return; }
  editingOrder = editOrder;
  swapSlot = -1;
  var w = new Window {
   WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
   Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false,
   SizeToContent = SizeToContent.WidthAndHeight, Owner = this
  };
  chooser = w;
  LayoutPicker();
  w.Deactivated += delegate { if (w.IsVisible) w.Close(); };
  w.Closed += delegate { editingOrder = false; swapSlot = -1; chooser = null; EnsureAboveTaskbar(); };
  w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
  w.Show();
  w.Activate();
 }

 TextBlock patGlyph = Label("♥", 20, "#FF5975");
 TextBlock twinkle = Label("✦", 17, "#FFBB38");
 double touched = -10, stroke = -10, nearX, nearY, pat;
 bool headPat;
 double direction = 1;

 void Touch(Point p, bool clicked) {
  if (frozen || relaying) return;
  Wake(false);
  double u = (p.X - (Canvas.GetLeft(art) + dockSlide.X)) / art.Width, v = (p.Y - (Canvas.GetTop(art) + dockSlide.Y)) / art.Height;
  // Hair/head top is roughly v in [0, 0.44]. Clicking lower body triggers motion/sound WITHOUT notes.
  headPat = !clicked || IsPeek || v < 0.44;
  direction = u < 0.5 ? -1 : 1;
  touched = clock.Elapsed.TotalSeconds;
  lastActiveTime = touched;
  if (headPat) RecordPat(null, touched);
  patGlyph.Text = headPat ? "♥" : "✦ !";
  patGlyph.Foreground = Ink(headPat ? "#FF5975" : "#FFAE24");
  if (clicked && !headPat) Hit(false);
 }

 void CheckStroke(Point p,double t,double u,double vHead) {
  // Hover-stroke ONLY inside actual hair/head zone; never triggers Hit() or notes.
  bool overHair = Math.Abs(u) < 0.30 && Math.Abs(vHead) < 0.16;
  if (!through && !relaying && !armed && !dragging && !draggingEnsemble && overHair && Math.Abs(u - nearX) + Math.Abs(vHead - nearY) > 0.025 && t - stroke > 0.78) {
   Touch(p, false);
   stroke = t;
  }
  nearX = u;
  nearY = vHead;
 }

 void CheckWalkStroke(double x,double y,double t) {
  // Follow the head through the lift and return.
  double elapsed=t-walkStart;
  double stand=Smooth5(ClampRange(Math.Min(elapsed,walkDuration+1.4-elapsed)/.7,0,1));
  double seated=HeadAt(null).Y;
  double headY=seated+(SeatY-.99*side-seated)*stand;
  CheckStroke(new Point(x-Canvas.GetLeft(panel),y-Canvas.GetTop(panel)),t,
   (x-Width/2)/side,(y-headY)/side);
 }

 void React(Point p, double t) {
  double hx = (Canvas.GetLeft(art) + dockSlide.X) + art.Width * .5;
  double hy = (Canvas.GetTop(art) + dockSlide.Y) + art.Height * (IsPeek ? .45 : dockMode == DockMode.Free ? .17 : .23);
  double u = (p.X - hx) / side;
  double vHead = (p.Y - hy) / side;
  double vBody = IsPeek ? vHead : vHead - .26;
  double f = t - touched;
  pat = f < 0.82 ? Math.Sin(f * Math.PI / 0.82) * Math.Sin(f * 14) : 0;

  CheckStroke(p,t,u,vHead);

  double d = Math.Sqrt(u * u + vBody * vBody);
  cursorNear = !through && !relaying && d < 0.58;
  double twOp = (!through && !relaying) ? Math.Max(0, 1 - d * 1.72) * (0.8 + 0.2 * Math.Sin(t * 9)) : 0;
  if (twOp > 0.008) {
   if (twinkle.Visibility != Visibility.Visible) twinkle.Visibility = Visibility.Visible;
   twinkle.Opacity = twOp;
   Canvas.SetLeft(twinkle, p.X + 8);
   Canvas.SetTop(twinkle, p.Y - 20);
  } else if (twinkle.Visibility != Visibility.Collapsed) {
   twinkle.Opacity = 0;
   twinkle.Visibility = Visibility.Collapsed;
  }

  if (f < 0.85 && !relaying) {
   patGlyph.Opacity = Math.Sin(f * Math.PI / 0.85);
   Canvas.SetLeft(patGlyph, hx + side * (-.08 + direction * (0.34 + 0.08 * f)));
   Canvas.SetTop(patGlyph, hy - side * (.04 + f * .36));
  } else {
   patGlyph.Opacity = 0;
  }
 }

 // Synthetic plucked string, paired reeds and vowel resonances. No recordings.
 bool sound;
 System.Media.SoundPlayer player = new System.Media.SoundPlayer();
 byte[,][] clips = new byte[14, 5][];
 int pitch;
 double lastSound = -2;
 readonly object audioLock = new object();

 byte[] eatClip;
 void PlayEat() {
  if (!sound) return;
  lock (audioLock) {
   if (eatClip == null) {
    using (var m = new MemoryStream())
    using (var w = new BinaryWriter(m)) {
     int n = 31200;
     w.Write(0x46464952); w.Write(36+n*2); w.Write(0x45564157); w.Write(0x20746d66);
     w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000);
     w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(n*2);
     var noise = new Random(29);
     for (int i=0; i<n; i++) {
      double t=i/24000.0, u=t-.38, v=0;
      if (u>=0 && u<.44) {
       u %= .22;
       v=(noise.NextDouble()-.5)*15000*Math.Exp(-32*u)*(1+.5*Math.Sin(370*u));
      }
      if (t>=.82) {
       u=t<.98?t-.82:t-.98;
       v=6500*Math.Sin(2*Math.PI*u*(t<.98?1046.5:1318.5))*Math.Exp(-14*u)*Math.Min(1,u*300);
      }
      w.Write((short)v);
     }
     eatClip=m.ToArray();
    }
   }
   lastSound = clock.Elapsed.TotalSeconds;
   eatQuietUntil = lastSound + 1.35;
   try { player.Stream=new MemoryStream(eatClip,false); player.Play(); } catch { }
  }
 }
 void Play() { PlayRole(id); }
 static readonly int[] instrumentSlots = {0,9,2,10,11,12};
 int SoundSlotForRole(int roleId) {
  if(roleId>=6) return roleId;
  return memberForm[roleId]==RoleForm.Vocal ? (roleId==5 ? 5 : 1) : instrumentSlots[roleId];
 }
 void PlayRole(int roleId) {
  double now = clock.Elapsed.TotalSeconds;
  if (roleId < Chime && now - lastSound < 0.115) return;
  lastSound = now;
  int k = roleId >= Chime ? 0 : (pitch++) % 5;
  int curId = SoundSlotForRole(roleId);
  if (curId == 7) eatQuietUntil = Math.Max(eatQuietUntil, now + 1.35);
  else if (curId == 8) eatQuietUntil = Math.Max(eatQuietUntil, now + 2.35);
  if (!sound) return;
  EnsureClip(curId,k);
  lock (audioLock) {
   try {
    player.Stream = new MemoryStream(clips[curId,k],false);
    player.Play();
   } catch { }
  }
 }
 void EnsureClip(int curId,int k) {
  if (clips[curId, k] == null) {
   double hz = new double[] { 261.63, 329.63, 392.0, 440.0, 329.63 }[k] * (curId == 5 ? 0.75 : 1.0);
   using (var m = new MemoryStream()) {
    using (var w = new BinaryWriter(m)) {
     int n = curId==8 ? 52800 : curId==7 ? 28800 : 9600;
     var applause = new Random(636);
     w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157); w.Write(0x20746d66);
     w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(24000); w.Write(48000);
     w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(n * 2);
     double gain = curId == 0 ? 8200 : curId == 2 ? 6200 : 6400;
     double previousNoise = 0;
     for (int i = 0; i < n; i++) {
      double t = i / 24000.0, a = 6.283185 * hz * t, v = 0;
      if (curId==9 || curId==10) {
       double noise=applause.NextDouble()*2-1, hiss=noise-previousNoise;
       previousNoise=noise;
       if(curId==9) {
        double stroke=Math.Pow(Math.Sin(38*t),2)*Math.Exp(-10*t);
        v=.42*hiss*stroke + .72*Math.Sin(4*a)*Math.Exp(-10*t) + .28*Math.Sin(6*a)*Math.Exp(-15*t);
       } else if(k%3==0) v=1.8*Math.Sin(345*t+12*(1-Math.Exp(-55*t)))*Math.Exp(-13*t);
       else if(k%3==1) v=(noise+Math.Sin(1160*t))*Math.Exp(-19*t);
       else v=hiss*Math.Exp(-37*t);
      } else if(curId==11) {
       v=(Math.Sin(a)+.66*Math.Sin(2*a)+.52*Math.Sin(4*a)+.37*Math.Sin(6*a))*Math.Exp(-8*t);
      } else if(curId==12) {
       v=(1.35*Math.Sin(.5*a)+.42*Math.Sin(a)+.16*Math.Sin(1.5*a))*Math.Exp(-6*t);
      } else if (curId==8) {
       double clap = (applause.NextDouble()*2-1)*(.35+.65*Math.Pow(Math.Abs(Math.Sin(31*t)),4));
       v = Math.Exp(-1.9*t)*(Math.Sin(a)+.8*Math.Sin(1.25*a)+.65*Math.Sin(1.5*a)+.4*Math.Sin(3*a))
           + clap*Math.Min(1,t*3)*Math.Exp(-.9*t);
      } else if (curId==7) v=Math.Exp(-3.5*t)*(Math.Sin(2*a)+.6*Math.Sin(3.01*a)+.35*Math.Sin(4.98*a));
      else if (curId == Chime) v = .64 * Math.Exp(-8*t) * (Math.Sin(3*a) + .36*Math.Sin(4*a));
      else if (curId == 0) v = (Math.Sin(a) + 0.56 * Math.Sin(2 * a) + 0.36 * Math.Sin(3 * a) * Math.Exp(-14 * t)) * Math.Exp(-7.2 * t);
      else if (curId == 2) v = 0.55 * (Math.Sin(a) + Math.Sin(a * 1.008)) + 0.25 * Math.Sin(3 * a);
      else for (int j = 1; j < 10; j++) {
       double h = hz * j;
       v += Math.Sin((a + 0.16 * Math.Sin(33 * t)) * j) * (0.48 / j + 0.4 * Math.Exp(-Math.Pow((h - 730) / 175, 2)) + 0.2 * Math.Exp(-Math.Pow((h - 1190) / 190, 2)));
      }
      double sample = gain * v * Math.Min(1, t * (curId == 0 || curId >= 9 ? 420 : 35)) * Math.Min(1, (n/24000.0 - t) * 5);
      w.Write((short)Math.Max(-32767, Math.Min(32767, sample)));
     }
    }
    clips[curId, k] = m.ToArray();
   }
  }
 }

 void DisposeAudio() {
  lock (audioLock) {
   try { player.Stop(); player.Dispose(); } catch { }
  }
 }
}

partial class Band {
 Window trayMenu;

 static Border TrayButton(string text, double width, double height, Action click,
     string fill = "#F2ECF5", string color = "#44354F", string hover = "#E4D6FF") {
  var label = Label(text, 12, color);
  label.HorizontalAlignment = HorizontalAlignment.Center;
  var b = new Border { Width = width, Height = height, Child = label, Background = Ink(fill),
   CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
  b.MouseEnter += delegate { b.Background = Ink(hover); };
  b.MouseLeave += delegate { b.Background = Ink(fill); };
  b.MouseLeftButtonUp += (sender, e) => { e.Handled = true; click(); };
  return b;
 }

 static StackPanel TrayRow(double gap, params FrameworkElement[] items) {
  var row = new StackPanel { Orientation = Orientation.Horizontal };
  foreach (var item in items) {
   if (row.Children.Count > 0) item.Margin = new Thickness(gap, 0, 0, 0);
   row.Children.Add(item);
  }
  return row;
 }

 static Border TrayDivider() {
  return new Border { Height = 1, Background = Ink("#EFE8F5"), Margin = new Thickness(0,2,0,2) };
 }

 static Border TraySwitch(string text, bool on, Action click) {
  var row = TrayButton(text, 134, 25, click, "#00FFFFFF", "#44354F", "#F6F0FC");
  var label = (TextBlock)row.Child;
  label.HorizontalAlignment = HorizontalAlignment.Left;
  row.Child = null;
  var content = new Grid { Margin = new Thickness(9,0,9,0) };
  content.Children.Add(label);
  content.Children.Add(new Border {
   HorizontalAlignment = HorizontalAlignment.Right, Width = 34, Height = 18,
   CornerRadius = new CornerRadius(9), Background = Ink(on ? "#8957CB" : "#D7CEE3"),
   Child = new System.Windows.Shapes.Ellipse { Width = 14, Height = 14, Fill = Brushes.White,
    Margin = new Thickness(2), HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left }
  });
  row.Child = content;
  return row;
 }

 Action AfterTrayClose(Action action) {
  return delegate { if (trayMenu != null) trayMenu.Close(); action(); };
 }

 Border TrayBoard() {
  pomoTrayLabel = null;
  var stack = new StackPanel();
  var header = new DockPanel();
  var tools = TrayRow(4, TrayButton("选角",48,28,AfterTrayClose(() => Choose(false))),
   TrayButton("调顺序",58,28,AfterTrayClose(() => Choose(true))));
  DockPanel.SetDock(tools, Dock.Right);
  header.Children.Add(tools);
  header.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(12),
   Background = Ink(tones[id]), Margin = new Thickness(0,0,8,0), Child = new Image { Source = Thumb(id) } });
  var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
  title.Children.Add(Label("小小乐队",16,"#352841"));
  trackSubtitle = Label(TraySubtitle(),11,"#79668B");
  trackSubtitle.TextTrimming = TextTrimming.CharacterEllipsis;
  trackSubtitle.MaxWidth = 118;
  title.Children.Add(trackSubtitle);
  header.Children.Add(title);
  stack.Children.Add(header);

  var faces = TrayRow(0);
  faces.Margin = new Thickness(0,6,0,5);
  for (int slot = 0; slot < 6; slot++) {
   int r = order[slot];
   bool active = IsOnStage(r);
   var face = TrayButton(names[r],42,56,AfterTrayClose(() => Switch(r)),tones[r],"#44354F",tones[r]);
   face.ToolTip = names[r] + " · Lv." + AffectionLevel(affection[r]);
   face.Margin = new Thickness(slot == 0 ? 0 : 4,0,0,0);
   face.BorderThickness = new Thickness(2);
   Brush normal = active ? Ink("#8957CB") : Brushes.Transparent;
   face.BorderBrush = normal;
   face.MouseEnter += delegate { face.BorderBrush = Ink("#8957CB"); };
   face.MouseLeave += delegate { face.BorderBrush = normal; };
   var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
   body.Children.Add(new Image { Width = 28, Height = 28, Source = Thumb(r) });
   var name = Label(names[r],11,active ? "#7644BF" : "#44354F");
   name.HorizontalAlignment = HorizontalAlignment.Center;
   body.Children.Add(name);
   face.Child = body;
   faces.Children.Add(face);
  }
  faces.HorizontalAlignment = HorizontalAlignment.Center;
  stack.Children.Add(faces);
  stack.Children.Add(TrayRow(6,
   TrayButton("♫ 下一位登场",134,32,AfterTrayClose(EnsembleDoubleClick)),
   TrayButton("✦ 随机接唱",134,32,AfterTrayClose(() => Switch((id + random.Next(1,6)) % 6)))));
  stack.Children.Add(TrayDivider());

  var dock = TrayRow(0);
  var modes = new[] { DockMode.Taskbar, DockMode.PeekTop, DockMode.PeekLeft, DockMode.PeekRight };
  var captions = new[] { "坐任务栏", "顶缘", "左缘", "右缘" };
  for (int i = 0; i < modes.Length; i++) {
   DockMode mode = modes[i];
   bool active = mode == dockMode;
   dock.Children.Add(TrayButton(captions[i],68.5,30,() => ToggleDock(mode),
    active ? "#E4D6FF" : "#00FFFFFF", active ? "#7644BF" : "#44354F"));
  }
  stack.Children.Add(new Border { Background = Ink("#F6F0FC"), CornerRadius = new CornerRadius(11), Child = dock });
  stack.Children.Add(GroupStrip(true));
  var facingRow = TrayRow(0);
  string[] facingLabels = { "智能朝向", "朝左", "朝右" };
  for (int i = 0; i < 3; i++) {
   FacingMode mode = (FacingMode)i;
   bool selected = !HasCustomFacing() && mode == facingMode;
   facingRow.Children.Add(TrayButton(facingLabels[i], i == 0 ? 100 : 87, 28, () => SetGlobalFacing(mode), selected ? "#E4D6FF" : "#00FFFFFF", selected ? "#7644BF" : "#44354F"));
  }
  stack.Children.Add(new Border { Child = facingRow, Background = Ink("#F6F0FC"),
   CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 5, 0, 0) });
  var members = TrayRow(0);
  for (int i=0; i<6; i++) {
   int r = order[i];
   bool custom = memberFacing[r] != FacingMode.Smart;
   string arrow = WantRight(r,FacingSeat(r),ensembleCount) ? "→" : "←";
   var button = TrayButton(names[r]+arrow,44,24,() => ToggleMemberFacing(r),
    custom ? "#E4D6FF" : "#00FFFFFF", custom ? "#7644BF" : "#44354F");
   button.Margin = new Thickness(i==0 ? 0 : 2,2,0,0);
   members.Children.Add(button);
  }
  stack.Children.Add(members);
  var forms = TrayRow(2,
   TrayButton("全员主唱",90,24,() => SetGlobalForm(RoleForm.Vocal)),
   TrayButton("全员乐器",90,24,() => SetGlobalForm(RoleForm.Instrument)),
   TrayButton("默认",90,24,ResetDefaultForms));
  stack.Children.Add(new Border { Child=forms, Background=Ink("#F6F0FC"),
   CornerRadius=new CornerRadius(10), Margin=new Thickness(0,3,0,0) });
  var chips = TrayRow(0);
  for(int i=0;i<6;i++) {
   int r=order[i];
   bool custom=IsAltForm(r);
   string label=names[r]+(memberForm[r]==RoleForm.Vocal ? "麦" : "琴词琴鼓琴贝"[r].ToString());
   var chip=TrayButton(label,44,24,()=>ToggleMemberForm(r),
    custom ? "#E4D6FF" : "#00FFFFFF",custom ? "#7644BF" : "#44354F");
   chip.Margin=new Thickness(i==0 ? 0 : 2,2,0,0);
   chips.Children.Add(chip);
  }
  stack.Children.Add(chips);
  AddCompanionRows(stack);
  AddUtilityRows(stack);
  var size = Label("尺寸 " + side,12,"#655573");
  size.Width = 154;
  size.TextAlignment = TextAlignment.Center;
  var sizing = TrayRow(6,TrayButton("－",54,26,() => ResizePet(side - 25)),size,
   TrayButton("＋",54,26,() => ResizePet(side + 25)));
  sizing.Margin = new Thickness(0,2,0,2);
  stack.Children.Add(sizing);
  StackPanel timer;
  if (pomoState == PomoState.Off) {
   timer = TrayRow(6, TrayButton("🍅 专注 25分钟",168,28,delegate { StartPomoFocus(); }, "#FFF3EE","#B84232","#FFE4D9"),
    TrayButton("☕ 小休 5分",100,28,delegate { StartPomoBreak(); }, "#EDF8F2","#24734E","#D9F0E4"));
  } else {
   bool focus = pomoState == PomoState.Focus;
   var status = TrayButton(PomoCaption(),196,28,delegate {},focus ? "#FFF3EE" : "#EDF8F2",focus ? "#B84232" : "#24734E");
   status.IsHitTestVisible = false;
   pomoTrayLabel = (TextBlock)status.Child;
   timer = TrayRow(6,status,TrayButton("停止",72,28,StopPomo));
  }
  timer.Width = 274;
  timer.Margin = new Thickness(0,0,0,5);
  stack.Children.Add(timer);
  stack.Children.Add(TrayRow(6,TraySwitch("声音",sound,delegate {
   sound = !sound; Save(); if (sound) Play(); RefreshTrayMenu();
  }),TraySwitch("听歌律动",musicReact,ToggleMusicReact)));
  stack.Children.Add(TrayRow(6,TraySwitch("暂停",frozen,Pause),TraySwitch("鼠标穿透",through,ToggleThrough)));
  stack.Children.Add(TrayRow(6,TraySwitch("打个瞌睡",forceSleep,ToggleSleep),TraySwitch("任务栏散步",walkEnabled,delegate {
   AbortWalk(); walkEnabled=!walkEnabled; nextWalk=0; Save(); RefreshTrayMenu();
  })));
  stack.Children.Add(TrayRow(6,TraySwitch("全屏勿扰",dndAuto,ToggleDndAuto),TraySwitch("💧 喝水提醒",sedentaryEnabled,delegate {
   sedentaryEnabled=!sedentaryEnabled; StepSedentary(0,0,false); Save(); RefreshTrayMenu();
  })));
  stack.Children.Add(TrayRow(6,TraySwitch("开机自启",IsAutoStart(),ToggleAutoStart),TraySwitch("识别歌曲",nowPlayingEnabled,delegate {
   ToggleMediaPolling(); Save(); RefreshTrayMenu();
  })));
  stack.Children.Add(TrayDivider());
  stack.Children.Add(TrayRow(6,
   TrayButton("🗑 打开回收站",134,34,AfterTrayClose(() => System.Diagnostics.Process.Start("shell:RecycleBinFolder"))),
   TrayButton("退出小小乐队",134,34,AfterTrayClose(Close),"#FFF0F2","#C64359","#FFDDE2")));
  return new Border { Width = 304, Background = Ink("#FFFDFC"), CornerRadius = new CornerRadius(20),
   BorderThickness = new Thickness(1), BorderBrush = Ink("#D9CCE5"), Padding = new Thickness(14), Child = stack };
 }

 Grid TraySurface() {
  var frame = new Grid { Margin = new Thickness(10), Effect = new System.Windows.Media.Effects.DropShadowEffect {
   BlurRadius = 16, ShadowDepth = 3, Opacity = .16, Color = (Color)ColorConverter.ConvertFromString("#2B1F3A") } };
  frame.Children.Add(TrayBoard());
  var surface = new Grid();
  surface.Children.Add(frame);
  return surface;
 }

 void RefreshTrayMenu() {
  if (trayMenu == null) return;
  var frame = (Grid)((Grid)trayMenu.Content).Children[0];
  frame.Children.Clear();
  frame.Children.Add(TrayBoard());
 }

 static void TestTrayMenuPlacement() {
  Rect work = new Rect(100, 50, 1000, 900);
  if (PlaceTrayMenu(600, work.Bottom, 300, 500, work).Y != work.Bottom - 500 - 8)
   throw new Exception("Tray menu above taskbar");
  if (PlaceTrayMenu(600, work.Bottom + 36, 300, 500, work).Y != work.Bottom - 500 - 6)
   throw new Exception("Tray menu overlaps bottom taskbar");
  if (PlaceTrayMenu(600, work.Top - 36, 300, 500, work).Y != work.Top + 6)
   throw new Exception("Tray menu overlaps top taskbar");
  if (PlaceTrayMenu(600, 50, 300, 500, work).Y != 50 + 8)
   throw new Exception("Tray menu below top edge");
  Rect compact = new Rect(100, 50, 800, 520);
  if (PlaceTrayMenu(500, 200, 300, 500, compact).Y != compact.Top + 6 ||
      PlaceTrayMenu(500, 400, 300, 500, compact).Y != compact.Bottom - 500 - 6)
   throw new Exception("Tray menu compact screen");
  if (PlaceTrayMenu(work.Left, 500, 300, 500, work).X != work.Left + 6 ||
      PlaceTrayMenu(work.Right, 500, 300, 500, work).X != work.Right - 300 - 6)
   throw new Exception("Tray menu horizontal edges");
  Rect small = new Rect(-320, 30, 320, 420);
  foreach (var size in new[] { new Size(304, 800), new Size(378, 505) }) {
   double scale = MenuScale(size, small);
   double w = size.Width * scale, h = size.Height * scale;
   foreach (var edge in new[] { small.TopLeft, small.BottomRight })
    foreach (var pos in new[] { PlaceTrayMenu(edge.X, edge.Y, w, h, small), PlacePicker(edge.X, edge.Y, w, h, small) })
     if (pos.X < small.Left + 5.99 || pos.Y < small.Top + 5.99 ||
         pos.X + w > small.Right - 5.99 || pos.Y + h > small.Bottom - 5.99)
      throw new Exception("Compact menu bounds");
  }
 }
 static Point PlaceTrayMenu(double px, double py, double width, double height, Rect work) {
  double left = ClampRange(px - width / 2, work.Left + 6, work.Right - width - 6);
  double top;
  if (py - height - 8 >= work.Top + 6) top = py - height - 8;
  else if (py + 8 + height <= work.Bottom - 6) top = py + 8;
  else top = py - height / 2;
  top = ClampRange(top, work.Top + 6, work.Bottom - height - 6);
  return new Point(left, top);
 }
 void ShowTrayMenu() {
  SetDndHidden(dndAuto && FullscreenActive());
  AbortWalk(); CancelScene();
  if (!IsVisible) return;
  if (chooser != null) chooser.Close();
  if (trayMenu != null) trayMenu.Close();
  var cursor = System.Windows.Forms.Cursor.Position;
  double sx, sy;
  GetDpiScale(out sx,out sy);
  double px = cursor.X / sx, py = cursor.Y / sy;
  Rect work = WorkAreaAt(px,py);
  var surface = TraySurface();
  surface.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  Size natural = surface.DesiredSize;
  double scale = MenuScale(natural, work);
  if (scale < 1) surface.LayoutTransform = new ScaleTransform(scale,scale);
  Point pos = PlaceTrayMenu(px, py, natural.Width * scale, natural.Height * scale, work);
  var w = new Window {
   Owner = this, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
   Topmost = true, ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize,
   SizeToContent = SizeToContent.WidthAndHeight, Content = surface,
   Left = pos.X, Top = pos.Y
  };
  trayMenu = w;
  w.Deactivated += delegate { if (w.IsVisible) w.Close(); };
  w.KeyDown += (s,e) => { if (e.Key == Key.Escape) w.Close(); };
  w.Closed += delegate { trayMenu = null; trackSubtitle = null; pomoTrayLabel = null; EnsureAboveTaskbar(); };
  w.Show();
  SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(w).Handle);
  w.Activate();
 }

 const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
 const string RunValueName = "LittleBand6";

 static string AutoStartCommand() {
  return "\"" + Assembly.GetExecutingAssembly().Location + "\"";
 }

 static string LegacyStartupLink() {
  string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
  if (string.IsNullOrEmpty(folder)) return null;
  string path = Path.Combine(folder, "小小乐队.lnk");
  if (!File.Exists(path)) return null;
  dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  string target = shell.CreateShortcut(path).TargetPath;
  return string.Equals(target, Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase) ? path : null;
 }
 static bool StartsCurrentExe(RegistryKey key) {
  string value = key.GetValue(RunValueName) as string;
  return value != null && string.Equals(value.Trim().Trim('"'), Assembly.GetExecutingAssembly().Location,
   StringComparison.OrdinalIgnoreCase);
 }
 static bool IsAutoStart() {
  try {
   using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
    return (key != null && StartsCurrentExe(key)) || LegacyStartupLink() != null;
  } catch { return false; }
 }

 void ToggleAutoStart() {
  bool disable = IsAutoStart();
  try {
   using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath)) {
    if (!disable) key.SetValue(RunValueName, AutoStartCommand(), RegistryValueKind.String);
    else if (StartsCurrentExe(key)) key.DeleteValue(RunValueName, false);
   }
  } catch { }
  if (disable) {
   try {
    string legacy = LegacyStartupLink();
    if (legacy != null) File.Delete(legacy);
   } catch { }
  }
  if (trayMenu != null) RefreshTrayMenu();
 }
}
