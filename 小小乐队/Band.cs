using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using System.Collections.Generic;

[assembly: AssemblyTitle("小小乐队")]
[assembly: AssemblyDescription("小小乐队 · 生醒糊远亮虎桌面宠物")]
[assembly: AssemblyProduct("小小乐队")]
[assembly: AssemblyVersion("6.38.1.0")]
[assembly: AssemblyFileVersion("6.38.1.0")]

partial class Band : Window {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point point);
 [StructLayout(LayoutKind.Sequential)] struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
 [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
 [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr raw, uint command, IntPtr data, ref uint size, uint header);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int style);
 [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
 [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
 [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

 readonly IntPtr buffer;
 static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
 const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
 const uint GW_HWNDPREV = 3, EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;
 delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hWinEventHook);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
 WinEventDelegate trayReorderProc;
 IntPtr trayReorderHook;
 WinEventDelegate fgHookProc;
 IntPtr fgHook;
 System.Windows.Threading.DispatcherTimer zGuard;
 readonly System.Text.StringBuilder windowClass = new System.Text.StringBuilder(64);
 IntPtr hwnd;
 HwndSource hwndSource;

 static readonly string[] names = { "生", "醒", "亮", "糊", "虎", "远" };
 static readonly int[] defaultOrder = { 0, 1, 3, 5, 2, 4 };
 int[] order = (int[])defaultOrder.Clone();

 int NextRole(int current) {
  int idx = Array.IndexOf(order, current);
  return order[(idx + 1) % 6];
 }

 static bool TryParseOrder(string line, out int[] parsed) {
  parsed = null;
  if (line == null) return false;
  string[] parts = line.Split(',');
  if (parts.Length != 6) return false;
  int[] values = new int[6];
  bool[] seen = new bool[6];
  for (int i = 0; i < 6; i++) {
   int r;
   if (!int.TryParse(parts[i], out r) || r < 0 || r >= 6 || seen[r]) return false;
   seen[r] = true;
   values[i] = r;
  }
  parsed = values;
  return true;
 }

 string FormatOrderNames() {
  return string.Join(" → ", Array.ConvertAll(order, r => names[r]));
 }

 void ResetOrder() {
  defaultOrder.CopyTo(order, 0);
  if(ensembleCount>1) SetEnsemble(ensembleCount,false);
  if (trayMenu != null) RefreshTrayMenu();
  Save();
 }

 void MoveOrder(int slot, int delta) {
  SwapOrder(slot, slot + delta);
 }

 void SwapOrder(int a, int b) {
  if (a == b || a < 0 || b < 0 || a >= 6 || b >= 6) return;
  int temp = order[a];
  order[a] = order[b];
  order[b] = temp;
  if(ensembleCount>1) SetEnsemble(ensembleCount,false);
  if (trayMenu != null) RefreshTrayMenu();
  Save();
 }

 static readonly string[] colors = { "#EF3952", "#FFC328", "#559DEF", "#FF80A1", "#E6667A", "#558EFF" };
 static readonly FontFamily symbolFont = new FontFamily("Segoe UI Symbol");
 const int N = 368;
 const int NotePoolSize = 18;

 readonly DrawingGroup live = new DrawingGroup();
 DrawingImage frame;
 readonly PetImage art;
 Canvas panel = new Canvas(), root = new Canvas();
 bool wide;
 void Expand(bool next) { wide = next; }

 Forms.NotifyIcon tray;

 TimeSpan renderedAt = TimeSpan.MinValue;
 double lastActiveTime = -10;
 double lastIdleDraw = -10;
 bool drawing;

 void DrawFrame(object sender, EventArgs args) {
  var stamp = ((RenderingEventArgs)args).RenderingTime;
  if (dndHidden || drawing || frozen || stamp == renderedAt || !IsLoaded || PresentationSource.FromVisual(this) == null) return;
  drawing = true;
  try {
   renderedAt = stamp;
   if (measuring) { Sample(); return; }
   if (wide) { Relay(); return; }
   double now = clock.Elapsed.TotalSeconds;
   if (musicReact) PollMusic(now);
   bool active = musicLevel > 0.015 || curtain!=null || sceneA>=0 || now-fiveAt<.8 || walking || now < dizzyUntil || now < gestureUntil || idleAnimating || (ensembleCount > 1 && AnySeatActive(now)) || armed || dragging || draggingEnsemble || fileHover || eatActive || Math.Abs(peekProgress - PeekTarget) > .005 || moving || cursorNear || activeNotes > 0 || Blinking(now) || (now - lastActiveTime < 1.35) || (now - touched < 0.90);
   if (!active && now - lastIdleDraw < 0.05) return;
   lastIdleDraw = now;
   Tick();
  } finally { drawing = false; }
 }

 void BeginFrames() {
  InitStageResources();
  InitNotePool();
  for (int i = 0; i < 6; i++) {
   full[i] = ReadArt("pet" + i, 560);
   Thumb(i);
  }
  InitPoses();
  UpdateDockVisual(0);
  Perform(-1, 0);
  prev = clock.Elapsed.TotalSeconds;
  Loaded += delegate { CompositionTarget.Rendering += DrawFrame; };
 }

 void EndFrames() { CompositionTarget.Rendering -= DrawFrame; }

 readonly RotateTransform turn = new RotateTransform();
 readonly ScaleTransform breath = new ScaleTransform(1, 1);
 readonly TranslateTransform sway = new TranslateTransform();
 double tilt, altitude, bounceScale;
 Stopwatch clock = Stopwatch.StartNew();
 Random random = new Random();
 int drawn = -1;
 bool moving;
 int id, side = 180;
 double x, y, last = -10, heat, prev, beat;
 bool frozen, through, registered, cursorNear;
 string prefs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LittleBand2.settings");

 class Note {
  public MatrixTransform motion = new MatrixTransform();
  public TextBlock view;
  public double start, drift, originX;
  public int roleId;
  public bool active;
 }
 readonly Note[] notePool = new Note[NotePoolSize];
 int activeNotes;

 void InitNotePool() {
  if (notePool[0] != null) return;
  for (int i = 0; i < notePool.Length; i++) {
   var motion = new MatrixTransform();
   var view = new TextBlock {
    Text = "♪",
    FontFamily = symbolFont,
    FontWeight = FontWeights.Bold,
    IsHitTestVisible = false,
    Opacity = 0,
    Visibility = Visibility.Collapsed,
    FontSize = 30,
    RenderTransformOrigin = new Point(0.5, 0.5),
    RenderTransform = motion
   };
   panel.Children.Add(view);
   notePool[i] = new Note { motion = motion, view = view };
  }
 }

 void ClearNotes() {
  for (int i = 0; i < notePool.Length; i++) {
   var n = notePool[i];
   if (n != null && n.active) {
    n.active = false;
    n.view.Visibility = Visibility.Collapsed;
    n.view.Opacity = 0;
   }
  }
  activeNotes = 0;
 }

 static readonly string[] noteColors = { "#E30719","#E94D96","#003892","#F3C62F","#00C73E","#E5C700" };
 readonly bool[] secondNote = new bool[6];
 void SpawnNote(double t, int role = -1, double originX = double.NaN) {
  int r = role >= 0 ? role : id;
  for (int i = 0; i < notePool.Length; i++) {
   var n = notePool[i];
   if (n == null || n.active) continue;
   n.active = true;
   n.start = t;
   n.drift = random.NextDouble() - 0.5;
   n.roleId = r;
   n.originX = double.IsNaN(originX) ? side * 0.69 : originX;
   n.view.Text = random.Next(2) == 0 ? "♪" : "♫";
   n.view.Foreground = Ink(secondNote[r] && r==2 ? "#7EB8FF" :
    secondNote[r] && r==4 ? "#34CCFF" : noteColors[r]);
   secondNote[r] = !secondNote[r];
   n.view.Opacity = 0;
   n.view.Visibility = Visibility.Visible;
   activeNotes++;
   return;
  }
 }

 static double Clamp(double a) { return Math.Max(-1, Math.Min(1, a)); }
 static double ClampRange(double a, double lo, double hi) { return Math.Max(lo, Math.Min(hi, a)); }

 void GetDpiScale(out double sx, out double sy) {
  sx = 1; sy = 1;
  var src = PresentationSource.FromVisual(this);
  if (src != null && src.CompositionTarget != null) {
   var m = src.CompositionTarget.TransformToDevice;
   sx = m.M11; sy = m.M22;
   return;
  }
  IntPtr dc = GetDC(IntPtr.Zero);
  if (dc != IntPtr.Zero) {
   try {
    int dx = GetDeviceCaps(dc, 88), dy = GetDeviceCaps(dc, 90);
    if (dx > 0) sx = dx / 96.0;
    if (dy > 0) sy = dy / 96.0;
   } finally { ReleaseDC(IntPtr.Zero, dc); }
  }
 }

 Rect WorkAreaAt(double wx, double wy) {
  try {
   double sx, sy;
   GetDpiScale(out sx, out sy);
   var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(wx * sx), (int)(wy * sy)));
   var wa = screen.WorkingArea;
   return new Rect(wa.Left / sx, wa.Top / sy, wa.Width / sx, wa.Height / sy);
  } catch { return SystemParameters.WorkArea; }
 }

 void LoadPet(int r) {
  strumAt = phrase = singUntil = bellowsAt = -5;
  singEnv = bellowsPos = bellowsTarget = 0;
  activeEmote = Emote.None;
  id = r;
  if (full[r] == null) full[r] = ReadArt("pet" + r, 560);
  ClearNotes();
  if (trayMenu != null) RefreshTrayMenu();
  if(tray!=null) tray.Text = "小小乐队 · " + names[id];
  drawn = -1;
  pId = -1;
  Perform(clock.Elapsed.TotalSeconds, 0);
 }


 bool forceSleep;
 double lastInteract;
 readonly TextBlock[] zzzViews = new TextBlock[3];
 bool Sleeping {
  get {
   return !wide && !relaying && !dragging && !draggingEnsemble && !fileHover && !eatActive &&
    (dockMode == DockMode.Taskbar || dockMode == DockMode.Free) &&
    (forceSleep || (clock.Elapsed.TotalSeconds - lastInteract >= EffectiveSleepSeconds));
  }
 }
 void Wake(bool all = true) {
  AbortWalk();
  double now = clock.Elapsed.TotalSeconds;
  bool wasForced = forceSleep;
  forceSleep = false;
  lastInteract = now;
  lastActiveTime = now;
  if (wasForced && trayMenu != null) RefreshTrayMenu();
 }
 void ToggleSleep() {
  CancelScene();
  AbortWalk();
  if (forceSleep) { Wake(true); return; }
  if (wide || relaying) return;
  if (frozen) Pause();
  forceSleep = true;
  lastActiveTime = clock.Elapsed.TotalSeconds;
  if (ensembleCount > 1) {
   RenderEnsemble(lastActiveTime, 0, double.NaN, double.NaN);
  } else if (dockMode != DockMode.Taskbar && dockMode != DockMode.Free) {
   SetDockMode(DockMode.Taskbar);
  } else {
   UpdateDockVisual(0);
  }
  if (trayMenu != null) RefreshTrayMenu();
 }
 void UpdateSleepBubbles(double t) {
  bool show = Sleeping && !relaying && !dragging && ensembleCount == 1;
  if (!show) {
   for (int i = 0; i < 3; i++) {
    if (zzzViews[i] != null && zzzViews[i].Visibility != Visibility.Collapsed) {
     zzzViews[i].Visibility = Visibility.Collapsed;
     zzzViews[i].Opacity = 0;
    }
   }
   return;
  }
  double hx = Canvas.GetLeft(art) + art.Width * 0.62;
  double hy = Canvas.GetTop(art) + art.Height * (dockMode == DockMode.Free ? 0.14 : 0.22);
  for (int i = 0; i < 3; i++) {
   var v = zzzViews[i];
   if (v == null) continue;
   double cyc = ((t * 0.38 + i * 0.333) % 1.0 + 1.0) % 1.0;
   if (v.Visibility != Visibility.Visible) v.Visibility = Visibility.Visible;
   v.Opacity = Math.Sin(cyc * Math.PI) * 0.92;
   v.FontSize = Math.Max(10, side * (i == 1 ? 0.105 : 0.078) * (0.75 + 0.35 * cyc));
   Canvas.SetLeft(v, hx + side * (0.04 + 0.20 * cyc + 0.04 * Math.Sin(cyc * Math.PI * 2 + i)));
   Canvas.SetTop(v, hy - side * (0.04 + 0.36 * cyc));
  }
 }

 void Render(double dx, double dy, double dt) {
  double time = clock.Elapsed.TotalSeconds;
  Perform(time, dt);
  drawn = id;
  moving = time - last < 0.85 || singEnv > 0.004 || Math.Abs(bellowsPos) > 0.004 || Math.Abs(bellowsTarget) > 0.004;
  if (!relaying) {
   if (Sleeping) {
    double sbr = Math.Sin(BreathTime(time) * 1.25);
    double nod = Math.Sin(time * 0.85);
    turn.Angle = (dockMode == DockMode.Free ? 4.2 : 1.8) + 1.4 * nod;
    breath.ScaleX = 1.0 - 0.014 * sbr;
    breath.ScaleY = 1.0 + 0.018 * sbr;
    sway.X = 0;
    sway.Y = dockMode == DockMode.Free ? 1.5 * sbr : 0;
    return;
   }
   // Intact whole-image gentle breathing, sway, and cursor follow (ZERO component layering seams!)
   double br = Math.Sin(BreathTime(time) * 2.10);
   double gain = IsPeek ? .5 : 1;
   turn.Angle = soloIdle.lean + gain * (dx * teaseBoost * 3.2 + tilt + pat * direction * (headPat ? 5.2 : 3.2));
   breath.ScaleX = 1.0 - 0.010 * br + bounceScale * 0.022;
   breath.ScaleY = 1.0 + soloIdle.stretch + 0.012 * br - bounceScale * 0.018;
   // Let the body lean toward the cursor without sliding off its contact edge.
   bool lateral = dockMode == DockMode.PeekLeft || dockMode == DockMode.PeekRight;
   sway.X = lateral ? 0 : gain * teaseBoost * dx * side * .024;
   double taskLift = dockMode == DockMode.Taskbar ? -Math.Max(0, altitude) * side * .0036 : 0;
   sway.Y = lateral || dockMode == DockMode.Free ? gain * (dy * side * .010 - altitude * side * .0045) : taskLift;
   double rot = turn.Angle, shift = sway.X, lift = sway.Y;
   CompanionPose(null, time, ref rot, ref shift, ref lift);
   turn.Angle = rot; sway.X = shift; sway.Y = lift;
   if (IsPeek) {
    double reach = 1 + .045 * side * peekHover * Smooth5(peekProgress) / (lateral ? art.Width : art.Height);
    breath.ScaleX *= reach;
    breath.ScaleY *= reach;
   }
  }
 }

 void Hit(bool spawnNote) {
  CancelScene();
  double t = clock.Elapsed.TotalSeconds;
  AbortWalk();
  if (wide || frozen || t - last < 0.045) return;
  Wake(true);
  if (ensembleCount > 1 && seats.Count > 0) {
   for (int i = 0; i < seats.Count; i++) StrikeSeat(seats[i], t);
   last = t;
   lastActiveTime = t;
   lastInteract = t;
   Seat solo = seats[ensembleNoteCursor % seats.Count];
   if (sound) PlayRole(solo.id);
   if (spawnNote) {
    SpawnNote(t, solo.id, solo.cx - Canvas.GetLeft(panel));
    ensembleNoteCursor = (ensembleNoteCursor + 1) % seats.Count;
   }
   return;
  }
  Strike(t);
  if (sound) PlayRole(id);
  if (spawnNote) SpawnNote(t);
 }
 double strikePower = 1.0, singPower = 1.0;

 void Strike(double t, double strength = 1.0) {
  double p = ClampRange(strength, 0.20, 1.45);
  strikePower = p;
  singPower = p;
  if (id == 0) Strum(t, p);
  else if (id == 2) {
   if (t - bellowsAt >= 0.145) {
    double amp = 0.36 + 0.64 * Math.Min(1.20, p);
    bellowsDir = -bellowsDir;
    bellowsTarget = bellowsDir > 0 ? 1.0 * amp : -0.82 * amp;
    bellowsAt = t;
   }
  } else {
   // Singers keep mic smoothly lowered during continuous typing; mouth pulses with each syllable.
   singUntil = Math.Max(singUntil, t + 0.28 + 0.24 * p);
   if (t - phrase > 0.22) phrase = t;
  }

  double heatCap = Math.Min(1.0, 0.22 + 0.78 * p);
  heat = Math.Min(heatCap, heat + 0.08 + 0.20 * p);
  last = t;
  lastActiveTime = t;
  lastInteract = t;

 }

 IntPtr Input(IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled) {
  if (msg == WM_CLIPBOARDUPDATE && clipboardRegistered) ClipboardChanged();
  if (!dndHidden && msg == 0x0046 && lp != IntPtr.Zero && dockMode == DockMode.Taskbar &&
      !IsMenuOpen) {
   const int SWP_NOZORDER = 0x0004;
   // WINDOWPOS contains two handles and four ints before flags.
   int flags = Marshal.ReadInt32(lp, IntPtr.Size * 2 + 16);
   if ((flags & SWP_NOZORDER) == 0) {
    IntPtr after = Marshal.ReadIntPtr(lp, IntPtr.Size);
    if (after != HWND_TOPMOST && after != IntPtr.Zero)
     Marshal.WriteIntPtr(lp, IntPtr.Size, HWND_TOPMOST);
   }
  }
  if (msg == 255 && !frozen && !dndHidden) {
   uint len = 128;
   // x64 RAWINPUTHEADER = 24 bytes. Inspect only make/break flag, never key codes.
   if (GetRawInputData(lp, 0x10000003, buffer, ref len, 24) == 40 && Marshal.ReadInt32(buffer) == 1 && (Marshal.ReadInt16(buffer, 26) & 1) == 0)
    Hit(true);
  }
  return IntPtr.Zero;
 }

 sealed class IdleMotion {
  public double nextLeg, nextHabit, legAt = -10, habitAt = -10;
  public double swing, lean, stretch, lids, sign;
  public bool pull;
 }
 readonly IdleMotion soloIdle = new IdleMotion();
 bool idleAnimating;

 bool IdleAllowed {
  get { return !Sleeping && !forceSleep && !armed && !dragging && !draggingEnsemble &&
    !relaying && !fileHover && !eatActive && !wide; }
 }
 static double LegSwing(double u) {
  return Math.Sin(u * Math.PI) * Math.Sin(u * Math.PI * 5);
 }
 static double HabitBlink(double t) {
  return Ease(t / .08) * (1 - Ease((t - .11) / .11));
 }
 void UpdateIdle(IdleMotion m, Seat seat, double t, bool alt) {
  m.swing = m.lean = m.stretch = m.lids = 0;
  m.pull = false;
  double idle = t - lastInteract;
  if (!IdleAllowed || idle <= 2.5) {
   m.legAt = m.habitAt = -10;
   return;
  }
  int role = seat == null ? id : seat.id;
  if (dockMode == DockMode.Taskbar) {
   if (m.nextLeg == 0) m.nextLeg = lastInteract + 14 + random.NextDouble() * 12;
   if (t >= m.nextLeg) {
    m.legAt = t;
    m.nextLeg = t + 14 + random.NextDouble() * 12;
   }
   double u = (t - m.legAt) / 2.6;
   if (u >= 0 && u < 1) {
    idleAnimating = true;
    m.swing = LegSwing(u);
   }
  }
  double sleepAt = EffectiveSleepSeconds;
  double nod = (idle - (sleepAt - 60)) % 12;
  if (idle >= sleepAt - 60 && idle < sleepAt && nod < 3.2) {
   idleAnimating = true;
   double drop = Ease(nod / 2.6), snap = Ease((nod - 2.6) / .22);
   m.lids = .72 * drop * (1 - snap);
   m.lean = 8.5 * drop - 10.5 * snap + 2 * Ease((nod - 2.82) / .38);
   return;
  }
  if (idle <= 4) return;
  if (m.nextHabit == 0) m.nextHabit = lastInteract + 18 + random.NextDouble() * 16;
  if (t >= m.nextHabit) {
   m.nextHabit = t + 18 + random.NextDouble() * 16;
   m.habitAt = t;
   m.sign = random.Next(2) == 0 ? -1 : 1;
   if (role == 0 && !alt) {
    if (seat == null) Strum(t);
    else {
     seat.fromAngle = seat.angle;
     seat.goalAngle = seat.goalAngle > 0 ? -13.5 : 14.5;
     seat.strumAt = t;
    }
   }
  }
  double f = t - m.habitAt;
  if (f < 0 || f >= (role < 2 ? 1.2 : role == 2 ? 1.6 : 1.9)) return;
  idleAnimating = true;
  if (role == 0 || role == 1) {
   if (role == 1 || alt) m.lean = (role == 1 ? 4.5 : 3) * Math.Sin(f * Math.PI * 4 / 1.2);
  } else if (role == 2) {
   if (alt) m.stretch = .035 * Math.Sin(Math.PI * f / 1.6);
   else m.pull = f < .7;
  } else {
   m.lean = m.sign * 7 * Ease(f / .25) * (1 - Ease((f - 1.65) / .25));
   m.lids = HabitBlink(f - .43) + HabitBlink(f - .75);
  }
 }

 void Tick() {
  idleAnimating = false;
  double t = clock.Elapsed.TotalSeconds, dt = Math.Min(0.08, Math.Max(0.001, t - prev));
  if (musicLevel > 0.004) {
   musicPhase += dt * (4.5 + 7.5 * musicLevel);
   if (musicPhase > Math.PI * 200) musicPhase -= Math.PI * 200;
  }
  System.Drawing.Point pt;
  GetCursorPos(out pt);
  double sx, sy;
  GetDpiScale(out sx, out sy);
  double curX = pt.X / sx, curY = pt.Y / sy;
  if (TickWalk(t)) {
   CheckWalkStroke(curX-Left,curY-Top,t);
   prev=t;
   return;
  }
  TrackMouseTease(curX - Left, curY - Top, t, dt);
  if (ensembleCount > 1 && seats.Count > 0) {
   prev = t;
   if (armed || draggingEnsemble) {
    if (Mouse.LeftButton != MouseButtonState.Pressed) {
     bool tap = armed && !draggingEnsemble;
     EndDragLift(true);
     if (tap) {
      var mp = Mouse.GetPosition(this);
      TouchSeat(SeatAtX(mp.X), mp.X, mp.Y, true);
     }
    } else {
     TryDragEnsemble(t);
    }
   }
   UpdateSleepBubbles(t);
   RenderEnsemble(t, dt, curX - Left, curY - Top);
   DrawFood(t);
   UpdateNotes(t);
   return;
  }
  TickMate(t, dt, curX, curY);
 }
 void UpdateNotes(double t) {
  for (int i = 0; i < notePool.Length; i++) {
   var n = notePool[i];
   if (!n.active) continue;
   double f = (t - n.start) / 1.18;
   if (f >= 1) {
    n.active = false;
    n.view.Visibility = Visibility.Collapsed;
    n.view.Opacity = 0;
    activeNotes--;
    continue;
   }
   double scale = side * (0.082 + 0.042 * Math.Sin(f * Math.PI)) / 30;
   var matrix = Matrix.Identity;
   matrix.Scale(scale, scale);
   matrix.Rotate(n.drift * 40 * Math.Sin(f * Math.PI));
   matrix.Translate(n.originX + side * ((n.roleId == 4 ? -1 : 1) * (0.20 + 0.28 * f + 0.07 * Math.Sin(f * 6)) + n.drift * 0.25 * f),
                    side * ((n.roleId == 0 || n.roleId == 2 ? 0.80 : 0.60) - 0.58 * f));
   n.motion.Matrix = matrix;
   n.view.Opacity = Ease(f / 0.10) * Ease((1 - f) / 0.36);
  }
 }
 void TickMate(double t,double dt,double curX,double curY) {
  prev = t;
  if (armed || dragging) {
   if (Mouse.LeftButton != MouseButtonState.Pressed) {
    bool tap = armed && !dragging;
    EndDragLift(true);
    if (tap) Touch(Mouse.GetPosition(panel),true);
   }
   else TryLift(t, dt);
  }
  heat = Math.Max(0, heat - dt * 1.25);

  UpdateIdle(soloIdle, null, t, (LiveSit && UseAltSit(id, WantRight(id,0,1))) ||
   UseFormArt(id) || AccessoryForRole(id) == AccessoryMode.Animal);
  // Smooth continuous singing mic-lower & accordion bellows envelopes
  double singTarget = (id != 0 && id != 2 && t < singUntil) ? 1.0 : 0.0;
  double singRate = singTarget > singEnv ? 14.0 : 6.2;
  singEnv += (singTarget - singEnv) * (1 - Math.Exp(-dt * singRate));
  if (singEnv < 0.002 && singTarget == 0) singEnv = 0;

  if (id == 2) {
   if (t - bellowsAt > 0.42) bellowsTarget = soloIdle.pull ? .45 : 0;
   double bRate = bellowsTarget == 0 ? 6.5 : 15.5;
   bellowsPos += (bellowsTarget - bellowsPos) * (1 - Math.Exp(-dt * bRate));
   if (Math.Abs(bellowsPos) < 0.003 && bellowsTarget == 0) bellowsPos = 0;
  } else {
   bellowsPos = bellowsTarget = 0;
  }

  var pos = new Point(curX - Left, curY - Top);
  double follow = 1 - Math.Exp(-dt * 12);
  if (!dragging) {
  UpdateDockVisual(dt);
  React(new Point(pos.X - Canvas.GetLeft(panel), pos.Y - 0.65 * side), t);
  x += (Clamp((pos.X - Width * 0.5) / 115) - x) * follow;
  y += (Clamp((pos.Y - side * 1.26) / 95) - y) * follow;

  beat += dt * (11 + heat * 18);
  double amp = Math.Exp(-4.6 * (t - last));
  double gLevel = musicReact && !forceSleep ? musicLevel : 0;
  double targetTilt = amp * Math.Sin((t - last) * 18) * (1.8 * strikePower) + heat * 1.05 * Math.Sin(beat) + gLevel * 3.6 * Math.Sin(musicPhase);
  double targetAlt = 1.5 * Math.Sin(BreathTime(t) * 2.1) + amp * (6.2 * strikePower) + heat * 1.8 * Math.Cos(beat) + gLevel * 4.5 * Math.Abs(Math.Sin(musicPhase));
  tilt += (targetTilt - tilt) * (1 - Math.Exp(-dt * 20));
  altitude += (targetAlt - altitude) * (1 - Math.Exp(-dt * 18));
  double targetBounce = amp * (1.05 * strikePower) + heat * 0.32 * Math.Abs(Math.Sin(beat * 0.5)) + gLevel * 0.45 * Math.Abs(Math.Sin(musicPhase));
  bounceScale += (targetBounce - bounceScale) * (1 - Math.Exp(-dt * 22));

  Render(x, y, dt);
  }
  UpdateSleepBubbles(t);
  DrawFood(t);
  UpdateNotes(t);
 }

 bool relaying;
 // Soft sparkle instead of a musical note during shoulder-tap relay (notes are strictly typing-only)
 TextBlock relay = new TextBlock { Text = "✦", FontFamily = symbolFont, Foreground = Brushes.Gold, FontWeight = FontWeights.Bold, IsHitTestVisible = false, Visibility = Visibility.Hidden };
 double swap = -10;
 int pending = -1;

 void Switch(int r) {
  CancelScene();
  HidePreview();
  Wake(true);
  if(ensembleCount>1) {
   Seat s = SeatByRole(r);
   if(s != null) CheerSeat(s);
   else { LoadPet(r); SetEnsemble(ensembleCount); }
   return;
  }
  EndDragLift(true); HideFood();
  if (frozen) Pause();
  if (relaying) { pending = r; return; }
  if (r == id) { Hit(false); return; }
  if (Width < side * 4.4) ResizePet(side);
  relayStartAngle = turn.Angle;
  relayStartSwayX = sway.X / side;
  relayStartSwayY = sway.Y / side;
  relayWorkArea = DockWork();
  patGlyph.Opacity = twinkle.Opacity = 0;
  twinkle.Visibility = Visibility.Collapsed;
  relayShifted = dockMode != DockMode.Free || Top < relayWorkArea.Top;
  if (relayShifted) {
   preRelayLeft = Left; preRelayTop = Top;
   double margin = Math.Min(Width / 2, relayWorkArea.Width / 2);
   Left = ClampRange(Left + Width / 2, relayWorkArea.Left + margin, relayWorkArea.Right - margin) - Width / 2;
   Top = dockMode == DockMode.Taskbar ? relayWorkArea.Bottom - 1.90 * side :
    ClampRange(Top, relayWorkArea.Top, relayWorkArea.Bottom - Height);
  }
  Expand(true);
  relaying = true;
  UpdateDockVisual(0);
  leaving = id;
  art.BeginAnimation(UIElement.OpacityProperty, null);
  art.Opacity = 0;
  phrase = strumAt = -5;
  singUntil = -5;
  singEnv = 0; bellowsPos = bellowsTarget = 0; bellowsAt = -5; bellowsDir = 1;
  goalAngle = angle = 0;
  LoadPet(r);
  Render(0, 0, 0);
  swap = clock.Elapsed.TotalSeconds;
  relay.Visibility = Visibility.Visible;
  Change(0);
 }

 void Relay() {
  double t = (clock.Elapsed.TotalSeconds - swap) / Duration;
  if (t >= 1) {
   if (relaying) {
    Expand(false);
    relaying = false;
    if (relayShifted) { Left = preRelayLeft; Top = preRelayTop; relayShifted = false; }
    ApplyDockPosition(dockMode, false);
    UpdateDockVisual(.001);
    visitor.Opacity = 0;
    visitor.Visibility = Visibility.Collapsed;
    art.Opacity = 1;
    if (IsLoaded && dockMode == DockMode.Taskbar)
     art.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(
      0, 1, TimeSpan.FromMilliseconds(180)) { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop });
    // Reset motion state so returning to Tick() never jerks to stale pre-relay pose
    x = y = tilt = altitude = bounceScale = heat = 0;
    last = -10;
    prev = clock.Elapsed.TotalSeconds;
    lastActiveTime = prev;
    relay.Visibility = Visibility.Hidden;
    turn.Angle = 0; sway.X = 0; sway.Y = 0; breath.ScaleX = breath.ScaleY = 1;
    Perform(prev, 0);
    drawn = id;
    if (pending >= 0) { int r = pending; pending = -1; Switch(r); }
   }
   return;
  }
  Change(t);
 }

 static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

 void Props() {
  patGlyph.IsHitTestVisible = twinkle.IsHitTestVisible = false;
  patGlyph.Opacity = twinkle.Opacity = 0;
  twinkle.Visibility = Visibility.Collapsed;
  visitor.Source = new DrawingImage(stageGroup);
  visitor.Visibility = Visibility.Collapsed;
  panel.Children.Add(visitor);
  Panel.SetZIndex(relay, 2);
  panel.Children.Add(patGlyph);
  panel.Children.Add(twinkle);
  string[] zGlyphs = { "z", "Z", "z" };
  double[] zSizes = { 13, 18, 12 };
  for (int i = 0; i < 3; i++) {
   zzzViews[i] = new TextBlock {
    Text = zGlyphs[i], FontFamily = uiFont, FontWeight = FontWeights.Bold,
    FontSize = zSizes[i], Foreground = Ink("#8B69C8"),
    IsHitTestVisible = false, Opacity = 0, Visibility = Visibility.Collapsed
   };
   Panel.SetZIndex(zzzViews[i], 3);
   panel.Children.Add(zzzViews[i]);
  }
 }

 void Pause() {
  CancelScene();
  AbortWalk();
  HidePreview();
  EndDragLift(true); HideFood();
  frozen = !frozen;
  if (trayMenu != null) RefreshTrayMenu();
  if (frozen) { EndFrames(); clock.Stop(); }
  else { clock.Start(); prev = clock.Elapsed.TotalSeconds; lastActiveTime = prev; if (!dndHidden) CompositionTarget.Rendering += DrawFrame; }
 }

 void ResizePet(int size) {
  AbortWalk();
  if (wide) return;
  Rect work = DockWork();
  double mid = Left + Width / 2, bottom = Top + Height;
  side = Math.Max(100, Math.Min(360, size));
  if (ensembleCount > 1 && seats.Count > 0) {
   ArrangeEnsemble(false);
   RenderEnsemble(clock.Elapsed.TotalSeconds, 0, double.NaN, double.NaN);
   if (trayMenu != null) RefreshTrayMenu();
   return;
  }
  Width = side * 4.4;
  Height = side * 2;
  Canvas.SetLeft(panel, Width/2 - .74*side);
  Canvas.SetTop(panel, side * 0.65);
  art.Width = art.Height = side;
  Canvas.SetLeft(art, side * 0.24);
  Canvas.SetTop(art, side * 0.25);
  art.RenderTransformOrigin = new Point(0.5, 0.90);
  Left = mid - Width / 2;
  Top = bottom - Height;
  artHost.Width = artHost.Height = side;
  ApplyDockPosition(dockMode, false, work);
  UpdateDockVisual(0);
  if (trayMenu != null) RefreshTrayMenu();
 }

 enum FacingMode { Smart = 0, Left = 1, Right = 2 }
 FacingMode facingMode = FacingMode.Smart;
 static FacingMode ReadFacing(string[] lines) {
  int value;
  return lines.Length >= 9 && int.TryParse(lines[8], out value) && value >= 0 && value <= 2
   ? (FacingMode)value : FacingMode.Smart;
 }
 readonly FacingMode[] memberFacing = new FacingMode[6];
 static void ReadMemberFacing(string[] lines, FacingMode[] target) {
  Array.Clear(target,0,target.Length);
  if (lines.Length <= 16) return;
  string[] values = lines[16].Split(',');
  if (values.Length != 6) return;
  for (int i=0; i<6; i++) {
   int value;
   if (int.TryParse(values[i],out value) && value >= 0 && value <= 2)
    target[i] = (FacingMode)value;
  }
 }
 bool HasCustomFacing() { return Array.Exists(memberFacing,m => m != FacingMode.Smart); }
 void SetGlobalFacing(FacingMode mode) {
  facingMode = mode;
  Array.Clear(memberFacing,0,6);
  RefreshFacingVisuals();
  Save();
  RefreshTrayMenu();
 }
 int FacingSeat(int roleId) {
  if (ensembleCount <= 1) return 0;
  Seat seat = SeatByRole(roleId);
  return seat == null ? Math.Max(0,Array.IndexOf(order,roleId)) : seats.IndexOf(seat);
 }
 void ToggleMemberFacing(int roleId) {
  memberFacing[roleId] = WantRight(roleId,FacingSeat(roleId),ensembleCount) ? FacingMode.Left : FacingMode.Right;
  RefreshFacingVisuals();
  Save();
  RefreshTrayMenu();
 }
 void RefreshFacingVisuals() {
  pId = -1;
  if (ensembleCount > 1) RenderEnsemble(clock.Elapsed.TotalSeconds,0,double.NaN,double.NaN);
  else if (!wide) Perform(clock.Elapsed.TotalSeconds,0);
  art.InvalidateVisual();
 }
 bool WantRight(int roleId, int seat, int count, bool? soloSmartRight = null) {
  if (roleId >= 0 && roleId < 6 && memberFacing[roleId] != FacingMode.Smart)
   return memberFacing[roleId] == FacingMode.Right;
  if (facingMode != FacingMode.Smart) return facingMode == FacingMode.Right;
  if (count > 1) return seat < count / 2;
  if (soloSmartRight.HasValue) return soloSmartRight.Value;
  Rect work = DockWork();
  return Left + Width / 2 < work.Left + work.Width / 2;
 }
 enum DockMode { Free = 0, Taskbar = 1, PeekLeft = 2, PeekRight = 3, PeekTop = 4 }
 DockMode dockMode = DockMode.Taskbar;
 readonly Canvas artHost = new Canvas();
 readonly TransformGroup basePose = new TransformGroup();
 readonly TranslateTransform dockSlide = new TranslateTransform();
 readonly RectangleGeometry dockClip = new RectangleGeometry();
 double peekProgress, peekHover, preRelayLeft, preRelayTop;
 bool relayShifted;

 bool IsPeek { get { return dockMode >= DockMode.PeekLeft; } }
 double PeekTarget { get { return IsPeek && !relaying ? 1 : 0; } }
 Rect DockWork() { return WorkAreaAt(Left + Width / 2, Top + side * 1.28); }

 // Maximum continuous alpha > 127 across role zero's hair, in source pixels.
 double DockWidth(DockMode mode) {
  double head = side * 707.0 / 1254;
  if (mode == DockMode.Taskbar) return head * 1024 / 495;
  if (mode == DockMode.PeekTop) return head * 1024 / 731;
  return head * 768 / (mode == DockMode.PeekLeft ? 629 : 615);
 }
 double SeatY { get { return side * 1.46; } }
 void ApplyDockPosition(DockMode mode, bool resetX, Rect? area = null) {
  if (wide) return;
  Rect w = area ?? DockWork();
  double x,y;
  DockPoint(mode,w,resetX ? w.Right-side*.6 : Left+Width/2,Top+1.40*side,out x,out y);
  Left=x; Top=y;
 }

 void DockPoint(DockMode mode, Rect w, double cx, double cy, out double x, out double y) {
  double half=mode==DockMode.Free ? side*.5 : DockWidth(mode)/2;
  if(mode==DockMode.PeekLeft || mode==DockMode.PeekRight) {
   double h=DockWidth(mode)*4.0/3;
   cx=mode==DockMode.PeekLeft ? w.Left+half : w.Right-half;
   cy=w.Height<h ? w.Top+w.Height/2 : ClampRange(cy,w.Top+h/2,w.Bottom-h/2);
   y=cy-1.40*side;
  } else {
   cx=ClampRange(cx,w.Left+half,w.Right-half);
   y=mode==DockMode.Taskbar ? w.Bottom-SeatY :
     mode==DockMode.PeekTop ? w.Top-side*.90 : ClampRange(Top,w.Top-side*.84,w.Bottom-side*1.90);
  }
  x=cx-Width/2;
 }

 DockMode PredictSnap(double px,double py,Rect w,out double snapLeft,out double snapTop) {
  double cx=Left+Width/2;
  DockMode mode=Top+.90*side<w.Top+.20*side || py<=w.Top+34 ? DockMode.PeekTop :
   cx<w.Left+.28*side || px<=w.Left+34 ? DockMode.PeekLeft :
   cx>w.Right-.28*side || px>=w.Right-34 ? DockMode.PeekRight :
   Top+1.90*side>=w.Bottom-.24*side || py>=w.Bottom-.55*side ? DockMode.Taskbar : DockMode.Free;
  DockPoint(mode,w,mode==DockMode.Free ? cx : px,py,out snapLeft,out snapTop);
  return mode;
 }

 bool NeedsTaskbarRaise() {
  if ((GetWindowLong(hwnd, -20) & 0x0008) == 0) return true;
  IntPtr cur = hwnd;
  for (int i = 0; i < 256; i++) {
   cur = GetWindow(cur, GW_HWNDPREV);
   if (cur == IntPtr.Zero) break;
   int length = GetClassName(cur, windowClass, windowClass.Capacity);
   if ((length == 13 && windowClass.ToString() == "Shell_TrayWnd") ||
       (length == 22 && windowClass.ToString() == "Shell_SecondaryTrayWnd")) return true;
  }
  return false;
 }

 void EnsureAboveTaskbar() {
  if (dndHidden || IsMenuOpen) return;
  if (hwnd == IntPtr.Zero || !IsVisible || dockMode != DockMode.Taskbar || chooser != null || trayMenu != null) return;
  if (NeedsTaskbarRaise())
   SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
 }

 void Home() { if (ensembleCount > 1) { ArrangeEnsemble(true); Save(); return; } SetDockMode(DockMode.Taskbar, true); }

 void SetDockMode(DockMode mode, bool resetX = false, Rect? area = null) {
  AbortWalk();
  if (ensembleCount > 1 && mode != DockMode.Taskbar) SetEnsemble(1, false);
  if (mode != dockMode) peekProgress = peekHover = 0;
  dockMode = mode;
  if (mode != DockMode.Taskbar && mode != DockMode.Free) Wake(true);
  ApplyDockPosition(mode, resetX, area);
  lastActiveTime = clock.Elapsed.TotalSeconds;
  UpdateDockVisual(!IsLoaded || frozen ? 0 : .001);
  if (trayMenu != null) RefreshTrayMenu();
  if (mode == DockMode.Taskbar) EnsureAboveTaskbar();
  Save();
 }


 void ToggleDock(DockMode mode) {
  if (mode == dockMode && mode != DockMode.Taskbar)
   mode = DockMode.Free;
  SetDockMode(mode);
 }

 void SnapAfterDrag() {
  double sx, sy;
  GetDpiScale(out sx, out sy);
  var q = Forms.Cursor.Position;
  double px = q.X / sx, py = q.Y / sy;
  Rect w = WorkAreaAt(px, py);
  double x,y;
  DockMode mode=PredictSnap(px,py,w,out x,out y);
  Left=x; Top=y;
  SetDockMode(mode,false,w);
 }

 SnapWindow preview;
 void HidePreview() {
  SnapWindow win = preview;
  if (win != null && win.IsVisible) win.Hide();
 }

 sealed class SnapWindow : Window {
  internal readonly SnapCanvas surface=new SnapCanvas();
  internal IntPtr handle;
  internal SnapWindow() {
   WindowStyle=WindowStyle.None; AllowsTransparency=true; Background=Brushes.Transparent;
   Topmost=true; ShowActivated=ShowInTaskbar=IsHitTestVisible=false;
   ResizeMode=ResizeMode.NoResize; Content=surface;
   SourceInitialized+=delegate {
    handle=new WindowInteropHelper(this).Handle;
    SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x08000020);
   };
  }
 }

 sealed class SnapCanvas : Canvas {
  readonly Image ghost=new Image { Opacity=.48 };
  readonly Border line=new Border { CornerRadius=new CornerRadius(2), Opacity=.88,
   Background=new SolidColorBrush(Color.FromRgb(158,108,230)),
   Effect=new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth=0,BlurRadius=7,Opacity=.65,Color=Color.FromRgb(158,108,230) } };
  readonly TextBlock caption=new TextBlock { FontSize=11,FontWeight=FontWeights.SemiBold,
   Foreground=new SolidColorBrush(Color.FromRgb(110,66,184)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center };
  readonly Border pill=new Border { Width=68,Height=24,CornerRadius=new CornerRadius(12),
   Background=new SolidColorBrush(Color.FromRgb(255,253,252)),BorderThickness=new Thickness(1),
   BorderBrush=new SolidColorBrush(Color.FromRgb(201,179,232)) };
  internal SnapCanvas() {
   RenderOptions.SetBitmapScalingMode(ghost,BitmapScalingMode.HighQuality);
   pill.Child=caption;
   Children.Add(ghost); Children.Add(line); Children.Add(pill);
  }
  ImageSource lastSource;
  Rect lastLocal;
  double lastWidth;
  internal Rect Place(Band pet,DockMode mode,Rect work,double x,double y) {
   bool bar=mode==DockMode.Taskbar, top=mode==DockMode.PeekTop, left=mode==DockMode.PeekLeft;
   double w=pet.DockWidth(mode),h=w*(bar ? 1.25 : top ? .75 : 4.0/3);
   double gx=x+pet.Width/2-w/2,gy=y+(bar ? pet.SeatY-h*845/1280 : top ? .90*pet.side : 1.40*pet.side-h/2);
   double lx=bar||top ? gx+(w-pill.Width)/2 : left ? gx+w+6 : gx-pill.Width-6;
   double ly=bar ? gy-pill.Height-6 : top ? gy+h+6 : gy+(h-pill.Height)/2;
   lx=ClampRange(lx,work.Left+3,work.Right-pill.Width-3);
   ly=ClampRange(ly,work.Top+3,work.Bottom-pill.Height-3);
   Rect bounds=new Rect(gx,gy,w,h);
   bounds.Union(new Rect(lx,ly,pill.Width,pill.Height));
   bounds.Inflate(5,5);
   int r=pet.id;
   bool alt=bar && UseAltSit(r,pet.WantRight(r,pet.FacingSeat(r),pet.ensembleCount,
    x+pet.Width/2 < work.Left+work.Width/2));
   ImageSource source=bar ? pet.TaskbarSprite(r,alt)
    : top ? pet.peekTopArt[r] : left ? pet.peekLeftArt[r] : pet.peekRightArt[r];
   Rect local=new Rect(gx-bounds.X,gy-bounds.Y,lx-bounds.X,ly-bounds.Y);
   if(lastSource==source && lastWidth==w && lastLocal==local) return bounds;
   lastSource=source; lastWidth=w; lastLocal=local;
   Width=bounds.Width; Height=bounds.Height;
   gx-=bounds.X; gy-=bounds.Y;
   ghost.Source=source;
   ghost.Width=w; ghost.Height=h;
   SetLeft(ghost,gx); SetTop(ghost,gy);
   line.Width=bar||top ? w*.72 : 4;
   line.Height=bar||top ? 4 : h*.68;
   SetLeft(line,gx+(bar||top ? w*.14 : left ? 0 : w-4));
   SetTop(line,gy+(bar ? h*845/1280 : top ? 0 : h*.16));
   caption.Text=bar ? "坐这里" : top ? "顶缘探头" : left ? "左缘探头" : "右缘探头";
   SetLeft(pill,lx-bounds.X); SetTop(pill,ly-bounds.Y);
   return bounds;
  }
 }

 void PreviewSnap(double px,double py,Rect work) {
  double x,y;
  DockMode mode=PredictSnap(px,py,work,out x,out y);
  if(mode==DockMode.Free || IsMenuOpen) { HidePreview(); return; }
  SnapWindow win=preview ?? (preview=new SnapWindow());
  Rect rect=win.surface.Place(this,mode,work,x,y);
  if(win.Width!=rect.Width) win.Width=rect.Width;
  if(win.Height!=rect.Height) win.Height=rect.Height;
  if(win.Left!=rect.X) win.Left=rect.X;
  if(win.Top!=rect.Y) win.Top=rect.Y;
  if(!win.IsVisible) win.Show();
  if(mode==DockMode.Taskbar)
   SetWindowPos(win.handle,HWND_TOPMOST,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOOWNERZORDER);
 }

 void UpdateDockVisual(double dt) {
  if (frameIsSit != LiveSit) Perform(clock.Elapsed.TotalSeconds, 0);
  dockSlide.X = dockSlide.Y = 0;
  if (relaying || dockMode == DockMode.Free) {
   peekProgress = peekHover = 0;
   if (artHost.Clip != null) artHost.Clip = null;
   if (art.Source != frame) art.Source = frame;
   var freeOrg = new Point(.5, .90);
   if (art.RenderTransformOrigin != freeOrg) art.RenderTransformOrigin = freeOrg;
   if (art.Width != side) art.Width = side;
   if (art.Height != side) art.Height = side;
   double fx = .24 * side, fy = .25 * side;
   if (Canvas.GetLeft(art) != fx) Canvas.SetLeft(art, fx);
   if (Canvas.GetTop(art) != fy) Canvas.SetTop(art, fy);
   return;
  }
  bool top = dockMode == DockMode.PeekTop, left = dockMode == DockMode.PeekLeft;
  ImageSource wantSrc = LiveSit ? (ImageSource)frame :
   (dockMode == DockMode.Taskbar && Sleeping && sleepArt[id] != null) ? (ImageSource)sleepArt[id] :
   top ? peekTopArt[id] : left ? peekLeftArt[id] : IsPeek ? peekRightArt[id] : sitBar[id];
  if (art.Source != wantSrc) art.Source = wantSrc;
  double w = DockWidth(dockMode), h = w * (top ? .75 : IsPeek ? 4.0 / 3 : 1.25);
  if (art.Width != w) art.Width = w;
  if (art.Height != h) art.Height = h;
  double ax = .74 * side - w / 2, ay = SeatY - .65 * side - h * 845 / 1280;
  if (!IsPeek) {
   var sitOrg = new Point(.5, 845.0 / 1280);
   if (art.RenderTransformOrigin != sitOrg) art.RenderTransformOrigin = sitOrg;
   sway.Y = 0;
   if (artHost.Clip != null) artHost.Clip = null;
  }
  if (IsPeek) {
   peekProgress += (1 - peekProgress) * (dt <= 0 ? 1 : 1 - Math.Exp(-11 * dt));
   peekHover += ((cursorNear ? 1 : 0) - peekHover) * (dt <= 0 ? 1 : 1 - Math.Exp(-10 * dt));
   double p = Smooth5(peekProgress);
   double slide = (p - 1) * (top ? h : w);
   ay = top ? .25 * side : .75 * side - h / 2;
   dockClip.Rect = top ? new Rect(-side, ay, 4 * side, 3 * side) :
    new Rect(left ? ax : ax + w - 3 * side, -side, 3 * side, 4 * side);
   if (artHost.Clip != dockClip) artHost.Clip = dockClip;
   if (top) { dockSlide.Y = slide; sway.Y = 0; }
   else { dockSlide.X = left ? slide : -slide; sway.X = 0; }
   var peekOrg = top ? new Point(.5, 0) : new Point(left ? 0 : 1, .5);
   if (art.RenderTransformOrigin != peekOrg) art.RenderTransformOrigin = peekOrg;
  }
  if (Canvas.GetLeft(art) != ax) Canvas.SetLeft(art, ax);
  if (Canvas.GetTop(art) != ay) Canvas.SetTop(art, ay);
 }

 void Save() {
  if (measuring) return;
  try {
   File.WriteAllLines(prefs, new[] {
    id.ToString(),
    side.ToString(),
    ((int)((relayShifted ? preRelayLeft : Left) + Width / 2 - side * 0.74)).ToString(),
    ((int)((relayShifted ? preRelayTop : Top) + side * 0.65)).ToString(),
    sound ? "1" : "0",
    string.Join(",", Array.ConvertAll(order, v => v.ToString())),
    ((int)dockMode).ToString(), ensembleCount.ToString(), ((int)facingMode).ToString(),
    musicReact ? "1" : "0", dndAuto ? "1" : "0",
    string.Join(",", affection), ((int)accessoryMode).ToString(), walkEnabled ? "1" : "0",
    sedentaryEnabled ? "1" : "0", nowPlayingEnabled ? "1" : "0",
    string.Join(",", Array.ConvertAll(memberFacing, m => ((int)m).ToString()))
   });
  } catch (IOException) { }
  catch (UnauthorizedAccessException) { }
 }


 void ToggleThrough() {
  SetThrough(!through);
 }
 void SetThrough(bool on) {
  const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20;
  through = on;
  if (hwnd != IntPtr.Zero) {
   int style = GetWindowLong(hwnd, GWL_EXSTYLE);
   SetWindowLong(hwnd, GWL_EXSTYLE, (through || dndHidden) ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT);
  }
  if (trayMenu != null) RefreshTrayMenu();
 }

 bool armed;
 System.Drawing.Point dragStart;

 void BindMouse() {
  PreviewMouseDown += delegate { if(sceneA>=0) CancelScene(); AbortWalk(); };
  MouseLeftButtonDown += (s, e) => {
   if (ConsumeFive(e.GetPosition(this))) { e.Handled=true; return; }
   CancelScene();
   Wake(false);
   if (e.ClickCount == 2) { EndDragLift(true); EnsembleDoubleClick(); return; }
   if (wide || frozen) return;
   dragStart = Forms.Cursor.Position;
   dragEnsembleStartLeft = Left;
   double sx, sy; GetDpiScale(out sx, out sy);
   dragEnsembleStartScreenX = dragStart.X / sx;
   pressedAt = clock.Elapsed.TotalSeconds;
   armed = CaptureMouse();
  };
  MouseLeftButtonUp += (s,e) => {
   bool tap = armed && !dragging && !draggingEnsemble;
   EndDragLift(true);
   if (tap) {
    if (ensembleCount > 1 && seats.Count > 0) {
     var mp = e.GetPosition(this);
     TouchSeat(SeatAtX(mp.X), mp.X, mp.Y, true);
    } else Touch(e.GetPosition(panel), true);
   }
  };
  LostMouseCapture += delegate { EndDragLift(true); };
  MouseMove += (s,e) => {
   if (armed && e.LeftButton == MouseButtonState.Pressed) {
    if (ensembleCount > 1) TryDragEnsemble(clock.Elapsed.TotalSeconds);
    else TryLift(clock.Elapsed.TotalSeconds, 0);
   }
  };
  MouseRightButtonUp += (s, e) => {
   if (dragging || draggingEnsemble) return;
   e.Handled = true;
   ShowTrayMenu();
  };
  MouseWheel += (s, e) => { if (!dragging && !draggingEnsemble) ResizePet(side + Math.Sign(e.Delta) * 20); };
 }
 void Setup() {
  tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
  tray.ContextMenuStrip = null;
  tray.MouseUp += (s, e) => {
   if (e.Button == Forms.MouseButtons.Right) Dispatcher.BeginInvoke((Action)ShowTrayMenu);
  };
  tray.DoubleClick += delegate { Home(); if (through) ToggleThrough(); };
  tray.Visible = true;

  BindMouse();
  Closed += delegate {
   HidePreview();
   if(preview!=null) { preview.Close(); preview=null; }
   if (zGuard != null) zGuard.Stop();
   if (trayReorderHook != IntPtr.Zero) {
    UnhookWinEvent(trayReorderHook);
    trayReorderHook = IntPtr.Zero;
   }
   if (clipboardRegistered) RemoveClipboardFormatListener(hwnd);
   hwnd = IntPtr.Zero;
   CloseUtilities();
   if (trayMenu != null) trayMenu.Close();
   if (chooser != null) chooser.Close();
   if (fgHook != IntPtr.Zero) {
    UnhookWinEvent(fgHook);
    fgHook = IntPtr.Zero;
   }
   EndFrames();
   Expand(false);
   if (hwndSource != null) { hwndSource.RemoveHook(Input); hwndSource = null; }
   Save();
   DisposeAudio();
   tray.Visible = false;
   tray.Dispose();
   Marshal.FreeHGlobal(buffer);
  };
 }

 Band(bool test) {
  art = new PetImage(this);
  buffer=Marshal.AllocHGlobal(128);
  tray=new Forms.NotifyIcon();
  AllowDrop = true;
  Title = "小小乐队";
  RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
  RenderOptions.SetBitmapScalingMode(visitor,BitmapScalingMode.HighQuality);
  WindowStyle = WindowStyle.None;
  AllowsTransparency = true;
  Background = Brushes.Transparent;
  Topmost = true;
  ShowActivated = false;
  ShowInTaskbar = false;
  ResizeMode = ResizeMode.NoResize;

  basePose.Children.Add(breath);
  basePose.Children.Add(turn);
  basePose.Children.Add(sway);
  basePose.Children.Add(dockSlide);
  art.RenderTransform = basePose;
  frame = new DrawingImage(live);
  Content = root;
  InitFeatures();
  InitCompanion();
  InitEnsembleSurface();
  root.Children.Add(panel);
  art.Source = frame;
  artHost.Children.Add(art);
  panel.Children.Add(artHost);
  panel.Children.Add(relay);
  Props();
  InitFood();

  Left = Top = 0; Width = Height = 1;
  ResizePet(side);
  ApplyDockPosition(dockMode, true);
  if (test) { InitStageResources(); InitNotePool(); return; }
  if (measuring) { LoadPet(2); BeginFrames(); Closed += delegate { EndFrames(); }; return; }
  Load636();
  Setup();
  int restore=1;
  bool hasSavedPosition=false;
  double savedMidX=0;
  try {
   if (File.Exists(prefs)) {
    string[] lines = File.ReadAllLines(prefs);
    ReadFeaturePrefs(lines);
    ReadCompanionPrefs(lines);
    restore=ReadCount(lines);
    facingMode = ReadFacing(lines);
    ReadMemberFacing(lines,memberFacing);
    if (lines.Length >= 4) {
     int r = int.Parse(lines[0]), sz = int.Parse(lines[1]), px = int.Parse(lines[2]), py = int.Parse(lines[3]);
     if (r >= 0 && r < 6) {
      id = r;
      ResizePet(sz);
      savedMidX = px + side * 0.74;
      hasSavedPosition = true;
      Left = px - side * 1.46;
      Top = py - side * 0.65;
      int mode;
      if (lines.Length >= 7 && int.TryParse(lines[6], out mode) && mode >= 0 && mode <= 4)
       dockMode = (DockMode)mode;
      else if (Math.Abs(Top + 1.88 * side - DockWork().Bottom) > .24 * side)
       dockMode = DockMode.Free;
      ApplyDockPosition(dockMode, false);
    UpdateDockVisual(.001);
     }
     if (lines.Length >= 5) sound = lines[4] == "1";
     int[] parsed;
     if (lines.Length >= 6 && TryParseOrder(lines[5], out parsed)) {
      order = parsed;
     }
    }
   }
  } catch (Exception) { Home(); }
  UpdateDockVisual(0);
  LoadPet(id);
  SourceInitialized += delegate {
   hwnd = new WindowInteropHelper(this).Handle;
   hwndSource = HwndSource.FromHwnd(hwnd);
   hwndSource.AddHook(Input);
   if (!measuring) clipboardRegistered = AddClipboardFormatListener(hwnd);
   fgHookProc = delegate { EnsureAboveTaskbar(); };
   fgHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
    IntPtr.Zero, fgHookProc, 0, 0, WINEVENT_OUTOFCONTEXT);
   IntPtr trayHwnd = FindWindow("Shell_TrayWnd", null);
   if (trayHwnd != IntPtr.Zero) {
    uint trayPid;
    uint trayTid = GetWindowThreadProcessId(trayHwnd, out trayPid);
    if (trayTid != 0 && trayPid != 0) {
     const uint EVENT_OBJECT_REORDER = 0x8004;
     trayReorderProc = delegate { EnsureAboveTaskbar(); };
     trayReorderHook = SetWinEventHook(EVENT_OBJECT_REORDER, EVENT_OBJECT_REORDER,
      IntPtr.Zero, trayReorderProc, trayPid, trayTid, WINEVENT_OUTOFCONTEXT);
    }
   }
   zGuard = new System.Windows.Threading.DispatcherTimer();
   zGuard.Interval = TimeSpan.FromMilliseconds(60);
   zGuard.Tick += GuardTick;
   zGuard.Start();
   StartTools();
   SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000);
   registered = RegisterRawInputDevices(new[] { new Device { page = 1, usage = 6, flags = 256, target = hwnd } }, 1, (uint)Marshal.SizeOf(typeof(Device)));
   if (!registered) tray.ShowBalloonTip(4000, "小小乐队", "键盘联动不可用，仍可点击角色演奏。", Forms.ToolTipIcon.Warning);
  };
  BeginFrames();
  Loaded += delegate { if(restore>1) SetEnsemble(restore,false,hasSavedPosition ? (double?)savedMidX : null); };
 }

 void CheckDock() {
  for (int r = 0; r < 6; r++)
   if (sitBar[r] == null || peekTopArt[r] == null || peekLeftArt[r] == null || peekRightArt[r] == null)
    throw new Exception("Missing dock art " + r);
  ResizePet(200);
  cursorNear = false;
  var modes = new[] { DockMode.Taskbar, DockMode.PeekTop, DockMode.PeekLeft, DockMode.PeekRight, DockMode.Free };
  var titles = new[] { "坐任务栏", "顶缘露头", "左缘露头", "右缘露头" };
  var shot = new RenderTargetBitmap(1200, 360, 96, 96, PixelFormats.Pbgra32);
  for (int i = 0; i < modes.Length; i++) {
   LoadPet(0);
   SetDockMode(modes[i]);
   Rect w = DockWork();
   double x0 = Canvas.GetLeft(art), y0 = Canvas.GetTop(art);
   double x1 = Left + 1.46 * side + x0, y1 = Top + .65 * side + y0;
   double error = i == 0 ? y1 + art.Height * 845 / 1280 - w.Bottom :
    i == 1 ? y1 - w.Top : i == 2 ? x1 - w.Left : i == 3 ? x1 + art.Width - w.Right :
    w.Contains(new Point(x1 + side / 2, y1 + side / 2)) && art.Source == frame ? 0 : 1;
   if (Math.Abs(error) > .001 || (artHost.Clip != null) != IsPeek) throw new Exception("Dock " + modes[i]);
   if (i < 4) {
    artHost.Measure(new Size(side, side));
    artHost.Arrange(new Rect(0, 0, side, side));
    artHost.UpdateLayout();
    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen()) {
     dc.PushTransform(new TranslateTransform(i * 300, 0));
     dc.DrawRectangle(Brushes.DarkSlateGray, null, new Rect(0, 0, 300, 360));
     dc.DrawRectangle(Brushes.AliceBlue, null, new Rect(10, 18, 280, 242));
     dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(54, 54, 54)), null, new Rect(0, 260, 300, 100));
     double dx = i == 2 ? 10 : i == 3 ? 290 - art.Width : 150 - art.Width / 2;
     double dy = i == 0 ? 260 - art.Height * 845 / 1280 : i == 1 ? 18 : 139 - art.Height / 2;
     var brush = new VisualBrush(artHost) { ViewboxUnits = BrushMappingMode.Absolute,
      Viewbox = new Rect(x0 - dx, y0 - dy, 300, 360), Stretch = Stretch.Fill };
     dc.DrawRectangle(brush, null, new Rect(0, 0, 300, 360));
     dc.DrawText(new FormattedText(titles[i], System.Globalization.CultureInfo.CurrentCulture,
      FlowDirection.LeftToRight, new Typeface("Microsoft YaHei"), 16, Brushes.White, 1.0), new Point(23, 319));
     dc.Pop();
    }
    shot.Render(visual);
    // Sample the actual bezel contact strip and both sides of the seat line.
    var pixels = new byte[300 * 360 * 4];
    shot.CopyPixels(new Int32Rect(i * 300, 0, 300, 360), pixels, 1200, 0);
    int contact = 0, shoes = 0;
    for (int y = 18; y < 360; y++)
     for (int x = 10; x < 290; x++) {
      int k = (y * 300 + x) * 4;
      if (y >= 260) {
       if (x > 95 && y >= 328 && pixels[k] != 54) shoes++;
      } else if (pixels[k] < 230 && (i == 0 ? y == 259 : i == 1 ? y == 18 : i == 2 ? x == 10 : x == 289))
       contact++;
     }
    if (contact < 3 || (i == 0 && shoes < 100)) throw new Exception("Missing edge contact " + modes[i]);
   }
   if (i < 4) {
    bounceScale = .6; tilt = 1;
    Render(.75, .5, .016);
    bool lateral = i >= 2;
    if (art.RenderTransform != basePose || turn.Angle == 0 || breath.ScaleX <= 1 ||
        (lateral ? sway.X : sway.Y) != 0 || (lateral ? sway.Y : sway.X) == 0)
     throw new Exception("Dock motion " + modes[i]);
    bounceScale = tilt = 0;
   }
   double left = Left, top = Top;
   Switch(1);
   if (artHost.Clip != null || (i < 4 && (!relayShifted || Top < w.Top - .01))) throw new Exception("Relay pop " + modes[i]);
   swap -= Duration + 1;
   Relay();
   if (relayShifted || dockMode != modes[i] || Math.Abs(Left-left)+Math.Abs(Top-top) > .001 || (artHost.Clip != null) != IsPeek)
    throw new Exception("Relay restore " + modes[i]);
  }
  Rect corner = DockWork();
  Left = corner.Right - 2.7 * side;
  Top = corner.Top - .9 * side;
  ResizePet(360);
  if (Left + 2.7 * side > corner.Right + .001 || Top + .9 * side < corner.Top - .001)
   throw new Exception("Free corner resize");
  var png = new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(shot, PixelFormats.Bgr24, null, 0)));
  using (var output = File.Create("dock_peek_check.png")) png.Save(output);
 }

 void Test() {
  TestTrayMenuPlacement();
  if (hwnd != IntPtr.Zero) throw new InvalidOperationException("Expected a headless test window.");
  EnsureAboveTaskbar();
  prefs = Path.GetTempFileName();
  try { RunTests(); }
  finally { File.Delete(prefs); File.Delete(StatePath); }
 }

 void CheckSnapPreview() {
  int oldSize=side,oldId=id;
  DockMode old=dockMode;
  double ox=Left,oy=Top;
  ResizePet(136);
  var sheet=new Canvas { Width=1200,Height=360 };
  var modes=new[]{DockMode.Taskbar,DockMode.PeekTop,DockMode.PeekLeft,DockMode.PeekRight,DockMode.Free};
  for(int i=0;i<5;i++) {
   LoadPet(i);
   Rect work=new Rect(0,0,300,i==4 ? 760 : 302);
   double px=i==2 ? 8 : i==3 ? 292 : 150,py=i==0 ? 302 : i==1 ? 8 : i==4 ? 380 : 151;
   Left=px-Width/2; Top=py-(1.15*side-.37*DockWidth(DockMode.Taskbar)*1.25);
   double x,y;
   DockMode mode=PredictSnap(px,py,work,out x,out y);
   if(mode!=modes[i] || (i<2 && Math.Abs(x+Width/2-px)>=.001) ||
      ((i==2 || i==3) && Math.Abs(y+1.40*side-py)>=.001)) throw new Exception("Snap pointer "+i);
   if(i==4) PreviewSnap(px,py,work);
   Left=x; Top=y;
   SetDockMode(mode,false,work);
   if(!(Math.Abs(Left-x)<.001 && Math.Abs(Top-y)<.001)) throw new Exception("Snap drift "+mode);
   if(i==4) {
    if(preview!=null) throw new Exception("Free preview");
    break;
   }
   var cell=new Canvas { Width=300,Height=360,ClipToBounds=true,
    Background=new LinearGradientBrush(Color.FromRgb(221,229,248),Color.FromRgb(255,242,230),65) };
   sheet.Children.Add(cell); Canvas.SetLeft(cell,i*300);
   var bar=new Border { Width=300,Height=58,Background=new SolidColorBrush(Color.FromRgb(41,40,58)) };
   cell.Children.Add(bar); Canvas.SetTop(bar,work.Bottom);
   var surface=new SnapCanvas();
   var ghost=(Image)surface.Children[0];
   if(mode==DockMode.Taskbar) {
    var savedAccessory=currentAccessory;
    var savedFacing=memberFacing[id];
    var savedForm=memberForm[id];
    int savedBirthday=currentBirthdayRole;
    try {
     foreach(var modeToTest in new[]{AccessoryMode.None,AccessoryMode.Xmas,AccessoryMode.Cny,AccessoryMode.Party,AccessoryMode.BirthdayStar,AccessoryMode.Animal}) {
      SetAccessory(modeToTest,currentBirthdayRole);
      memberFacing[id]=savedFacing;
      var set=EnsureAccessoryArt(AccessoryForRole(id));
      var normal=set==null ? sitBar : set.sit;
      var alternate=set==null ? sitBarAlt : set.alt;
      surface.Place(this,mode,work,x-50,y);
      if(ghost.Source!=normal[id]) throw new Exception("Snap smart right");
      surface.Place(this,mode,work,x+50,y);
      if(ghost.Source!=alternate[id]) throw new Exception("Snap smart left");
      memberFacing[id]=FacingMode.Left;
      surface.Place(this,mode,work,x-50,y);
      if(ghost.Source!=alternate[id]) throw new Exception("Snap member facing");
     }
     Require636(altFormFull==null && altFormSit==null && altFormAlt==null,"premature form load");
     memberForm[id]=defaultMemberForms[id]==RoleForm.Vocal ? RoleForm.Instrument : RoleForm.Vocal;
     Require636(IsAltForm(id),"snap alternate form setup");
     foreach(var accessory in new[]{AccessoryMode.Animal,AccessoryMode.None,AccessoryMode.Xmas}) {
      SetAccessory(accessory,-1);
      foreach(bool alt in new[]{false,true}) {
       memberFacing[id]=defaultFacesRight[id]!=alt ? FacingMode.Right : FacingMode.Left;
       surface.Place(this,mode,work,x,y);
       if(accessory==AccessoryMode.Animal) {
        Require636(altFormFull==null && altFormSit==null && altFormAlt==null,"animal loaded form sprites");
        var animal=EnsureAccessoryArt(accessory);
        Require636(ghost.Source==(alt ? animal.alt : animal.sit)[id],"snap animal priority");
       } else {
        Require636(ghost.Source!=null && ghost.Source==(alt ? altFormAlt : altFormSit)[id],"snap form facing");
       }
      }
     }
    } finally {
     memberForm[id]=savedForm;
     memberFacing[id]=savedFacing;
     SetAccessory(savedAccessory,savedBirthday);
    }
   }
   Rect rect=surface.Place(this,mode,work,x,y);
   if(((TextBlock)((Border)surface.Children[2]).Child).Text!=new[]{"坐这里","顶缘探头","左缘探头","右缘探头"}[i])
    throw new Exception("Snap caption "+mode);
   if(Math.Abs(rect.X+Canvas.GetLeft(ghost)-Left-Canvas.GetLeft(panel)-Canvas.GetLeft(art))>=.001 ||
      Math.Abs(rect.Y+Canvas.GetTop(ghost)-Top-Canvas.GetTop(panel)-Canvas.GetTop(art))>=.001 ||
      Math.Abs(ghost.Width-art.Width)+Math.Abs(ghost.Height-art.Height)>=.001) throw new Exception("Ghost "+mode);
   cell.Children.Add(surface); Canvas.SetLeft(surface,rect.X); Canvas.SetTop(surface,rect.Y);
   var mark=new System.Windows.Shapes.Path { Data=Geometry.Parse("M-8,0 L8,0 M0,-8 L0,8 M-5,0 A5,5 0 1 0 5,0 A5,5 0 1 0 -5,0"),
    Stroke=Brushes.Crimson,StrokeThickness=1.5 };
   cell.Children.Add(mark); Canvas.SetLeft(mark,px); Canvas.SetTop(mark,py);
   cell.Children.Add(new Border { Width=300,Height=360,BorderBrush=Brushes.White,BorderThickness=new Thickness(1,0,1,0) });
  }
  foreach(double height in new[]{60.0,800.0}) {
   Rect screen=new Rect(-1200,-100,1200,height);
   foreach(DockMode edge in new[]{DockMode.PeekLeft,DockMode.PeekRight}) {
    double px=edge==DockMode.PeekLeft ? screen.Left : screen.Right;
    Left=px-Width/2; Top=screen.Bottom-.61*side;
    double x,y;
    if(PredictSnap(px,screen.Bottom,screen,out x,out y)!=edge) throw new Exception("Corner priority");
    Left=x; Top=y; SetDockMode(edge,false,screen);
    double expected=screen.Bottom-Math.Min(height/2,DockWidth(edge)*2/3);
    if(Math.Abs(Top+1.40*side-expected)>=.001 || Math.Abs(Top-y)>=.001) throw new Exception("Corner clamp");
   }
  }
  sheet.Measure(new Size(1200,360)); sheet.Arrange(new Rect(0,0,1200,360)); sheet.UpdateLayout();
  var shot=new RenderTargetBitmap(1200,360,96,96,PixelFormats.Pbgra32);
  shot.Render(sheet);
  var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot));
  using(var file=File.Create("snap_preview_check.png")) png.Save(file);
  LoadPet(oldId); ResizePet(oldSize); Left=ox; Top=oy; dockMode=old; UpdateDockVisual(0);
 }

 void RunTests() {
  int[] sequence = { 0, 1, 3, 5, 2, 4, 0 };
  for (int i = 0; i < 6; i++)
   if (NextRole(sequence[i]) != sequence[i + 1]) throw new Exception("Default sequence");
  int[] parsed;
  if (!TryParseOrder("4,2,5,3,1,0", out parsed) || TryParseOrder("0,0,1,2,3,4", out parsed)
      || TryParseOrder("0,1,2", out parsed)) throw new Exception("Order parsing");
  for (int i = 0; i < 6; i++) {
   full[i] = ReadArt("pet" + i, 560);
   Thumb(i);
  }
  InitPoses();
  CheckStartupAccessories();
  CheckDragAndEat();
  CheckSnapPreview();
  blinkNext = 4.0;
  foreach (double sample in new[] { 0.0, 0.24, 0.48, 0.72, 0.96, 1.20, 3.96, 4.0, 4.08, 4.18, 4.28 }) Perform(sample, 0.016);
  if (!Blinking(4.08) || Blinking(4.28)) throw new Exception("Blink timing");
  blinkNext = double.PositiveInfinity; blinkStart = -10;
  Inspect();
  CheckAccordion();
  CheckSitBarAnim();
  CheckSleep();
  CheckEnsemble();
  CheckFacingAndIdle();
  bool initialThrough = through;
  ToggleThrough();
  if (through == initialThrough) throw new Exception("Through toggle failed");
  ToggleThrough();
  if (through != initialThrough) throw new Exception("Through restore failed");
  var popup = TraySurface();
  popup.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
  Size measured = popup.DesiredSize;
  if (measured.Height > 760 || measured.Width > 326 || measured.Width < 324) throw new Exception("Tray size " + measured);
  popup.Arrange(new Rect(measured));
  popup.UpdateLayout();
  var trayShot = new RenderTargetBitmap((int)Math.Ceiling(measured.Width), (int)Math.Ceiling(measured.Height), 96, 96, PixelFormats.Pbgra32);
  trayShot.Render(popup);
  var trayPic = new PngBitmapEncoder();
  trayPic.Frames.Add(BitmapFrame.Create(trayShot));
  using (var output = File.Create("tray_menu.png")) trayPic.Save(output);

  var board = Board();
  board.Measure(new Size(400, double.PositiveInfinity));
  if (board.DesiredSize.Width > 376) throw new Exception("Picker overflow " + board.DesiredSize);
  board.Arrange(new Rect(board.DesiredSize));
  board.UpdateLayout();
  var shot = new RenderTargetBitmap(376, (int)Math.Ceiling(board.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
  shot.Render(board);
  var pic = new PngBitmapEncoder();
  pic.Frames.Add(BitmapFrame.Create(shot));
  using (var output = File.Create("picker.png")) pic.Save(output);

  phrase = clock.Elapsed.TotalSeconds;
  singEnv = 0; bellowsPos = bellowsTarget = 0; bellowsAt = -5; bellowsDir = 1;
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Brushes.MidnightBlue, null, new Rect(0, 0, 600, 400));
   for (int i = 0; i < 6; i++) {
    LoadPet(i);
    singEnv = 0; bellowsPos = bellowsTarget = 0; bellowsAt = -5; bellowsDir = 1;
    Perform(clock.Elapsed.TotalSeconds, 0);
    g.DrawImage(frame.Clone(), new Rect(i % 3 * 200, i / 3 * 200, 200, 200));
   }
  }
  var b = new RenderTargetBitmap(600, 400, 96, 96, PixelFormats.Pbgra32);
  b.Render(sheet);
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(b));
  using (var f = File.Create("preview.png")) enc.Save(f);

  // Verify typing note spawns properly, and relay completion spawns NO note
  LoadPet(0);
  Render(0, 0, 0);
  Hit(true);
  if (activeNotes != 1) throw new Exception("Typing note failed to spawn");
  ClearNotes();

  Switch(1);
  swap -= 1.28;
  Relay();
  Save();
  if (!wide || !relaying || File.ReadAllLines(prefs).Length != 17) throw new Exception("Save");
  SwapOrder(0, 1);
  if (NextRole(1) != 0 || File.ReadAllLines(prefs)[5] != "1,0,3,5,2,4") throw new Exception("Swap");
  ResetOrder();
  for (int i = 0; i < 6; i++)
   if (order[i] != sequence[i]) throw new Exception("Reset");

  root.Measure(new Size(Width, Height));
  root.Arrange(new Rect(0, 0, Width, Height));
  root.UpdateLayout();
  var pose = new RenderTargetBitmap(792, 360, 96, 96, PixelFormats.Pbgra32);
  pose.Render(root);
  var png = new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(pose));
  using (var file = File.Create("relay.png")) png.Save(file);

  for (int i = 0; i < 6; i++)
   if (walkFrames[i] == null || walkFrames[i].Length != 16)
    throw new Exception("Expected 16 walk frames for role " + i);
  CheckPoses(); CheckLook();
  swap -= 5;
  Relay();
  if (wide || relaying || id != 1 || activeNotes != 0 || art.Opacity != 1) throw new Exception("Relay failed or spawned stray note");
  int originalSize = side;
  CheckDock();
  ResizePet(originalSize);
  Home();
  Movie();
  Expand(false);
  CheckFeatures();
  CheckCompanionA();
  CheckCompanionB();
  CheckTools(trayShot);
  CheckLiving();
  CheckDualForms();
  CheckWindowsFixes();
 }

 [STAThread] static int Main(string[] args) {
  SetProcessDPIAware();
  try {
   if (args.Length > 0 && args[0] == "--test") { new Band(true).Test(); return 0; }
   if (args.Length > 0 && args[0] == "--profile") { if (args.Length < 2) return 1; measuring = true; report = args[1]; new Application().Run(new Band(false)); return 0; }
   bool first;
   using (var guard = new System.Threading.Mutex(true, "Local\\LittleBandDesktop2026", out first)) {
    if (first) new Application().Run(new Band(false));
   }
   return 0;
  } catch (Exception e) {
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.txt"), e.ToString());
   return 1;
  }
 }
}

