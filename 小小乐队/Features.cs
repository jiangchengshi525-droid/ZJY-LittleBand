using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

partial class Band {
 bool musicReact, dndHidden;
 bool dndAuto = true;

 void InitFeatures() {
  Panel.SetZIndex(pomoBadge, 90);
  root.Children.Add(pomoBadge);
  Closed += delegate { ReleaseMeter(); };
 }

 void ReadFeaturePrefs(string[] lines) {
  musicReact = lines.Length > 9 && lines[9] == "1";
  dndAuto = lines.Length <= 10 || lines[10] != "0";
 }

 void ToggleMusicReact() {
  musicReact = !musicReact;
  if (!musicReact) ReleaseMeter();
  Save();
  RefreshTrayMenu();
 }

 void ToggleDndAuto() {
  dndAuto = !dndAuto;
  if (!dndAuto) SetDndHidden(false);
  Save();
  RefreshTrayMenu();
 }

 // Core Audio vtable order. HRESULT failures become COM exceptions.
 [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
 class MMDeviceEnumerator {}

 [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMMDeviceEnumerator {
  void EnumAudioEndpoints(int flow, uint mask, out IntPtr collection);
  void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
 }

 [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMMDevice {
  void Activate(ref Guid iid, uint context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
  void OpenPropertyStore(uint access, out IntPtr store);
  void GetId([MarshalAs(UnmanagedType.LPWStr)] out string deviceId);
 }

 [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IAudioMeterInformation {
  void GetPeakValue(out float peak);
 }

 IMMDeviceEnumerator devices;
 IAudioMeterInformation meter;
 string endpointId;
 double retryAt, checkEndpointAt, nextPeak, eatQuietUntil;
 double audioFast, audioSlow, audioRefPeak, musicLevel, musicPhase, musicBeatPower;
 double lastMusicBeat = -1, lastMusicNote = -1;

 static void ReleaseAudioRef(object value) {
  if (value == null) return;
  try { Marshal.ReleaseComObject(value); }
  catch (Exception) { /* A disconnected endpoint must not interrupt cleanup. */ }
 }

 void ReleaseMeter() {
  ReleaseAudioRef(meter);
  meter = null;
  ReleaseAudioRef(devices);
  devices = null;
  endpointId = null;
  audioFast = audioSlow = audioRefPeak = musicLevel = musicBeatPower = 0;
 }

 void RefreshEndpoint() {
  if (devices == null) devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
  IMMDevice dev = null;
  object obj = null;
  try {
   try { devices.GetDefaultAudioEndpoint(0, 1, out dev); }
   catch (COMException) { devices.GetDefaultAudioEndpoint(0, 0, out dev); }
   string current;
   dev.GetId(out current);
   if (meter != null && current == endpointId) return;
   Guid iidMeter = typeof(IAudioMeterInformation).GUID;
   dev.Activate(ref iidMeter, 23, IntPtr.Zero, out obj);
   var next = (IAudioMeterInformation)obj;
   ReleaseAudioRef(meter);
   meter = next;
   obj = null;
   endpointId = current;
   audioFast = audioSlow = audioRefPeak = musicLevel = musicBeatPower = 0;
  } finally {
   ReleaseAudioRef(obj);
   ReleaseAudioRef(dev);
  }
 }

 float ReadSystemAudioPeak() {
  double now = clock.Elapsed.TotalSeconds;
  if (now < retryAt) return 0;
  try {
   // A previous default can remain valid after headphones are plugged in.
   if (meter == null || now >= checkEndpointAt) {
    RefreshEndpoint();
    checkEndpointAt = now + 1;
   }
   float peak;
   meter.GetPeakValue(out peak);
   return peak > 0 ? Math.Min(peak, 1f) : 0;
  } catch (UnauthorizedAccessException) {
   // Device access may be denied by policy.
  } catch (COMException) {
   // Device removed or audio service unavailable.
  } catch (InvalidCastException) {
   // Endpoint does not expose the requested interface.
  } catch (Exception) {
   // Other HRESULTs can map to managed exceptions. Keep them out of Rendering.
  }
  ReleaseMeter();
  retryAt = clock.Elapsed.TotalSeconds + 2;
  return 0;
 }

 void PollMusic(double t) {
  if (forceSleep) { musicLevel = 0; return; }
  if (t < nextPeak) return;
  nextPeak = t + .033;
  if (t - lastSound < .45 || t < eatQuietUntil) {
   DecayMusic();
   return;
  }
  ReactToPeak(t, ReadSystemAudioPeak());
 }

 void DecayMusic() {
  audioRefPeak *= 0.9975;
  audioFast *= 0.80;
  audioSlow *= 0.92;
  musicLevel *= 0.86;
  if (musicLevel < 0.004) musicLevel = 0;
 }

 void ReactToPeak(double t, float peak) {
  if (forceSleep) { musicLevel = 0; return; }
  audioRefPeak = Math.Max(peak, audioRefPeak * 0.9975);
  double refCeil = Math.Max(0.22, audioRefPeak);
  double env = Math.Max(audioFast, peak * 0.85);
  double rel = ClampRange((env - 0.012) / Math.Max(0.16, refCeil - 0.012), 0, 1);
  double absLoud = ClampRange((env - 0.012) / 0.85, 0, 1);
  double loud = Math.Pow(0.65 * rel + 0.35 * absLoud, 1.35);
  double deltaFast = Math.Max(0, peak - audioFast);
  double deltaSlow = Math.Max(0, peak - audioSlow);
  double punch = ClampRange((deltaFast * 2.4 + deltaSlow * 1.4) / Math.Max(0.22, refCeil), 0, 1);
  double targetLevel = peak <= 0.014f ? 0 : ClampRange(0.75 * loud + 0.35 * punch, 0, 1);
  musicLevel += (targetLevel > musicLevel ? 0.35 : 0.14) * (targetLevel - musicLevel);
  if (musicLevel < 0.004 && targetLevel == 0) musicLevel = 0;

  double grooveGap = 0.62 - 0.36 * loud;
  bool transientHit = peak > .018f && (peak > audioFast * 1.15 + .012 || peak > audioSlow * 1.22 + .018);
  bool grooveHit = peak > .028f && t - lastMusicBeat >= grooveGap;
  if ((transientHit || grooveHit) && t - lastMusicBeat >= .15) {
   double strength = ClampRange(0.20 + 0.88 * loud + 0.42 * punch, 0.20, 1.45);
   MusicBeat(t, strength);
  }
  audioFast += (peak > audioFast ? 0.55 : 0.20) * (peak - audioFast);
  audioSlow += (peak < 0.015f ? 0.08 : 0.025) * (peak - audioSlow);
 }

 void MusicBeat(double t, double strength = 1.0) {
  Wake(true);
  lastMusicBeat = t;
  musicBeatPower = strength;
  if (ensembleCount > 1) {
   foreach (Seat seat in seats) StrikeSeat(seat, t, strength);
  } else Strike(t, strength);
  double noteGap = ClampRange(1.05 - 0.68 * strength, 0.24, 1.05);
  if (t - lastMusicNote >= noteGap) {
   FeatureNote(t, 0);
   if (strength >= 1.20 && ensembleCount > 1) FeatureNote(t, .08);
   lastMusicNote = t;
  }
 }

 void FeatureNote(double t, double offset) {
  if (seats.Count == 0) SpawnNote(t, id, side * (.69 + offset));
  else {
   Seat seat = seats[ensembleNoteCursor % seats.Count];
   ensembleNoteCursor = (ensembleNoteCursor + 1) % seats.Count;
   SpawnNote(t, seat.id, seat.cx - Canvas.GetLeft(panel) + side * offset);
  }
 }

 [StructLayout(LayoutKind.Sequential)]
 struct RECT { public int Left, Top, Right, Bottom; }

 [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out RECT rect);

 static bool IsFullscreenRect(RECT r, System.Drawing.Rectangle bounds) {
  return r.Left <= bounds.Left && r.Top <= bounds.Top &&
         r.Right >= bounds.Right && r.Bottom >= bounds.Bottom;
 }

 const int GWL_STYLE = -16, WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000;

 static bool IsFullscreenWindowStyle(int style, bool zoomed, RECT winRect, System.Drawing.Rectangle monitorBounds) {
  bool caption = (style & WS_CAPTION) == WS_CAPTION;
  // Maximized frames can extend beyond the monitor even without a visible taskbar.
  if (caption && (zoomed || (style & WS_THICKFRAME) != 0)) return false;
  return !caption && IsFullscreenRect(winRect, monitorBounds);
 }

 bool FullscreenActive() {
  int state;
  if (SHQueryUserNotificationState(out state) == 0 && (state == 2 || state == 3 || state == 4)) return true;
  IntPtr fg = GetForegroundWindow();
  if (fg == IntPtr.Zero || fg == hwnd || IsIconic(fg)) return false;
  if (GetClassName(fg, windowClass, windowClass.Capacity) == 0) return false;
  switch (windowClass.ToString()) {
   case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": return false;
  }
  RECT r;
  return GetWindowRect(fg, out r) && IsFullscreenWindowStyle(GetWindowLong(fg, GWL_STYLE),
   IsZoomed(fg), r, Forms.Screen.FromHandle(fg).Bounds);
 }

 void SetDndHidden(bool hide) {
  if (hide) AbortWalk();
  if (hide == dndHidden) return;
  dndHidden = hide;
  if (reminderDialog != null) {
   if (hide) reminderDialog.Hide();
   else {
    reminderDialog.ShowActivated=false;
    reminderDialog.Show();
   }
  }
  Opacity = hide ? 0 : 1;
  SetThrough(through);
  if (hide) EndFrames();
  else {
   lastActiveTime = prev = clock.Elapsed.TotalSeconds;
   if (!frozen && IsLoaded) CompositionTarget.Rendering += DrawFrame;
   EnsureAboveTaskbar();
  }
 }

 int guardTicks;
 void GuardTick(object sender, EventArgs args) {
  if (pomoState != PomoState.Off || pomoBanner != null) AdvancePomo(pomoClock.Elapsed.TotalSeconds);
  if (!measuring && hwnd != IntPtr.Zero) {
   double now=pomoClock.Elapsed.TotalSeconds;
   LivingTick(now);
   UtilityTick(now);
   CompanionGuard(now);
  }
  if (++guardTicks == 8) {
   guardTicks = 0;
   if (!IsMenuOpen) SetDndHidden(dndAuto && FullscreenActive());
  }
  if (hwnd != IntPtr.Zero && !measuring) ToolsTick(pomoClock.Elapsed.TotalSeconds);
  EnsureAboveTaskbar();
 }

 const int Chime = 6;
 const string FocusDone = "🍅 专注完成！休息 5 分钟伸个懒腰吧～";
 const string BreakDone = "☕ 休息结束～ 随时开启下一轮专注！";
 enum PomoState { Off = 0, Focus = 1, Break = 2 }
 readonly Stopwatch pomoClock = Stopwatch.StartNew();
 PomoState pomoState;
 double pomoEndAt, pomoBannerUntil;
 string pomoBanner;
 readonly Border pomoBadge = new Border { Visibility = Visibility.Collapsed, IsHitTestVisible = false };
 TextBlock pomoTrayLabel;
 int shownSeconds = -1;

 void StartPomoFocus(int minutes = 25) { SetPomo(PomoState.Focus, minutes); }
 void StartPomoBreak(int minutes = 5) { SetPomo(PomoState.Break, minutes); }
 void StopPomo() { SetPomo(PomoState.Off, 0); }

 void SetPomo(PomoState state, int minutes) {
  double now = pomoClock.Elapsed.TotalSeconds;
  pomoState = state;
  pomoEndAt = now + minutes * 60.0;
  pomoBanner = null;
  pomoBannerUntil = 0;
  shownSeconds = -1;
  UpdatePomoBadge(now);
  RefreshTrayMenu();
 }

 int RemainingSeconds(double now) { return Math.Max(0, (int)Math.Ceiling(pomoEndAt - now)); }

 string FormatPomoRemaining() {
  int seconds = RemainingSeconds(pomoClock.Elapsed.TotalSeconds);
  return string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
 }

 string PomoCaption() {
  return (pomoState == PomoState.Focus ? "🍅 专注中 " : "☕ 休息中 ") + FormatPomoRemaining();
 }

 void AdvancePomoForTest(double now) { AdvancePomo(now); }

 void AdvancePomo(double now) {
  if (pomoState != PomoState.Off && now >= pomoEndAt) {
   if (pomoState == PomoState.Focus) {
    pomoState = PomoState.Break;
    pomoEndAt = now + 300;
    pomoBanner = FocusDone;
    pomoBannerUntil = now + 5;
    focusDone++; Progress636();
    CelebrateFocus();
   } else {
    pomoState = PomoState.Off;
    pomoBanner = BreakDone;
    pomoBannerUntil = now + 4.5;
   }
   shownSeconds = -1;
   RefreshTrayMenu();
  }
  if (pomoBanner != null && now >= pomoBannerUntil) {
   pomoBanner = null;
   shownSeconds = -1;
  }
  UpdatePomoBadge(now);
 }

 // The interaction clock and composition callback are stopped during Pause.
 // Animate only the celebration, leaving frozen poses and pooled notes untouched.
 void CelebrateWhilePaused() {
  UIElement band = ensembleCount > 1 ? (UIElement)ensembleArt : artHost;
  var lift = new TranslateTransform();
  band.RenderTransform = lift;
  var hop = new DoubleAnimation(0, -side * .08, TimeSpan.FromSeconds(.22)) {
   AutoReverse = true, FillBehavior = FillBehavior.Stop, DecelerationRatio = 1
  };
  lift.BeginAnimation(TranslateTransform.YProperty, hop);
  int count = ensembleCount > 1 ? 4 : 3;
  for (int i = 0; i < count; i++) {
   var note = Label(i % 2 == 0 ? "♪" : "♫", side * .13, colors[i]);
   note.IsHitTestVisible = false;
   double x = seats.Count == 0 ? Width / 2 + (i - 1) * side * .28 : seats[i % seats.Count].cx;
   Canvas.SetLeft(note, x + (i % 2 == 0 ? -.12 : .12) * side);
   Canvas.SetTop(note, side * .85);
   root.Children.Add(note);
   var motion = new TranslateTransform();
   note.RenderTransform = motion;
   var duration = new Duration(TimeSpan.FromSeconds(.9 + .08 * i));
   var fade = new DoubleAnimation(1, 0, duration);
   fade.Completed += delegate { root.Children.Remove(note); };
   motion.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -side * .65, duration));
   note.BeginAnimation(UIElement.OpacityProperty, fade);
  }
 }

 void CelebrateFocus() {
  if (dndHidden) return;
  Wake(true);
  double t = clock.Elapsed.TotalSeconds;
  if (frozen) CelebrateWhilePaused();
  else if (ensembleCount > 1) {
   EnsembleFlourish();
   for (int i = 0; i < 4; i++) FeatureNote(t, (i - 1.5) * .09);
  } else {
   altitude = 18;
   bounceScale = 2.2;
   Touch(new Point(Canvas.GetLeft(art) + art.Width * .5, Canvas.GetTop(art) + art.Height * .2), true);
   for (int i = -1; i <= 1; i++) FeatureNote(t, i * .23);
  }
  if (sound) PlayRole(Chime);
 }

 static void StylePill(Border pill, string text, bool mint) {
  pill.CornerRadius = new CornerRadius(18);
  pill.Padding = new Thickness(13, 5, 13, 6);
  pill.BorderThickness = new Thickness(1);
  pill.Background = Ink(mint ? "#EDF8F2" : "#FFF3EE");
  pill.BorderBrush = Ink(mint ? "#B5DEC7" : "#F3C4B8");
  var label = Label(text, 14, mint ? "#24734E" : "#B84232");
  label.TextWrapping = TextWrapping.Wrap;
  label.TextAlignment = TextAlignment.Center;
  pill.Child = label;
 }

 void UpdatePomoBadge(double now) {
  if (pomoState == PomoState.Off && pomoBanner == null) {
   pomoBadge.Visibility = Visibility.Collapsed;
   if (companionBubble.Visibility == Visibility.Visible) PlaceBubble();
   return;
  }
  int seconds = RemainingSeconds(now);
  if (shownSeconds != seconds) {
   bool restyle = shownSeconds < 0;
   shownSeconds = seconds;
   bool mint = pomoBanner != null ? pomoBanner == BreakDone : pomoState == PomoState.Break;
   string text = pomoBanner ?? string.Format("{0} {1:00}:{2:00}", mint ? "☕" : "🍅", seconds / 60, seconds % 60);
   if (restyle) StylePill(pomoBadge, text, mint);
   else ((TextBlock)pomoBadge.Child).Text = text;
   if (trayMenu != null && pomoTrayLabel != null) pomoTrayLabel.Text = PomoCaption();
  }
  pomoBadge.Visibility = Visibility.Visible;
  Rect work = DockWork();
  double x0 = Math.Max(0, work.Left - Left), x1 = Math.Min(Width, work.Right - Left);
  double y0 = Math.Max(0, work.Top - Top), y1 = Math.Min(Height, work.Bottom - Top);
  double availW = x1 - x0;
  pomoBadge.MaxWidth = Math.Max(80, availW);
  pomoBadge.Measure(new Size(pomoBadge.MaxWidth, double.PositiveInfinity));
  Size size = pomoBadge.DesiredSize;
  double head = dockMode == DockMode.Taskbar || ensembleCount > 1 ?
   SeatY - DockWidth(DockMode.Taskbar) * 845 / 1024 : side * .86;
  Canvas.SetLeft(pomoBadge, ClampRange((Width - size.Width) / 2, x0, x1 - size.Width));
  if (companionBubble.Visibility == Visibility.Visible) PlaceBubble();
  else Canvas.SetTop(pomoBadge, ClampRange(head - size.Height - 6, y0, y1 - size.Height));
 }

 void ResetMusicTestSeats() {
  foreach (Seat s in seats) {
   s.strumAt = s.bellowsAt = s.singUntil = s.phrase = s.last = -5;
   s.angle = s.fromAngle = s.goalAngle = s.bellowsTarget = s.heat = 0;
   s.bellowsDir = 1;
   s.power = 1.0;
  }
 }

 void CheckMusicDynamics() {
  Seat guitar = seats.Find(delegate(Seat s) { return s.id == 0; });
  Seat accordion = seats.Find(delegate(Seat s) { return s.id == 2; });
  ClearNotes();
  ResetMusicTestSeats();
  ReleaseMeter();
  audioRefPeak = 0.95;
  lastMusicBeat = lastMusicNote = -1;
  ReactToPeak(12.0, .09f);
  double quietPower = musicBeatPower, quietLevel = musicLevel;
  double quietAngle = Math.Abs(guitar.goalAngle), quietBellows = Math.Abs(accordion.bellowsTarget), quietHeat = guitar.heat;
  if (lastMusicBeat != 12 || quietPower >= .55 || quietLevel <= 0 || quietAngle <= 0 ||
      quietBellows <= 0 || quietHeat <= 0 || activeNotes != 1) throw new Exception("Quiet dynamics");

  // Compare the same stroke direction and initial heat for both passages.
  ResetMusicTestSeats();
  ReactToPeak(13.0, .96f);
  double loudLevel = musicLevel;
  double loudAngle = Math.Abs(guitar.goalAngle), loudBellows = Math.Abs(accordion.bellowsTarget), loudHeat = guitar.heat;
  if (lastMusicBeat != 13 || musicBeatPower <= 1 || musicBeatPower <= quietPower * 1.8 ||
      loudLevel <= quietLevel || loudAngle <= quietAngle * 1.5 || loudBellows <= quietBellows * 1.5 ||
      loudHeat <= quietHeat * 1.5 || activeNotes != 3) throw new Exception("Chorus dynamics");

  for (int i = 1; i <= 25; i++) {
   double before = musicLevel;
   ReactToPeak(13 + i * .033, 0f);
   if (lastMusicBeat != 13 || Math.Abs(musicLevel - before * .86) > 1e-9)
    throw new Exception("Silent decay at " + i);
  }
  if (musicLevel >= .05) throw new Exception("Residual groove");
  Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
   "Quiet/chorus power={0:F9}/{1:F9} level={2:F9}/{3:F9} angle={4:F9}/{5:F9} bellows={6:F9}/{7:F9} heat={8:F9}/{9:F9} silence25={10:F9} lastBeat={11}",
   quietPower, musicBeatPower, quietLevel, loudLevel, quietAngle, loudAngle, quietBellows, loudBellows, quietHeat, loudHeat, musicLevel, lastMusicBeat));

  ReleaseMeter();
  musicPhase = 0;
  lastMusicBeat = lastMusicNote = -1;
  strikePower = singPower = 1.0;
  ResetMusicTestSeats();
  ensembleNoteCursor = 0;
 }

 void CheckMusicSuppression() {
  double savedSound = lastSound, savedNext = nextPeak, savedQuiet = eatQuietUntil, savedRetry = retryAt;
  // With no meter and no retry delay, a read would open the meter or schedule a retry.
  ReleaseMeter();
  nextPeak = eatQuietUntil = retryAt = 0;
  musicLevel = 0.5;
  audioFast = 0.8;
  lastMusicBeat = 10.0;
  double t = 11.0;
  for (int i = 0; i < 25; i++, t += .033) {
   lastSound = t;
   PollMusic(t);
   if (meter != null || retryAt != 0 || lastMusicBeat != 10.0)
    throw new Exception("Audio read or beat during self-audio suppression");
  }
  if (musicLevel >= .05 || Math.Abs(musicLevel - .5 * Math.Pow(.86, 25)) > 1e-9)
   throw new Exception("Suppressed music did not decay");
  Console.WriteLine("Suppressed level={0:F9} lastBeat={1}", musicLevel, lastMusicBeat);
  ReleaseMeter();
  lastMusicBeat = -1;
  lastSound = savedSound;
  nextPeak = savedNext;
  eatQuietUntil = savedQuiet;
  retryAt = savedRetry;
 }

 void CheckFeatures() {
  IMMDeviceEnumerator probe = null;
  try { probe = (IMMDeviceEnumerator)new MMDeviceEnumerator(); }
  finally { ReleaseAudioRef(probe); }
  for (int role = 0; role < 6; role++) {
   if (!AltPerformance(role, 1, 14, 0, 0, 0, 0).IsIdentity ||
       AltPerformance(role, .14, 14, .8, .9, .7, .2).IsIdentity)
    throw new Exception("Alternate performance " + role);
  }
  float peak = ReadSystemAudioPeak();
  ReleaseMeter();
  if (!(peak >= 0 && peak <= 1)) throw new Exception("Audio peak");
  var bounds = new System.Drawing.Rectangle(-1920,0,1920,1080);
  RECT r = new RECT { Left = -1920, Right = 0, Bottom = 1080 };
  if (!IsFullscreenRect(r,bounds)) throw new Exception("Fullscreen monitor");
  // Secondary monitor or auto-hidden taskbar: working area equals bounds.
  if (IsFullscreenWindowStyle(WS_CAPTION, true, r, bounds) ||
      IsFullscreenWindowStyle(WS_CAPTION | WS_THICKFRAME, false, r, bounds) ||
      !IsFullscreenWindowStyle(0, false, r, bounds)) throw new Exception("Fullscreen style");
  r.Bottom -= 40;
  if (IsFullscreenRect(r,bounds)) throw new Exception("Windowed monitor");
  bool oldThrough = through;
  foreach (bool value in new[] { true, false }) {
   SetThrough(value);
   SetDndHidden(true);
   if (through != value || Opacity != 0 || !dndHidden) throw new Exception("DND enter");
   SetDndHidden(false);
   if (through != value || Opacity != 1 || dndHidden) throw new Exception("DND exit");
  }
  SetThrough(oldThrough);
  musicReact = true;
  dndAuto = false;
  Save();
  string[] saved = File.ReadAllLines(prefs);
  if (saved.Length != 17 || saved[9] != "1" || saved[10] != "0") throw new Exception("Feature settings");
  for (int n = 7; n <= 11; n++) {
   var lines = new string[n];
   Array.Copy(saved, lines, n);
   musicReact = true; dndAuto = false;
   ReadFeaturePrefs(lines);
   if (musicReact != (n >= 10) || dndAuto != (n < 11)) throw new Exception("Feature restore " + n);
  }
  sound = true;
  SetEnsemble(6,false);
  if (seats.Count != 6) throw new Exception("Feature test stage");
  double priorSound = lastSound;
  forceSleep = true;
  ReactToPeak(9,.8f);
  if (!forceSleep || activeNotes != 0 || lastMusicBeat == 9) throw new Exception("Music woke manual sleep");
  forceSleep = false;
  lastInteract = clock.Elapsed.TotalSeconds - 301;
  ReactToPeak(10,.5f);
  Console.WriteLine("Peak 0.5 power={0:F9} notes={1}", musicBeatPower, activeNotes);
  if (musicBeatPower >= 1.20 || activeNotes != 1) throw new Exception("Single music note");
  ReactToPeak(10.1,.9f);
  if (activeNotes != 1 || lastMusicBeat != 10 || priorSound != lastSound) throw new Exception("Silent beat");
  foreach (Seat seat in seats) if (seat.last != 10) throw new Exception("Missing strike");
  ReactToPeak(11.0, .07f);
  if (lastMusicBeat != 11.0) throw new Exception("Quiet music beat");
  CheckMusicDynamics();
  CheckMusicSuppression();
  sound = false;
  ClearNotes();
  StartPomoFocus(25);
  if (pomoState != PomoState.Focus || pomoBadge.Visibility != Visibility.Visible) throw new Exception("Focus badge");
  AdvancePomoForTest(pomoEndAt - 1499);
  string focus = ((TextBlock)pomoBadge.Child).Text;
  if (focus != "🍅 24:59") throw new Exception("Focus countdown");
  double now = pomoEndAt + .1;
  AdvancePomoForTest(now);
  if (pomoState != PomoState.Break || pomoBanner != FocusDone || pomoBannerUntil <= now || activeNotes != 4)
   throw new Exception("Focus celebration");
  if (double.IsInfinity(pomoBadge.MaxWidth)) throw new Exception("Unbounded banner");
  FeaturePreview(focus, ((TextBlock)pomoBadge.Child).Text);
  AdvancePomoForTest(now + 5);
  if (((TextBlock)pomoBadge.Child).Text != "☕ 04:55") throw new Exception("Break countdown");
  AdvancePomoForTest(pomoEndAt + .1);
  if (pomoState != PomoState.Off || pomoBanner != BreakDone) throw new Exception("Break end");
  AdvancePomoForTest(pomoBannerUntil);
  if (pomoBadge.Visibility != Visibility.Collapsed) throw new Exception("Banner expiry");
  SetEnsemble(1,false);
  StartPomoFocus();
  AdvancePomoForTest(pomoEndAt);
  if (activeNotes != 3 || altitude != 18 || bounceScale != 2.2) throw new Exception("Solo celebration");
  Pause();
  StartPomoFocus(0);
  if (clock.IsRunning || !pomoClock.IsRunning) throw new Exception("Paused focus clock");
  GuardTick(null, EventArgs.Empty);
  if (!frozen || pomoState != PomoState.Break || pomoBanner != FocusDone) throw new Exception("Paused celebration");
  Pause();
  StopPomo();
  if (pomoState != PomoState.Off || pomoBadge.Visibility != Visibility.Collapsed) throw new Exception("Timer stop");
 }

 void FeaturePreview(string focus, string banner) {
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#F5F1FA"), null, new Rect(0,0,960,360));
   g.DrawRectangle(Ink("#423950"), null, new Rect(0,275,960,85));
   for (int i = 0; i < 6; i++) {
    g.PushTransform(new TranslateTransform(12 + i*156,275 - 156*845.0/1024));
    g.PushTransform(new ScaleTransform(156.0/N,156.0/N));
    RenderRoleFrame(g,seats[i].id,true,.14,-14,1,1,.92,0);
    g.Pop(); g.Pop();
   }
   var row = new StackPanel { Orientation = Orientation.Horizontal };
   foreach (string caption in new[] { focus, banner }) {
    var pill = new Border { Margin = new Thickness(6) };
    StylePill(pill, caption, false);
    row.Children.Add(pill);
   }
   row.Measure(new Size(960,120));
   row.Arrange(new Rect(row.DesiredSize));
   row.UpdateLayout();
   g.DrawRectangle(new VisualBrush(row),null,new Rect(new Point((960-row.ActualWidth)/2,54),row.RenderSize));
  }
  var bmp = new RenderTargetBitmap(960,360,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var png = new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp));
  using (var file = File.Create("features_check.png")) png.Save(file);
 }
}