partial class Band {
 bool dragging, fileHover, eatActive;
 double pressedAt, liftAngle, liftVel, lastLiftX, eatStart;
 void ClearPatFeedback(bool resetAllSeats = false) {
  patGlyph.Opacity = 0;
  twinkle.Opacity = 0;
  twinkle.Visibility = Visibility.Collapsed;
  touched = -10;
  pat = 0;
  if (resetAllSeats) {
   foreach (Seat s in seats) { s.touched = -10; s.pat = 0; }
  }
 }
 void TryLift(double t, double dt) {
  if (wide || frozen) return;
  var q = Forms.Cursor.Position;
  double sx, sy, dx=q.X-dragStart.X, dy=q.Y-dragStart.Y;
  GetDpiScale(out sx,out sy);
  double px=q.X/sx, py=q.Y/sy;
  double w=DockWidth(DockMode.Taskbar), h=w*1.25;
  if (!dragging) {
   if (!armed || (t-pressedAt<.22 && dx*dx+dy*dy<=25)) return;
   armed=false;
   dragging=true;
   liftStarted=t; poutShown=false;
   ClearPatFeedback(false);
   HideFood();
   lastLiftX=dragStart.X/sx;
   art.Source=liftArt[id];
   artHost.Clip=null;
   dockSlide.X=dockSlide.Y=sway.X=sway.Y=0;
   art.Width=w; art.Height=h;
   art.RenderTransformOrigin=new Point(.5,.13);
   Canvas.SetLeft(art,.74*side-w/2);
   Canvas.SetTop(art,.50*side-h/2);
  }
  CheckLiftPout(t);
  Left=px-Width/2;
  Top=py-(1.15*side-.37*h);
  PreviewSnap(px,py,WorkAreaAt(px,py));
  if (dt>0) {
   double vx=(px-lastLiftX)/dt;
   lastLiftX=px;
   double target=ClampRange(.022*vx,-26,26)+1.8*Math.Sin(t*7.2);
   liftVel+=(96*(target-liftAngle)-8*liftVel)*dt;
   liftAngle=ClampRange(liftAngle+liftVel*dt,-28,28);
   if (Math.Abs(liftAngle)>=28) liftVel=0;
  }
  turn.Angle=liftAngle + (poutShown ? 4*Math.Sin(t*15) : 0);
  breath.ScaleY=1.012+.005*Math.Cos(t*7.2);
  breath.ScaleX=1;
 }
 void TryDragEnsemble(double t) {
  if (wide || frozen) return;
  var q = Forms.Cursor.Position;
  double dx = q.X - dragStart.X, dy = q.Y - dragStart.Y;
  if (!draggingEnsemble) {
   if (!armed || (t - pressedAt < .16 && dx * dx + dy * dy <= 25)) return;
   armed = false;
   draggingEnsemble = true;
   liftStarted=t; poutShown=false;
   ClearPatFeedback(true);
   HideFood();
  }
  double sx, sy; GetDpiScale(out sx, out sy);
  double px = q.X / sx, py = q.Y / sy;
  Rect w = WorkAreaAt(px, py);
  CheckLiftPout(t);
  Left = ClampRange(dragEnsembleStartLeft + (px - dragEnsembleStartScreenX), w.Left, w.Right - Width);
  Top = w.Bottom - SeatY;
 }
 void EndDragLift(bool snap) {
  HidePreview();
  if (!armed && !dragging && !draggingEnsemble) return;
  bool lifted = dragging;
  bool slidEnsemble = draggingEnsemble;
  armed = dragging = draggingEnsemble = false;
  if (IsMouseCaptured) ReleaseMouseCapture();
  if (lifted || slidEnsemble) {
   ClearPatFeedback(slidEnsemble);
   stroke = clock.Elapsed.TotalSeconds;
   if (slidEnsemble) foreach (Seat s in seats) s.stroke = stroke;
  }
  if (slidEnsemble) { if (snap) Save(); return; }
  if (!lifted) return;
  turn.Angle=liftVel=liftAngle=0;
  breath.ScaleX=breath.ScaleY=1;
  if (snap) { SnapAfterDrag(); EnsureAboveTaskbar(); }
 }

 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 struct ShellDelete {
  public IntPtr owner;
  public uint operation;
  public IntPtr from, to;
  public ushort flags;
  public int aborted;
  public IntPtr mappings, title;
 }
 [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
 static extern int SHFileOperation(ref ShellDelete op);

 static bool CanRecyclePath(string path) {
  try {
   if (String.IsNullOrWhiteSpace(path) || path.Length<4 || path[1]!=':' || path[2]!='\\'
       || path.IndexOfAny(new[]{'*','?','\0','/'})>=0 || path.IndexOf(':',2)>=0) return false;
   string p=Path.GetFullPath(path).TrimEnd('\\');
   if (p.Length<=2 || !String.Equals(p,path.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
       || (!File.Exists(p) && !Directory.Exists(p))) return false;
   if (new DriveInfo(Path.GetPathRoot(p)).DriveType != DriveType.Fixed) return false;
   string exe=Assembly.GetExecutingAssembly().Location;
   if (exe.StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase) || String.Equals(exe,p,StringComparison.OrdinalIgnoreCase)) return false;
   foreach (var folder in new[]{Environment.SpecialFolder.Windows, Environment.SpecialFolder.System,
     Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
     Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory,
     Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.LocalApplicationData,
     Environment.SpecialFolder.ApplicationData}) {
    string special=Environment.GetFolderPath(folder).TrimEnd('\\');
    if (String.Equals(p,special,StringComparison.OrdinalIgnoreCase) ||
        special.StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase)) return false;
   }
   return true;
  } catch { return false; }
 }
 bool SendToRecycleBin(List<string> paths,out bool cancelled) {
  cancelled=false;
  char[] data=(String.Join("\0",paths)+"\0\0").ToCharArray();
  var op=new ShellDelete { owner=hwnd, operation=3, flags=0x40|0x10|4|0x400|0x4000 };
  IntPtr memory=Marshal.AllocHGlobal(data.Length*2);
  try {
   Marshal.Copy(data,0,memory,data.Length);
   op.from=memory;
   int result=SHFileOperation(ref op);
   cancelled=op.aborted!=0 || result==1223 || result==0x75;
   return result==0 && !cancelled;
  } finally { Marshal.FreeHGlobal(memory); }
 }
 static bool CanRecycleBatch(string[] files) {
  return files != null && files.Length > 0 && Array.TrueForAll(files, CanRecyclePath);
 }
 void FoodDrag(object sender, DragEventArgs e) {
  e.Handled=true;
  e.Effects=DragDropEffects.None;
  fileHover=false;
  if (wide || frozen || through || dragging || draggingEnsemble || (e.AllowedEffects & DragDropEffects.Move)==0 ||
      !e.Data.GetDataPresent(DataFormats.FileDrop,false)) return;
  if (snackActive) HideFood();
  if (ensembleCount > 1 && seats.Count > 0) foodSeat = SeatAtX(e.GetPosition(this).X);
  else foodSeat = null;
  if (e.RoutedEvent!=DragDrop.DropEvent) {
   Wake(false);
   fileHover=true; e.Effects=DragDropEffects.Move; return;
  }
  Wake(false);
  var files=e.Data.GetData(DataFormats.FileDrop,false) as string[];
  if (!CanRecycleBatch(files)) {
   FoodNotice(files != null && files.Length > 1 ? "包含受保护项目，这批吃不动呀…" : "这个吃不动呀…");
   return;
  }
  var paths=new List<string>(new HashSet<string>(files, StringComparer.OrdinalIgnoreCase));
  bool cancelled;
  if (SendToRecycleBin(paths,out cancelled)) {
   e.Effects=DragDropEffects.Move;
   trashTotal++; Progress636();
   BeginEatAnimation(paths.Count);
   PlayEat();
  } else if (!cancelled) FoodNotice("文件被占用，吃不下去…");
 }


 readonly Canvas food=new Canvas { IsHitTestVisible=false };
 readonly TextBlock caption=Label("",12,"#79485A");
 readonly Border pill=new Border { Background=Ink("#FFF3EF"), CornerRadius=new CornerRadius(15),
  BorderBrush=Ink("#FFC8CA"), BorderThickness=new Thickness(1), Padding=new Thickness(10,5,10,5) };
 readonly Border paper=new Border { Width=31, Height=39, CornerRadius=new CornerRadius(4),
  Background=Ink("#FFFAED"), BorderBrush=Ink("#E6AB9A"), BorderThickness=new Thickness(1),
  RenderTransformOrigin=new Point(.5,.5), IsHitTestVisible=false };
 readonly TextBlock[] crumbs=new TextBlock[6];
 readonly MatrixTransform flight=new MatrixTransform();
 string notice;
 bool success;
 void InitFood() {
  root.Children.Add(food);
  Panel.SetZIndex(food,100);
  pill.Child=caption;
  food.Children.Add(pill);
  var page=new Canvas();
  page.Children.Add(new System.Windows.Shapes.Path { Data=Geometry.Parse("M19,0 L29,10 L19,10 Z"), Fill=Ink("#FFA39A") });
  for(int i=0;i<4;i++) {
   var line=new Border { Width=i==3?11:19, Height=2, Background=Ink("#BA9399") };
   Canvas.SetLeft(line,5); Canvas.SetTop(line,13+i*5);
   page.Children.Add(line);
  }
  paper.Child=page;
  paper.RenderTransform=flight;
  food.Children.Add(paper);
  food.Children.Add(snackIcon);
  for(int i=0;i<6;i++) {
   crumbs[i]=Label("✦♥·"[i%3].ToString(),i%3==2?24:15,i%2==0?"#FFCF66":"#FF829E");
   food.Children.Add(crumbs[i]);
  }
  HideFood();
  DragEnter+=FoodDrag; DragOver+=FoodDrag; Drop+=FoodDrag;
  DragLeave+=delegate { fileHover=false; };
 }
 void HideFood() {
  snackActive=false;
  snackIcon.Visibility=Visibility.Collapsed;
  fileHover=eatActive=success=false;
  food.Visibility=paper.Visibility=pill.Visibility=Visibility.Collapsed;
  foreach(var c in crumbs) c.Visibility=Visibility.Collapsed;
 }
 void FoodNotice(string message) {
  HideFood();
  notice=message;
  eatStart=clock.Elapsed.TotalSeconds;
  eatActive=true;
 }
 void BeginEatAnimation(int count) {
  FoodNotice(count==1?"咔嚓吃掉啦～已放进回收站":"咔嚓吃掉 "+count+" 份 · 已进回收站");
  success=true;
 }
 double Chew(double t) {
  double u=(t-eatStart-.38)/.72;
  if(!success || u<0 || u>=1) return 0;
  double a=Math.Sin(3*Math.PI*u);
  return a*a;
 }
 void DrawFood(double t) {
  double f=t-eatStart;
  if(eatActive && f>=1.75) { eatActive=success=false; }
  if(!fileHover && !eatActive) {
   if(food.Visibility==Visibility.Visible) HideFood();
   return;
  }
  food.Visibility=Visibility.Visible;
  double cx = (ensembleCount > 1 && foodSeat != null) ? foodSeat.cx : Width / 2;
  double wDock = DockWidth(DockMode.Taskbar), hDock = wDock * 1.25;
  double ay = (ensembleCount > 1) ? (SeatY - hDock * 845.0 / 1280.0) : (.65 * side + Canvas.GetTop(art));
  double ah = (ensembleCount > 1) ? hDock : art.Height;
  double mouth = ay + ah * (IsPeek ? .54 : dockMode == DockMode.Free ? .34 : .36);
  var area=DockWork();
  double ceiling=Math.Max(0,area.Top-Top);
  caption.Text=fileHover?"张嘴接住～ 松手进回收站":notice;
  pill.Visibility=Visibility.Visible;
  pill.Measure(new Size(Double.PositiveInfinity,40));
  double bw=pill.DesiredSize.Width;
  Canvas.SetLeft(pill,ClampRange(cx-bw/2,Math.Max(0,area.Left-Left)+2,Math.Min(Width,area.Right-Left)-bw-2));
  Canvas.SetTop(pill,ay-34<ceiling?Math.Min(Height-34,ay+ah+1):ay-34);
  pill.Visibility=fileHover || !success || f>=.12 ? Visibility.Visible:Visibility.Collapsed;
  if(snackActive) { pill.Visibility=Visibility.Collapsed; cx=SnackMouthX(cx); }
  pill.Opacity=fileHover?1:ClampRange((1.75-f)/.38,0,1);
  if(fileHover) {
   double hop=Math.Abs(Math.Sin(t*8));
   turn.Angle+=3*Math.Sin(t*8);
   breath.ScaleY+=.04*hop;
   if(!IsPeek) sway.Y-=side*.025*hop;
  }
  double bite=Chew(t);
  breath.ScaleX+=.085*bite; breath.ScaleY-=.105*bite;
  turn.Angle+=5*bite*Math.Sin((f-.38)*Math.PI/.24);
  paper.Visibility=!snackActive && success && f<.42?Visibility.Visible:Visibility.Collapsed;
  if(snackActive) FlySnack(cx,mouth,ceiling,f);
  if(paper.Visibility==Visibility.Visible) {
   double u=f/.42, k=1.15-u;
   var matrix=Matrix.Identity;
   matrix.Scale(k,k); matrix.Rotate(-34+u*64);
   flight.Matrix=matrix;
   Canvas.SetLeft(paper,cx-15+(dockMode==DockMode.PeekRight?-1:1)*side*.32*Math.Sin(Math.PI*u));
   Canvas.SetTop(paper,mouth-19-Math.Min(side*.55,Math.Max(0,mouth-ceiling-25))*(1-u*u));
  }
  for(int i=0;i<6;i++) {
   var c=crumbs[i];
   c.Visibility=success && f>=.38 && f<1.10?Visibility.Visible:Visibility.Collapsed;
   if(c.Visibility!=Visibility.Visible) continue;
   double u=(f-.38)/.72, a=i*Math.PI/3+.28, r=side*.41*Math.Sqrt(u);
   c.Opacity=1-u*u;
   Canvas.SetLeft(c,cx-6+r*Math.Cos(a));
   Canvas.SetTop(c,mouth-10+r*Math.Sin(a)+side*.17*u*u);
  }
 }
 void CheckDragAndEat() {
  var visual=new DrawingVisual();
  using(var g=visual.RenderOpen()) {
   g.DrawRectangle(Ink("#232B3D"),null,new Rect(0,0,1200,320));
   for(int i=0;i<6;i++) {
    if(liftArt[i]==null) throw new Exception("lift"+i);
    double cx=100+i*200;
    g.PushTransform(new RotateTransform(new[]{-14,-9,-4,5,10,15}[i],cx,30+260*.13));
    g.DrawImage(liftArt[i],new Rect(cx-104,30,208,260));
    g.Pop();
   }
  }
  var bitmap=new RenderTargetBitmap(1200,320,96,96,PixelFormats.Pbgra32);
  bitmap.Render(visual);
  var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bitmap));
  using(var stream=File.Create("lift_check.png")) png.Save(stream);
  if(Marshal.SizeOf(typeof(ShellDelete))!=56) throw new Exception("Shell ABI");
  foreach(string p in new[]{null,"",@"C:\",Environment.GetFolderPath(Environment.SpecialFolder.Windows),
   Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),Assembly.GetExecutingAssembly().Location,AppDomain.CurrentDomain.BaseDirectory})
   if(CanRecyclePath(p)) throw new Exception("Unsafe path "+p);
  string temp=Path.GetTempFileName();
  try {
   string exe = Assembly.GetExecutingAssembly().Location;
   if (!CanRecyclePath(temp) || !CanRecycleBatch(new[]{temp}) ||
       CanRecyclePath(temp + "*") || CanRecyclePath(@"\\server\share\") ||
       CanRecycleBatch(null) || CanRecycleBatch(new string[0]) ||
       CanRecycleBatch(new[]{temp, exe}) || CanRecycleBatch(new[]{exe, temp}) ||
       CanRecycleBatch(new[]{temp, null}))
    throw new Exception("Recycle batch preflight");
  }
  finally { File.Delete(temp); }
  BeginEatAnimation(2);
  DrawFood(eatStart+.20);
  if(paper.Visibility!=Visibility.Visible) throw new Exception("paper");
  DrawFood(eatStart+.60);
  if(crumbs[0].Visibility!=Visibility.Visible || pill.Visibility!=Visibility.Visible) throw new Exception("crumbs");
  DrawFood(eatStart+2);
  if(eatActive || food.Visibility!=Visibility.Collapsed || paper.Visibility!=Visibility.Collapsed || pill.Visibility!=Visibility.Collapsed || crumbs[0].Visibility!=Visibility.Collapsed) throw new Exception("food reset");
  turn.Angle=0; breath.ScaleX=breath.ScaleY=1;
 }
 void CheckSleep() {
  for (int i = 0; i < 6; i++)
   if (sleepArt[i] == null) throw new Exception("sleep" + i);
  int oldId = id;
  DockMode oldMode = dockMode;
  LoadPet(0);
  SetDockMode(DockMode.Taskbar);
  ToggleSleep();
  if (!Sleeping || LiveSit || art.Source != sleepArt[0]) throw new Exception("Sleep enter");
  UpdateSleepBubbles(1.2);
  if (zzzViews[0].Visibility != Visibility.Visible) throw new Exception("Sleep zzz");
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#D9E2F6"), null, new Rect(0, 0, 1600, 360));
   g.DrawRectangle(Ink("#2E3245"), null, new Rect(0, 245, 1600, 115));
   for (int i = 0; i < 6; i++) {
    int r = order[i];
    double x = 150 + i * 260;
    double w = 268, h = 268 * 1.25;
    g.DrawImage(sleepArt[r], new Rect(x - w / 2, 245 - h * 845.0 / 1280.0, w, h));
    g.DrawText(new FormattedText("z Z z", System.Globalization.CultureInfo.InvariantCulture,
     FlowDirection.LeftToRight, new Typeface(uiFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 22,
     Ink("#8B69C8"), 1.0), new Point(x + 56, 26 + (i % 2) * 14));
   }
  }
  var bmp = new RenderTargetBitmap(1600, 360, 96, 96, PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using (var f = File.Create("sleep_check.png")) enc.Save(f);
  Wake(true);
  UpdateDockVisual(0);
  UpdateSleepBubbles(1.3);
  if (Sleeping || !LiveSit || zzzViews[0].Visibility != Visibility.Collapsed) throw new Exception("Sleep wake");
  LoadPet(oldId);
  SetDockMode(oldMode);
 }
}


