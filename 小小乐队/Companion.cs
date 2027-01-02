using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Band {
 readonly Border companionBubble = new Border {
  CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1),
  Padding = new Thickness(12, 5, 12, 6), IsHitTestVisible = false, Visibility = Visibility.Collapsed
 };
 readonly Border flashOverlay = new Border { Background = Brushes.White, Opacity = 0 };
 readonly TextBlock dizzyGlyph = Label("💫", 20, "#8556BF");
 readonly TextBlock peaceGlyph = Label("✌", 19, "#B17735");
 readonly RotateTransform orbit = new RotateTransform();
 double bubbleUntil, peaceUntil, nextTimeCheck, nextStatusCheck;
 void InitCompanion() {
  foreach (UIElement item in new UIElement[] { flashOverlay, dizzyGlyph, peaceGlyph }) {
   item.IsHitTestVisible = false;
   Panel.SetZIndex(item, 89);
   root.Children.Add(item);
  }
  dizzyGlyph.Visibility = peaceGlyph.Visibility = Visibility.Collapsed;
  dizzyGlyph.RenderTransformOrigin = new Point(.5, .5);
  dizzyGlyph.RenderTransform = orbit;
  Panel.SetZIndex(companionBubble, 92);
  root.Children.Add(companionBubble);
  companionBubble.MouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e) {
   e.Handled = true;
   DismissAlert();
  };
 }
 void DismissAlert() {
  if (!companionBubble.IsHitTestVisible) return;
  HideBubble();
  ShowNextAlert();
  RefreshTrayMenu();
 }
 void HideBubble() {
  companionBubble.Visibility = Visibility.Collapsed;
  companionBubble.IsHitTestVisible = false;
  bubbleUntil = 0;
 }
 void ShowBubble(string text, double seconds = 4.0, string bgHex = "#FFFDFC",
                 string borderHex = "#DFD3EE", string fgHex = "#44354F", bool persistent = false) {
  if (companionBubble.IsHitTestVisible && !persistent) return;
  var label = Label(text, 14, fgHex);
  label.TextWrapping = TextWrapping.Wrap;
  label.TextAlignment = TextAlignment.Center;
  bubbleRole=-1;
  companionBubble.Child = label;
  companionBubble.Background = Ink(bgHex);
  companionBubble.BorderBrush = Ink(borderHex);
  companionBubble.IsHitTestVisible = persistent;
  companionBubble.Visibility = Visibility.Visible;
  bubbleUntil = persistent ? double.PositiveInfinity : pomoClock.Elapsed.TotalSeconds + seconds;
  PlaceBubble();
  if (persistent) RefreshTrayMenu();
 }
 void PlaceBubble() {
  Rect work = DockWork();
  double left = Math.Max(0, work.Left - Left), right = Math.Min(Width, work.Right - Left);
  double top = Math.Max(0, work.Top - Top), bottom = Math.Min(Height, work.Bottom - Top);
  double availW = right - left;
  companionBubble.MaxWidth = Math.Max(80, availW);
  companionBubble.Measure(new Size(companionBubble.MaxWidth, double.PositiveInfinity));
  Size size = companionBubble.DesiredSize;
  bool badge = pomoBadge.Visibility == Visibility.Visible;
  double head = dockMode == DockMode.Taskbar || ensembleCount > 1 ?
   SeatY - DockWidth(DockMode.Taskbar) * 845 / 1024 : side * .86;
  double limit = head - 6;
  if (badge) {
   pomoBadge.Measure(new Size(pomoBadge.MaxWidth, double.PositiveInfinity));
   double h = pomoBadge.DesiredSize.Height;
   // At the top edge, move the countdown down just enough to keep the gap.
   double y = ClampRange(limit - h, top + size.Height + 4, bottom - h);
   Canvas.SetTop(pomoBadge, y);
   limit = y - 4;
  }
  Canvas.SetLeft(companionBubble, ClampRange(BubbleCenter() - size.Width / 2, left, right - size.Width));
  Canvas.SetTop(companionBubble, ClampRange(limit - size.Height, top, bottom - size.Height));
 }
 void CompanionGuard(double now) {
  if (!frozen && !dndHidden && !wide && !forceSleep) {
   if (now >= nextTimeCheck) {
    nextTimeCheck = now + 30;
    DateTime local = DateTime.Now;
    RefreshAccessory(local);
    if (Available && now>=bubbleUntil) CheckTimeAwareness(local);
   }
   if (now >= nextStatusCheck) {
    nextStatusCheck = now + 15;
    PollStatus();
   }
   if (now >= bubbleUntil && notices.Count > 0) ShowStatus(notices.Dequeue());
  }
  if (companionBubble.Visibility == Visibility.Visible) {
   if (now >= bubbleUntil) HideBubble();
   else if (pomoBadge.Visibility != Visibility.Visible) PlaceBubble();
  }
 }

 static readonly int[] birthdays = { 725, 305, 1130, 919, 424, 602 };
 static int BirthdayRoleOn(DateTime dt) { return Array.IndexOf(birthdays, dt.Month * 100 + dt.Day); }
 static bool IsLateNight(DateTime dt) { return dt.Hour < 5; }
 static double SleepSecondsAt(DateTime dt) { return IsLateNight(dt) ? 150.0 : 300.0; }
 double EffectiveSleepSeconds { get { return SleepSecondsAt(DateTime.Now); } }
 [Flags] enum WindowTime { None = 0, Morning = 1, Lunch = 2, Dinner = 4, Friday = 8, Night = 16 }
 static WindowTime TimeWindows(DateTime dt) {
  int m = dt.Hour * 60 + dt.Minute;
  if (IsLateNight(dt) || m>=1350) return WindowTime.Night;
  if (m >= 390 && m < 600) return WindowTime.Morning;
  if (m >= 690 && m < 810) return WindowTime.Lunch;
  WindowTime result = m >= 1080 && m < 1125 ? WindowTime.Dinner : WindowTime.None;
  if (dt.DayOfWeek == DayOfWeek.Friday && m >= 1050 && m < 1140) result |= WindowTime.Friday;
  return result;
 }
 string lastGreetDate, lastLunchDate, lastDinnerDate, lastFridayDate, lastBirthdayDate, lastNightDate;
 void CelebrateDay(bool birthday) {
  Wake();
  Gesture(GestureKind.Jump);
  double t = clock.Elapsed.TotalSeconds;
  for (int i = 0; i < 4; i++) FeatureNote(t, (i - 1.5) * .09);
  if (birthday && sound) PlayRole(Chime);
 }
 void CheckTimeAwareness(DateTime now) {
  if (companionBubble.IsHitTestVisible) return;
  string date = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
  int bRole = BirthdayRoleOn(now);

  if (bRole >= 0 && lastBirthdayDate != date) {
   lastBirthdayDate = date;
   CelebrateDay(true);
   ShowBubble("🎂 今天是" + names[bRole] + "的生日（" + string.Format("{0:00}.{1:00}", now.Month, now.Day) + "）！生日快乐呀 🎉", 7.0, "#FFF6E6", "#F3C88B", "#8F4F14");
  } else GreetRoutine(now,date);
 }

 enum GestureKind { Jump, Stretch, Hop, Nod, Tilt }
 GestureKind gesture;
 double gestureUntil;
 void Gesture(GestureKind kind) {
  gesture = kind;
  lastActiveTime = clock.Elapsed.TotalSeconds;
  gestureUntil = lastActiveTime + .72;
 }
 void CompanionPose(Seat seat, double t, ref double rotation, ref double shift, ref double lift) {
  LivingPose(seat,t,ref rotation,ref lift);
  if (Expression(seat,t) == Emote.Shy) { rotation += 6; lift += side * .025; }
  if (seat == dizzySeat && t < dizzyUntil) {
   rotation += 9.5 * Math.Sin(t * 14);
   shift += side * .04 * Math.Cos(t * 11);
  }
  if (t >= gestureUntil) return;
  double v = Math.Sin(Math.PI * (gestureUntil - t) / .72);
  if (gesture == GestureKind.Tilt) rotation += 10 * v;
  else if (gesture == GestureKind.Nod) { rotation += 5 * v; lift += side * .017 * v; }
  else {
   if (gesture == GestureKind.Stretch) rotation -= 6 * v;
   lift -= side * (gesture == GestureKind.Jump ? .095 : .05) * v;
  }
 }

 double teaseBoost = 1, dizzyUntil, dizzyCooldownUntil, prevAngle, accum, windowStart;
 Seat teaseSeat, dizzySeat;
 bool hasPrev, hasMouse;
 Point priorMouse;
 readonly Queue<Point> angleHistory = new Queue<Point>();
 static bool UpdateDizzyAccumulator(double angle, double now, ref double prevAngle, ref double accum,
                                    ref double windowStart, ref bool hasPrev) {
  if (!hasPrev || now - windowStart > 1.8) {
   hasPrev = true;
   prevAngle = angle;
   windowStart = now;
   accum = 0;
   return false;
  }
  double delta = angle - prevAngle;
  if (delta > Math.PI) delta -= 2 * Math.PI;
  if (delta < -Math.PI) delta += 2 * Math.PI;
  prevAngle = angle;
  if (Math.Abs(delta) < .003 || Math.Abs(delta) > 1.2) return false;
  accum += delta;
  return Math.Abs(accum) >= 4 * Math.PI - 1e-10;
 }
 bool TrackAngle(double angle, double t) {
  // Store angle samples, subtracting only the arcs that leave the sliding window.
  while (angleHistory.Count > 0 && t - angleHistory.Peek().X > 1.8) {
   Point old = angleHistory.Dequeue();
   if (angleHistory.Count == 0) hasPrev = false;
   else {
    Point first = angleHistory.Peek();
    windowStart = first.X;
    accum -= first.Y - old.Y;
   }
  }
  bool trigger = UpdateDizzyAccumulator(angle, t, ref prevAngle, ref accum, ref windowStart, ref hasPrev);
  double baseline = angleHistory.Count == 0 ? 0 : angleHistory.Peek().Y;
  angleHistory.Enqueue(new Point(t, baseline + accum));
  return trigger;
 }
 Point HeadAt(Seat seat) {
  if (seat != null) return new Point(seat.cx, SeatY - DockWidth(DockMode.Taskbar) * 1.25 * (845.0 / 1280 - .23));
  return new Point(Canvas.GetLeft(panel) + Canvas.GetLeft(art) + art.Width * .5,
                   Canvas.GetTop(panel) + Canvas.GetTop(art) + art.Height * .23);
 }
 void TrackMouseTease(double curWinX, double curWinY, double t, double dt) {
  var mouse = new Point(curWinX, curWinY);
  bool enabled = !dragging && !draggingEnsemble && !Sleeping && !wide && !frozen && !through;
  double speed = enabled && hasMouse ? (mouse - priorMouse).Length / (dt * side) : 0;
  priorMouse = mouse;
  hasMouse = enabled;
  Seat target = ensembleCount > 1 ? SeatAtX(curWinX) : null;
  if (hasPrev && teaseSeat != null && seats.Contains(teaseSeat) && (mouse - HeadAt(teaseSeat)).Length <= .85 * side)
   target = teaseSeat;
  Vector offset = mouse - HeadAt(target);
  double dist = offset.Length / side;
  Proximity(target,offset,speed,enabled,t,dt);
  double gain = dist < .72 ? 1 + 1.2 * ClampRange((speed - .8) / 3, 0, 1) : 1;
  teaseBoost += (gain - teaseBoost) * (1 - Math.Exp(-dt * (gain > teaseBoost ? 13 : 4)));
  if (target != teaseSeat || !enabled || dist < .12 || dist > .85 || t < dizzyCooldownUntil) {
   hasPrev = false;
   angleHistory.Clear();
  }
  teaseSeat = target;
  if (enabled && dist >= .12 && dist <= .85 && t >= dizzyCooldownUntil) {
   if (TrackAngle(Math.Atan2(offset.Y, offset.X), t)) {
    dizzySeat = target;
    dizzyUntil = t + 2.2;
    dizzyCooldownUntil = t + 4.5;
    ShowBubble("呜哇…转晕啦 💫", 2.4, "#F6F0FF", "#D3BEF5", "#6B42B0");
   }
  }
  dizzyGlyph.Visibility = t < dizzyUntil ? Visibility.Visible : Visibility.Collapsed;
  peaceGlyph.Visibility = t < peaceUntil ? Visibility.Visible : Visibility.Collapsed;
  if (t < dizzyUntil) {
   Point p = HeadAt(dizzySeat);
   orbit.Angle = t * 300;
   Canvas.SetLeft(dizzyGlyph, p.X - 10 + side * .23 * Math.Cos(t * 7));
   Canvas.SetTop(dizzyGlyph, p.Y - side * (.26 + .05 * Math.Sin(t * 7)) - 12);
  }
  if (t < peaceUntil) {
   Point p = HeadAt(ensembleCount > 1 ? SeatAtX(Width / 2) : null);
   Canvas.SetLeft(peaceGlyph, p.X + side * .22);
   Canvas.SetTop(peaceGlyph, p.Y - side * .26 - 14);
  }
 }

 const int WM_CLIPBOARDUPDATE = 0x031D;
 const uint CF_BITMAP = 2, CF_DIB = 8, CF_UNICODETEXT = 13;
 [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
 bool clipboardRegistered;
 double clipboardCooldownUntil;
 enum ClipboardKind { None, Screenshot, Text }
 static ClipboardKind ClassifyClipboard(bool hasBitmap, bool hasText) {
  return hasBitmap ? ClipboardKind.Screenshot : hasText ? ClipboardKind.Text : ClipboardKind.None;
 }
 static bool AcceptClipboard(ClipboardKind kind, double now, ref double until) {
  if (kind == ClipboardKind.None || now < until) return false;
  until = now + 4;
  return true;
 }
 void ClipboardChanged() {
  double now = pomoClock.Elapsed.TotalSeconds;
  if (frozen || dndHidden || wide || forceSleep || now < clipboardCooldownUntil) return;
  ClipboardKind kind = ClassifyClipboard(IsClipboardFormatAvailable(CF_BITMAP) || IsClipboardFormatAvailable(CF_DIB),
                                         IsClipboardFormatAvailable(CF_UNICODETEXT));
  if (!AcceptClipboard(kind, now, ref clipboardCooldownUntil)) return;
  Wake();
  if (kind == ClipboardKind.Screenshot) {
   flashOverlay.Width = Width;
   flashOverlay.Height = Height;
   flashOverlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.42, 0, TimeSpan.FromSeconds(.28)) {
    FillBehavior = FillBehavior.Stop
   });
   TriggerEmote(Emote.Surprised, clock.Elapsed.TotalSeconds, 1.6);
   peaceUntil = clock.Elapsed.TotalSeconds + 1.6;
   Gesture(GestureKind.Hop);
   ShowBubble("茄子 ✌ 拍好啦！", 2.6, "#FFF7EC", "#F1D4A6", "#8A5A12");
  } else {
   Gesture(GestureKind.Nod);
   ShowBubble("记下来啦 ✍️", 2.2, "#EEF6FF", "#BED6F4", "#2E5B94");
  }
 }

 [StructLayout(LayoutKind.Sequential)]
 struct SYSTEM_POWER_STATUS {
  public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
  public uint BatteryLifeTime, BatteryFullLifeTime;
 }
 [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
 [Flags] enum StatusNotice { None = 0, Low = 1, Plugged = 2, Offline = 4, Online = 8 }
 bool statusInit, lowBattery, previousAC, previousOnline;
 double breathOffset;
 double BreathTime(double t) { return breathOffset + (lowBattery ? .78 : 1) * t; }
 readonly Queue<StatusNotice> notices = new Queue<StatusNotice>();
 static StatusNotice EvaluatePowerAndNet(bool hasBattery, bool onAC, int percent, bool online,
                                        ref bool hasInit, ref bool prevLowBat, ref bool prevAC, ref bool prevOnline) {
  bool low = hasBattery && !onAC && percent < 20;
  StatusNotice result = low && !prevLowBat ? StatusNotice.Low : StatusNotice.None;
  if (hasInit && hasBattery && !prevAC && onAC) result |= StatusNotice.Plugged;
  if (hasInit && online != prevOnline) result |= online ? StatusNotice.Online : StatusNotice.Offline;
  hasInit = true;
  prevLowBat = low;
  prevAC = !hasBattery || onAC;
  prevOnline = online;
  return result;
 }
 void PollStatus() {
  SYSTEM_POWER_STATUS s;
  bool battery = GetSystemPowerStatus(out s) && (s.BatteryFlag & 128) == 0 &&
                 s.BatteryLifePercent <= 100 && s.ACLineStatus <= 1;
  bool online;
  try { online = System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(); }
  catch (System.Net.NetworkInformation.NetworkInformationException) { online = previousOnline; }
  double t = clock.Elapsed.TotalSeconds, phase = BreathTime(t);
  StatusNotice changes = EvaluatePowerAndNet(battery, s.ACLineStatus == 1, s.BatteryLifePercent, online,
                                            ref statusInit, ref lowBattery, ref previousAC, ref previousOnline);
  breathOffset += phase - BreathTime(t);
  foreach (StatusNotice n in new[] { StatusNotice.Low, StatusNotice.Plugged, StatusNotice.Offline, StatusNotice.Online })
   if ((changes & n) != 0) notices.Enqueue(n);
 }
 void ShowStatus(StatusNotice n) {
  switch (n) {
   case StatusNotice.Low:
    TriggerEmote(Emote.Surprised, clock.Elapsed.TotalSeconds, 1.4);
    Gesture(GestureKind.Hop);
    ShowBubble("电量告急…快插电 🪫", 4.5, "#FFF0F0", "#F0B9B9", "#A63A3A"); break;
   case StatusNotice.Plugged:
    Gesture(GestureKind.Hop);
    ShowBubble("满血复活 ⚡", 3.2, "#EDFAF0", "#B2DFBE", "#247040"); break;
   case StatusNotice.Offline:
    Gesture(GestureKind.Tilt);
    ShowBubble("咦？好像断网啦 ❓", 4.0, "#F5F2FA", "#CFC5E3", "#5A4A7A"); break;
   case StatusNotice.Online:
    Gesture(GestureKind.Hop);
    ShowBubble("网络回来啦 ✨", 3.0, "#EDFAF0", "#B2DFBE", "#247040"); break;
  }
 }

 void CheckCompanionA() {
  int[] dates = { 725, 305, 1130, 919, 424, 602 };
  for (int i = 0; i < dates.Length; i++)
   if (BirthdayRoleOn(new DateTime(2026, dates[i] / 100, dates[i] % 100)) != i || names[i] != "生醒亮糊虎远"[i].ToString())
    throw new Exception("Birthday " + i);
  var friday = new DateTime(2026, 1, 2);
  if (BirthdayRoleOn(friday) != -1 || SleepSecondsAt(friday) != 150 || SleepSecondsAt(friday.AddHours(5)) != 300 ||
      EffectiveSleepSeconds != SleepSecondsAt(DateTime.Now)) throw new Exception("Companion clock");
  for (int i = 0; i < 1440; i++) {
   DateTime sample = friday.AddMinutes(i);
   int hm = sample.Hour * 100 + sample.Minute;
   WindowTime expected = hm < 500 || hm >= 2230 ? WindowTime.Night : hm >= 630 && hm < 1000 ? WindowTime.Morning :
    hm >= 1130 && hm < 1330 ? WindowTime.Lunch : hm >= 1800 && hm < 1845 ? WindowTime.Dinner : WindowTime.None;
   if (TimeWindows(sample.AddDays(1)) != expected) throw new Exception("Saturday " + hm);
   if (hm >= 1730 && hm < 1900) expected |= WindowTime.Friday;
   if (TimeWindows(sample) != expected) throw new Exception("Friday " + hm);
  }
  foreach (double step in new[] { .02, .08 }) {
   double angle = 0, total = 0, start = 0;
   bool has = false;
   for (int i = 0; i <= 64; i++) {
    double a = i * Math.PI / 16;
    bool hit = UpdateDizzyAccumulator(Math.Atan2(Math.Sin(a), Math.Cos(a)), i * step, ref angle, ref total, ref start, ref has);
    if (hit != (i == 64 && step == .02)) throw new Exception("Dizzy threshold");
   }
  }
  // A clockwise gesture starting late in an existing window must still count.
  for (int i = 0; i <= 100; i++) {
   double a = -Math.Max(0, i - 36) * Math.PI / 16;
   if (TrackAngle(Math.Atan2(Math.Sin(a), Math.Cos(a)), i * .02) != (i == 100))
    throw new Exception("Sliding dizzy window");
  }
  hasPrev = false;
  angleHistory.Clear();
  double until = 0;
  if (ClassifyClipboard(true, true) != ClipboardKind.Screenshot || ClassifyClipboard(true, false) != ClipboardKind.Screenshot ||
      ClassifyClipboard(false, true) != ClipboardKind.Text || ClassifyClipboard(false, false) != ClipboardKind.None ||
      AcceptClipboard(ClipboardKind.None, 1, ref until) || !AcceptClipboard(ClipboardKind.Text, 1, ref until) ||
      AcceptClipboard(ClipboardKind.Screenshot, 4.99, ref until) || !AcceptClipboard(ClipboardKind.Screenshot, 5, ref until))
   throw new Exception("Clipboard formats or cooldown");
  bool init = false, low = false, ac = false, net = false;
  if (EvaluatePowerAndNet(false,false,0,true,ref init,ref low,ref ac,ref net) != StatusNotice.None ||
      EvaluatePowerAndNet(true,false,20,true,ref init,ref low,ref ac,ref net) != StatusNotice.None ||
      EvaluatePowerAndNet(true,false,19,true,ref init,ref low,ref ac,ref net) != StatusNotice.Low || !low ||
      EvaluatePowerAndNet(true,false,15,true,ref init,ref low,ref ac,ref net) != StatusNotice.None ||
      EvaluatePowerAndNet(true,true,15,true,ref init,ref low,ref ac,ref net) != StatusNotice.Plugged || low ||
      EvaluatePowerAndNet(true,true,40,false,ref init,ref low,ref ac,ref net) != StatusNotice.Offline ||
      EvaluatePowerAndNet(true,true,40,true,ref init,ref low,ref ac,ref net) != StatusNotice.Online)
   throw new Exception("Power/network transitions");

  ResizePet(180);
  SetDockMode(DockMode.Taskbar);
  ShowBubble("早安呀～ 伸个懒腰，今天也要加油！");
  double y = Canvas.GetTop(companionBubble);
  if (companionBubble.IsHitTestVisible || double.IsInfinity(companionBubble.MaxWidth) ||
      companionBubble.DesiredSize.Width <= 0 || Panel.GetZIndex(companionBubble) != 92)
   throw new Exception("Bubble layout");
  StartPomoFocus(25);
  root.Measure(new Size(Width, Height));
  root.Arrange(new Rect(0, 0, Width, Height));
  double above = Canvas.GetTop(companionBubble);
  if (pomoBadge.Visibility != Visibility.Visible || above >= y || above < 0 || companionBubble.ActualHeight <= 0 ||
      above + companionBubble.ActualHeight > Canvas.GetTop(pomoBadge) || companionBubble.ActualWidth > companionBubble.MaxWidth)
   throw new Exception("Bubble overlap");
  ResizePet(100);
  ShowBubble("🍜 晚饭时间到啦，辛苦啦，去吃点好吃的吧～", 4, "#FFFDFC", "#DFD3EE", "#44354F", true);
  UpdatePomoBadge(pomoClock.Elapsed.TotalSeconds);
  if (!companionBubble.IsHitTestVisible || Canvas.GetTop(companionBubble) + companionBubble.DesiredSize.Height >
      Canvas.GetTop(pomoBadge) || Canvas.GetTop(pomoBadge) + pomoBadge.DesiredSize.Height > SeatY)
   throw new Exception("Small persistent bubble");
  StopPomo();
  HideBubble();
 }
}


partial class Band {
 enum AccessoryMode { Auto, None, Xmas, Cny, Party, BirthdayStar = 5, Animal = 6 }
 AccessoryMode accessoryMode, currentAccessory = AccessoryMode.None;
 static int BirthdayWindowRoleOn(DateTime dt) {
  int role = BirthdayRoleOn(dt);
  if (role < 0 && dt.Date > DateTime.MinValue) role = BirthdayRoleOn(dt.AddDays(-1));
  if (role < 0 && dt.Date < DateTime.MaxValue.Date) role = BirthdayRoleOn(dt.AddDays(1));
  return role;
 }
 static bool IsChristmasWindow(DateTime dt) {
  return dt.Month == 12 && dt.Day >= 24 && dt.Day <= 26;
 }
 static bool IsNewYearWindow(DateTime dt) {
  return (dt.Month == 12 && dt.Day == 31) || (dt.Month == 1 && dt.Day <= 2);
 }
 static readonly ChineseLunisolarCalendar lunarCal = new ChineseLunisolarCalendar();
 static bool IsLunarNewYearWindow(DateTime dt) {
  if (dt < lunarCal.MinSupportedDateTime || dt > lunarCal.MaxSupportedDateTime) return false;
  for (int ly=dt.Year; ly<=dt.Year+1; ly++) {
   try {
    DateTime cny = lunarCal.ToDateTime(ly,1,1,0,0,0,0).Date;
    if (Math.Abs((dt.Date-cny).TotalDays) <= 1) return true;
   } catch (ArgumentOutOfRangeException) { continue; }
  }
  return false;
 }
 static AccessoryMode ResolveAccessory(AccessoryMode mode, DateTime now) {
  if (mode != AccessoryMode.Auto) return mode;
  if (BirthdayWindowRoleOn(now) >= 0) return AccessoryMode.Party;
  if (IsChristmasWindow(now)) return AccessoryMode.Xmas;
  if (IsNewYearWindow(now) || IsLunarNewYearWindow(now)) return AccessoryMode.Cny;
  return AccessoryMode.None;
 }
 int currentBirthdayRole = -1;
 AccessoryMode AccessoryForRole(int r) {
  if (currentAccessory == AccessoryMode.Party && currentBirthdayRole == r) return AccessoryMode.BirthdayStar;
  return currentAccessory;
 }
 void RefreshAccessory(DateTime now) {
  AccessoryMode next=ResolveAccessory(accessoryMode,now);
  int nextBirthRole = BirthdayRoleOn(now);
  if (next==currentAccessory && nextBirthRole==currentBirthdayRole) return;
  SetAccessory(next,nextBirthRole);
  pId=-1;
  if (ensembleCount>1) RenderEnsemble(clock.Elapsed.TotalSeconds,0,double.NaN,double.NaN);
  else if (!wide) Perform(clock.Elapsed.TotalSeconds,0);
  art.InvalidateVisual();
 }

 enum Emote { None, Happy, Shy, Pout, Surprised }
 Emote activeEmote, lastExpression;
 double emoteUntil, liftStarted;
 bool poutShown;
 readonly Queue<double>[] pats = Array.ConvertAll(new int[6], delegate(int n) { return new Queue<double>(); });
 void TriggerEmote(Emote emote,double now,double duration) {
  activeEmote=emote;
  emoteUntil=now+duration;
  foreach (Seat s in seats) { s.activeEmote=emote; s.emoteUntil=emoteUntil; }
 }
 Emote Expression(Seat s,double t) {
  if (s!=null) return t<s.emoteUntil ? s.activeEmote : Emote.None;
  return t<emoteUntil ? activeEmote : Emote.None;
 }
 void RecordPat(Seat s,double t) {
  patsTotal++; Progress636();
  Queue<double> history=pats[s==null ? id : s.id];
  while (history.Count>0 && t-history.Peek()>8) history.Dequeue();
  history.Enqueue(t);
  if (history.Count<5) return;
  history.Clear();
  if (s==null) TriggerEmote(Emote.Shy,t,2.6);
  else { s.activeEmote=Emote.Shy; s.emoteUntil=t+2.6; }
  ShowBubble("诶嘿…别一直摸啦 ///",2.6,"#FFF1F5","#F2C6D3","#A34264");
 }
 void CheckLiftPout(double t) {
  if (poutShown || t-liftStarted<=4) return;
  poutShown=true;
  TriggerEmote(Emote.Pout,t,2.6);
  art.InvalidateVisual();
  ShowBubble("快放我下来！",2.6);
 }

 readonly int[] affection = new int[6];
 static int AffectionLevel(int xp) {
  return xp>=360 ? 5 : xp>=220 ? 4 : xp>=120 ? 3 : xp>=50 ? 2 : 1;
 }
 void ReadCompanionPrefs(string[] lines) {
  Array.Clear(affection,0,6);
  int v;
  if (lines.Length>11) {
   string[] values=lines[11].Split(',');
   if (values.Length==6) for (int i=0;i<6;i++)
    if (int.TryParse(values[i],out v) && v>=0) affection[i]=v;
  }
  accessoryMode=lines.Length>12 && int.TryParse(lines[12],out v) && v>=0 && v<=6 ? (AccessoryMode)v : AccessoryMode.Auto;
  sedentaryEnabled=lines.Length<=14 || lines[14]!="0";
  nowPlayingEnabled=lines.Length<=15 || lines[15]!="0";
  walkEnabled=lines.Length<=13 || lines[13]!="0";
 }
 int GrantSnack(int r,int points) {
  int before=AffectionLevel(affection[r]);
  affection[r]=Math.Min(int.MaxValue-points,affection[r])+points;
  int after=AffectionLevel(affection[r]);
  return after>before ? after : 0;
 }
 readonly TextBlock snackIcon=Label("",26,"#B25B37");
 bool snackActive;
 static readonly string[] treats={"🍬 糖果","☕ 咖啡","🍰 蛋糕"};
 static readonly string[] replies={"好甜呀，分你一半～","好香！又有精神排练啦～","这块蛋糕好好吃呀！"};
 static readonly string[] milestones={"",""," 下次也一起听歌吧～"," 给你留了前排的座位！"," 新歌第一个唱给你听！"," 你是我们永远的乐队搭档！"};
 void FeedSnack(int index) {
  if (wide || dragging || draggingEnsemble || fileHover || dndHidden) return;
  if (frozen) Pause();
  Wake();
  FoodNotice("");
  CancelScene(); feedsTotal++; Progress636();
  snackActive=success=true;
  snackIcon.Text=treats[index].Split(' ')[0];
  foodSeat=ensembleCount>1 ? SeatAtX(Width/2) : null;
  int level=0;
  if (ensembleCount==1) level=GrantSnack(id,10);
  else foreach (Seat s in seats) level=Math.Max(level,GrantSnack(s.id,6));
  Save();
  TriggerEmote(Emote.Happy,eatStart,2.8);
  PlayEat();
  ShowBubble(level>0 ? "🎉 好感度升到 Lv."+level+"！"+milestones[level] : replies[index],3.1,"#FFF1F5","#F2C6D3","#A34264");
 }
 double SnackMouthX(double cx) {
  if (IsPeek) return cx;
  int r=foodSeat==null ? id : foodSeat.id;
  bool sit=dockMode==DockMode.Taskbar;
  bool alt=sit && UseAltSit(r,WantRight(r,foodSeat==null ? 0 : seats.IndexOf(foodSeat),ensembleCount));
  EyeOverlay[] eyes=!sit ? seatEyeOverlays[r] : alt ? sitAltEyeOverlays[r] : sitEyeOverlays[r];
  double ratio=eyes.Length==0 ? (alt ? .56 : .44) : (eyes[0].Cx+eyes[1].Cx)/2/(sit ? 1024 : 1254);
  return cx+(ratio-.5)*(sit ? DockWidth(DockMode.Taskbar) : side);
 }
 void FlySnack(double cx,double mouth,double ceiling,double elapsed) {
  double u=ClampRange(elapsed/.48,0,1);
  snackIcon.Visibility=u<1 ? Visibility.Visible : Visibility.Collapsed;
  Rect work=DockWork();
  double sign=Left+cx>work.Left+work.Width/2 ? -1 : 1;
  Canvas.SetLeft(snackIcon,cx-14+sign*side*.58*(1-u));
  Canvas.SetTop(snackIcon,Math.Max(ceiling,mouth-18-side*(.38*(1-u)+.24*Math.Sin(Math.PI*u))));
  snackIcon.Opacity=1-u*u*u;
 }

 void AddCompanionRows(StackPanel stack) {
  var strip=TrayRow(0);
  strip.Width=274;
  strip.Margin=new Thickness(0,6,0,5);
  string[] labels={"自动","无","圣诞","围巾","派对","寿星","动物"};
  foreach (AccessoryMode option in Enum.GetValues(typeof(AccessoryMode))) {
   AccessoryMode choice=option;
   bool selected=accessoryMode==choice;
   var chip=TrayButton(labels[(int)choice],274.0/7.0,27,delegate {
    accessoryMode=choice; RefreshAccessory(DateTime.Now); Save(); RefreshTrayMenu();
   },selected ? "#7951AF" : "#F3EDF9",selected ? "#FFFFFF" : "#524363",selected ? "#69429F" : "#E9DDF8");
   ((TextBlock)chip.Child).FontSize=11;
   chip.ToolTip=new[]{"自动换装","不戴配饰","圣诞帽","新年围巾","生日帽","寿星皇冠（预览）","动物塑（鲨鱼/猫/恐龙/小鸟/猫头鹰/老虎）"}[(int)choice];
   strip.Children.Add(chip);
  }
  stack.Children.Add(strip);
  var row=TrayRow(0);
  row.Width=274;
  row.Margin=new Thickness(0,0,0,4);
  for(int i=0;i<3;i++) {
   int n=i;
   var snack=TrayButton(treats[i],88,28,AfterTrayClose(()=>FeedSnack(n)),"#FFF1E6","#8A4E27","#FFE2CA");
   if(i>0) snack.Margin=new Thickness(5,0,0,0);
   row.Children.Add(snack);
  }
  stack.Children.Add(row);

 }

 bool walkEnabled=true, walking;
 double nextWalk, walkFrom, walkTo, walkStart, walkDuration;
 readonly DrawingGroup walkDrawing=new DrawingGroup();
 bool CanWalk(double t) {
  return curtain==null && sceneA<0 && offer<0 && walkEnabled && AccessoryForRole(id)!=AccessoryMode.Animal && ensembleCount==1 && dockMode==DockMode.Taskbar && !Sleeping && !forceSleep &&
   !frozen && !dndHidden && !dragging && !armed && !IsMenuOpen && !relaying && !wide && !fileHover &&
   !eatActive && !measuring && t-lastInteract>8;
 }
 static bool WalkDestination(Rect work,double width,double start,double delta,out double target) {
  target=ClampRange(start+delta,work.Left,work.Right-width);
  double distance=Math.Abs(target-start);
  return width<=work.Width && distance>=140 && distance<=260;
 }
 void ScheduleWalk(double t) { nextWalk=t+55+40*random.NextDouble(); }
 bool BeginWalk(double t) {
  if (!CanWalk(t) || vidFrames[id]==null || walkFrames[id]==null) return false;
  Rect work=DockWork();
  double dx=random.Next(140,261)*(random.Next(2)==0 ? -1 : 1);
  if (!WalkDestination(work,Width,Left,dx,out walkTo) && !WalkDestination(work,Width,Left,-dx,out walkTo)) {
   // The relay window has wide transparent wings. Trim only empty space at the screen edge.
   double mid=Left+Width/2, compact=Math.Min(Width,DockWidth(DockMode.Taskbar)+240);
   double start=mid-compact/2;
   if (!WalkDestination(work,compact,start,dx,out walkTo) && !WalkDestination(work,compact,start,-dx,out walkTo)) return false;
   Width=compact; Left=start; Canvas.SetLeft(panel,Width/2-.74*side);
  }
  walkFrom=Left; walkStart=t; walkDuration=1.6+random.NextDouble();
  walking=true;
  turn.Angle=sway.X=sway.Y=0; breath.ScaleX=breath.ScaleY=1;
  return true;
 }
 void AbortWalk() {
  if (!walking) return;
  walking=false;
  ScheduleWalk(clock.Elapsed.TotalSeconds);
  pId=-1;
  UpdateDockVisual(0);
  Perform(clock.Elapsed.TotalSeconds,0);
  art.InvalidateVisual();
 }
 bool TickWalk(double t) {
  if (!walking) {
   if (nextWalk==0) ScheduleWalk(t);
   if (t<nextWalk || !CanWalk(t)) return false;
   if (!BeginWalk(t)) { ScheduleWalk(t); return false; }
  }
  if (!CanWalk(t)) { AbortWalk(); return false; }
  double elapsed=t-walkStart, travel=elapsed-.7, finish=1.4+walkDuration;
  if (elapsed>=finish) {
   Left=walkTo; AbortWalk(); Save(); return false;
  }
  double u=ClampRange(travel/walkDuration,0,1);
  Left=walkFrom+(walkTo-walkFrom)*(.5-.5*Math.Cos(Math.PI*u));
  double k=side*1.22/heights[id], w=DockWidth(DockMode.Taskbar);
  using (var g=walkDrawing.Open()) {
   double edge=Math.Min(elapsed,finish-elapsed);
   // Lift the seated pose into the first video frame without a lingering double silhouette.
   double blend=Smooth5(ClampRange((edge-.045)/.05,0,1));
   if (blend<1) {
    g.PushOpacity(1-blend);
    g.PushTransform(new TranslateTransform(0,-side*.068*Smooth5(ClampRange(edge/.09,0,1))));
    g.PushTransform(new ScaleTransform(w/N,w/N));
    RenderRoleFrame(g,id,true,1,0,0,0,0,0,UseAltSit(id,WantRight(id,0,1)));
    g.Pop(); g.Pop(); g.Pop();
   }
   g.PushOpacity(blend);
   g.PushTransform(new TranslateTransform(w/2,w*845/1024+k*.018));
   g.PushTransform(new ScaleTransform(walkTo<walkFrom ? -k : k,k));
   g.PushTransform(new TranslateTransform(0,-ground));
   if (travel<0) StandOrSit(g,id,0,(elapsed-.08)/.62,false,0,0,0,0);
   else if (travel<walkDuration) PersonSide(g,id,0,travel*2.5,1,0,0);
   else StandOrSit(g,id,0,(travel-walkDuration)/.62,true,0,0,0,0);
   g.Pop(); g.Pop(); g.Pop(); g.Pop();
  }
  art.InvalidateVisual();
  return true;
 }

 static void CheckHolidayWindow(DateTime center, AccessoryMode mode) {
  for (int offset=-2; offset<=2; offset++) {
   DateTime day = center.AddDays(offset);
   if (ResolveAccessory(AccessoryMode.Auto,day) != (Math.Abs(offset)<=1 ? mode : AccessoryMode.None))
    throw new Exception("Holiday boundary " + day);
   if (mode == AccessoryMode.Party && BirthdayRoleOn(day) != (offset==0 ? BirthdayRoleOn(center) : -1))
    throw new Exception("Birthday greeting " + day);
  }
 }
 void CheckStartupAccessories() {
  for(int i=0;i<seasonal.Length;i++)
   if(seasonal[i]!=null && !Array.Exists(new[]{0,1,2,3,4,5},r=>(int)AccessoryForRole(r)==i))
    throw new Exception("Inactive seasonal art loaded at startup");
 }
 void CheckSleepAccessory(int role,ImageSource expected) {
  var drawing=new DrawingGroup();
  using(var g=drawing.Open()) DrawAccessory(g,role,false,true,true);
  Drawing item=drawing;
  while(item is DrawingGroup) item=((DrawingGroup)item).Children[0];
  if(((ImageDrawing)item).ImageSource!=expected) throw new Exception("Sleep accessory " + role);
 }
 int[] PosePixels(int role, bool sit, bool alt, bool active, double blinkAndSwing, Emote mood=Emote.None) {
  var visual = new DrawingVisual();
  double power = active ? 1 : 0;
  using(var g = visual.RenderOpen()) {
   g.PushTransform(new TranslateTransform(16,48));
   g.PushTransform(new ScaleTransform(160.0/N,160.0/N));
   RenderRoleFrame(g,role,sit,active ? .14 : 1.0,14*power,power,power,.92*power,blinkAndSwing,alt,blinkAndSwing,.14,mood);
   g.Pop();
   g.Pop();
  }
  var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(192,256,96,96,PixelFormats.Pbgra32);
  bitmap.Render(visual);
  var pixels = new int[192*256];
  bitmap.CopyPixels(pixels,192*4,0);
  if(!Array.Exists(pixels, pixel => (pixel >> 24) != 0))
   throw new Exception("Empty pose " + role + " sit=" + sit + " alt=" + alt);
  return pixels;
 }

 void CheckDualForms() {
  routine=Routine.None;
  activeWeather=WeatherMode.Off;
  string legacy=System.IO.File.ReadAllText(prefs);
  foreach(string invalid in new[]{"highFives=1","memberForm=0,1","memberForm=0,0,2,0,0,0"}) {
   System.IO.File.WriteAllText(StatePath,invalid);
   memberForm[0]=RoleForm.Vocal;
   Load636();
   Require636(System.Linq.Enumerable.SequenceEqual(memberForm,defaultMemberForms),"legacy forms");
  }
  SetAccessory(AccessoryMode.Animal,-1);
  for(int r=0;r<6;r++) {
   var animal=PosePixels(r,true,false,true,0);
   ToggleMemberForm(r);
   Require636(System.Linq.Enumerable.SequenceEqual(animal,PosePixels(r,true,false,true,1)),"animal priority");
  }
  SetAccessory(AccessoryMode.None,-1);
  SetGlobalForm(RoleForm.Vocal);
  for(int r=0;r<6;r++) Require636(memberForm[r]==RoleForm.Vocal && SoundSlotForRole(r)==(r==5 ? 5 : 1),"vocal");
  SetGlobalForm(RoleForm.Instrument);
  for(int r=0;r<6;r++) Require636(memberForm[r]==RoleForm.Instrument && SoundSlotForRole(r)==new[]{0,9,2,10,11,12}[r],"instrument");
  for(int slot=0;slot<=12;slot++) {
   Require636(slot<6 || SoundSlotForRole(slot)==slot,"effect");
   for(int k=0;k<5;k++) {
    EnsureClip(slot,k);
    byte[] wav=clips[slot,k];
    Require636(BitConverter.ToInt32(wav,0)==0x46464952 && BitConverter.ToInt32(wav,40)==wav.Length-44 &&
     Array.FindIndex(wav,44,b=>b!=0)>=44,"wave "+slot);
   }
  }
  ResetDefaultForms();
  for(int r=0;r<6;r++) {
   Require636(!IsAltForm(r),"reset");
   ToggleMemberForm(r);
  }
  defaultMemberForms.CopyTo(memberForm,0);
  Load636();
  Require636(System.IO.File.ReadAllText(prefs)==legacy,"legacy prefs changed");
  EnsureAltFormArt();
  var sheet=new DrawingVisual();
  using(var g=sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#EEEAF9"),null,new Rect(0,0,1600,380));
   g.DrawRectangle(Ink("#302C43"),null,new Rect(0,239,1600,141));
   for(int r=0;r<6;r++) {
    Require636(IsAltForm(r),"toggle persistence");
    foreach(var image in new[]{altFormFull[r],altFormSit[r],altFormAlt[r]}) {
     bool free=image==altFormFull[r];
     Require636(image!=null && image.PixelWidth==(free ? 1254 : 1024) && image.PixelHeight==(free ? 1254 : 1280),"form dimensions");
     bool alt=image==altFormAlt[r];
     SetAccessory(AccessoryMode.None,-1);
     var plain=PosePixels(r,!free,alt,false,0);
     Require636(!System.Linq.Enumerable.SequenceEqual(plain,PosePixels(r,!free,alt,true,0)),"form motion");
     if(r!=1) Require636(!System.Linq.Enumerable.SequenceEqual(plain,PosePixels(r,!free,alt,false,1)),"form blink "+r);
     Require636(!singerLayers.ContainsKey(image),"sliced form");
     foreach(var hat in new[]{AccessoryMode.Xmas,AccessoryMode.Cny,AccessoryMode.Party,AccessoryMode.BirthdayStar}) {
      SetAccessory(hat,-1);
      Require636(!System.Linq.Enumerable.SequenceEqual(plain,PosePixels(r,!free,alt,false,0)),"form overlay "+hat);
     }
    }
    SetAccessory(AccessoryMode.None,-1);
    g.PushTransform(new TranslateTransform((r+.5)*1600/6-122,239-244*845.0/1024));
    g.PushTransform(new ScaleTransform(244.0/N,244.0/N));
    RenderRoleFrame(g,r,true,.14,14,1,1,.9,0,false,0,.14);
    g.Pop(); g.Pop();
   }
  }
  var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1600,380,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
  enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
  using(var f=System.IO.File.Create("dual_form_check.png")) enc.Save(f);
  ResetDefaultForms();
 }

 void CheckAnimalPose(int role, bool sit, bool alt) {
  var idle = PosePixels(role,sit,alt,false,0);
  var active = PosePixels(role,sit,alt,true,0);
  var blinking = PosePixels(role,sit,alt,true,1);
  string pose = role + " sit=" + sit + " alt=" + alt;
  // Only the side badge may change. Compare every pixel outside its bounds.
  double scale=160.0/(sit ? 1024 : 1254);
  double center=!sit ? freeCenter[role] : alt ? 1024-hatPlacement[role,0]+altCorrection[role] : hatPlacement[role,0];
  double badgeX=16+scale*(center+(alt ? -272 : sit ? 272 : 345));
  double badgeY=48+scale*(sit ? 238 : 275);
  foreach(var mood in new[]{Emote.Happy,Emote.Shy,Emote.Pout,Emote.Surprised}) {
   var pixels=PosePixels(role,sit,alt,false,0,mood);
   int changed=0;
   for(int i=0;i<pixels.Length;i++) {
    if(pixels[i]==idle[i]) continue;
    if(Math.Abs(i%192-badgeX)>12 || Math.Abs(i/192-badgeY)>12)
     throw new Exception("Animal face changed " + pose + " " + mood);
    changed++;
   }
   Require636(changed>0,"missing animal badge "+pose+" "+mood);
  }
  if(System.Linq.Enumerable.SequenceEqual(idle,active)) throw new Exception("Static animal " + pose);
  if(!System.Linq.Enumerable.SequenceEqual(active,blinking)) throw new Exception("Human overlay on animal " + pose);
 }

 void CheckCompanionB() {
  var savedAccessory=currentAccessory;
  int savedCount=ensembleCount;
  int savedRole=currentBirthdayRole;
  var savedMode=accessoryMode;
  try {
   accessoryMode=AccessoryMode.Auto;
   for(int day=24;day<=26;day++) {
    RefreshAccessory(new DateTime(2026,7,day));
    if(currentAccessory!=AccessoryMode.Party || currentBirthdayRole!=(day==25 ? 0 : -1)) throw new Exception("Birthday rollover");
    CheckSleepAccessory(0,day==25 ? accBStar : accParty);
    CheckSleepAccessory(1,accParty);
    SittingSprite(0,false);
    SittingSprite(1,false);
    if(seasonal[(int)AccessoryMode.Party]==null || (seasonal[(int)AccessoryMode.BirthdayStar]!=null)!=(day==25))
     throw new Exception("Birthday cache rollover");
    for(int r=0;r<6;r++)
     if(AccessoryForRole(r)!=(day==25 && r==0 ? AccessoryMode.BirthdayStar : AccessoryMode.Party))
      throw new Exception("Birthday role " + r);
   }
   accessoryMode=AccessoryMode.BirthdayStar;
   RefreshAccessory(new DateTime(2026,8,15));
   for(int r=0;r<6;r++) {
    if(AccessoryForRole(r)!=AccessoryMode.BirthdayStar) throw new Exception("Birthday preview");
    CheckSleepAccessory(r,accBStar);
   }
   ensembleCount=2;
   var seen=new HashSet<ImageSource>();
   foreach(var mode in new[]{AccessoryMode.None,AccessoryMode.Xmas,AccessoryMode.Cny,AccessoryMode.Party,AccessoryMode.BirthdayStar,AccessoryMode.Animal}) {
    SetAccessory(mode,-1);
    if(seasonal[(int)mode]!=null) throw new Exception("Premature sprite load " + mode);
    var set=EnsureAccessoryArt(mode);
    if(mode!=AccessoryMode.None)
     for(int i=0;i<6;i++)
      if(set==null || set.full[i]==null || set.sit[i]==null || set.alt[i]==null) throw new Exception("Missing sprites " + mode + i);
    var sprite=set==null ? sitBar[3] : set.sit[3];
    if(mode==AccessoryMode.Animal) {
     for(int r=0;r<6;r++) {
      CheckAnimalPose(r,true,false);
      CheckAnimalPose(r,true,true);
      CheckAnimalPose(r,false,false);
      if(singerLayers.ContainsKey(set.sit[r]) || singerLayers.ContainsKey(set.alt[r]) || singerLayers.ContainsKey(set.full[r]))
       throw new Exception("Sliced animal " + r);
     }
    } else {
     using(var g=new DrawingVisual().RenderOpen()) RenderRoleFrame(g,3,true,1,0,0,1,1,0);
     var layers=singerLayers[sprite];
     if(layers[0]==null || layers[1]==null || !seen.Add(layers[0]) || !seen.Add(layers[1]))
      throw new Exception("Shared singer layer cache");
    }
    SetAccessory(AccessoryMode.None,-1);
    if(set!=null && (seasonal[(int)mode]!=null || singerLayers.ContainsKey(sprite)))
     throw new Exception("Retained seasonal cache " + mode);
   }
  } finally {
   ensembleCount=savedCount;
   SetAccessory(savedAccessory,savedRole);
   accessoryMode=savedMode;
  }
  if (accBStar==null || accBStar.PixelWidth!=384 || accXmas==null || accParty==null || accCny==null || accXmas.PixelWidth!=384 || accParty.PixelWidth!=256 || accCny.PixelWidth!=256)
   throw new Exception("Accessory resources");
  CheckHolidayWindow(new DateTime(2026,12,25),AccessoryMode.Xmas);
  CheckHolidayWindow(new DateTime(2027,1,1),AccessoryMode.Cny);
  CheckHolidayWindow(new DateTime(2026,2,17),AccessoryMode.Cny);
  CheckHolidayWindow(new DateTime(2027,2,6),AccessoryMode.Cny);
  foreach (int md in birthdays) CheckHolidayWindow(new DateTime(2026,md/100,md%100),AccessoryMode.Party);
  if (ResolveAccessory(AccessoryMode.Auto,new DateTime(2026,12,28))!=AccessoryMode.None ||
      ResolveAccessory(AccessoryMode.Auto,new DateTime(2026,1,25))!=AccessoryMode.None ||
      ResolveAccessory(AccessoryMode.Auto,new DateTime(2026,8,15))!=AccessoryMode.None ||
      ResolveAccessory(AccessoryMode.Xmas,new DateTime(2026,4,24))!=AccessoryMode.Xmas)
   throw new Exception("Holiday dates");
  int[] xp={0,49,50,119,120,219,220,359,360};
  for (int i=0;i<xp.Length;i++) if (AffectionLevel(xp[i])!=i/2+1) throw new Exception("XP threshold");
  for(int i=0;i<6;i++) affection[i]=10*i;
  accessoryMode=AccessoryMode.Animal; walkEnabled=false;
  Save();
  string[] saved=System.IO.File.ReadAllLines(prefs);
  for (int n=7;n<=11;n++) {
   string[] old=new string[n]; Array.Copy(saved,old,n); ReadCompanionPrefs(old);
   if (!walkEnabled || accessoryMode!=AccessoryMode.Auto || Array.Exists(affection,v=>v!=0)) throw new Exception("Legacy companion prefs");
  }
  ReadCompanionPrefs(saved);
  if (walkEnabled || saved[12]!="6" || accessoryMode!=AccessoryMode.Animal || string.Join(",",affection)!="0,10,20,30,40,50") throw new Exception("Companion prefs");
  sound=false;
  affection[id]=40;
  FeedSnack(0);
  if (affection[id]!=50 || !((TextBlock)companionBubble.Child).Text.Contains("Lv.2") || activeEmote!=Emote.Happy)
   throw new Exception("Snack level up");
  DrawFood(eatStart+.2);
  if (snackIcon.Visibility!=Visibility.Visible || paper.Visibility==Visibility.Visible) throw new Exception("Snack flight");
  HideFood();
  SetEnsemble(3,false);
  Array.Clear(affection,0,6);
  FeedSnack(2);
  for (int i=0;i<6;i++) if (affection[i]!=(SeatByRole(i)==null ? 0 : 6)) throw new Exception("Group feeding");
  foreach (Seat s in seats) if (Expression(s,eatStart+1)!=Emote.Happy) throw new Exception("Seat happiness");
  HideFood();
  double seatX=seats[1].cx;
  double seatCenterY=SeatY-DockWidth(DockMode.Taskbar)*1.25*(845.0/1280.0-0.5);
  double hoverTime=clock.Elapsed.TotalSeconds;
  RenderEnsemble(hoverTime,0,seatX,seatCenterY);
  if (!cursorNear || twinkle.Visibility!=Visibility.Visible || twinkle.Opacity<=0)
   throw new Exception("Ensemble hover setup");
  twinkle.Visibility=Visibility.Visible; twinkle.Opacity=0.8;
  draggingEnsemble=true;
  try {
   RenderEnsemble(hoverTime,0,seatX,seatCenterY);
   if (twinkle.Opacity!=0 || twinkle.Visibility!=Visibility.Collapsed || cursorNear)
    throw new Exception("Ensemble drag did not clear hover feedback immediately");
  } finally {
   draggingEnsemble=false;
  }
  SetEnsemble(1,false);
  TriggerEmote(Emote.Surprised,10,1);
  if (Expression(null,10.5)!=Emote.Surprised || Expression(null,11)!=Emote.None) throw new Exception("Emote expiry");
  pats[id].Clear();
  RecordPat(null,0);
  for (int i=0;i<4;i++) RecordPat(null,10+i);
  if (activeEmote==Emote.Shy) throw new Exception("Old pat counted");
  RecordPat(null,14);
  if (Expression(null,15)!=Emote.Shy) throw new Exception("Shy");
  liftStarted=20; poutShown=false;
  CheckLiftPout(24);
  if (poutShown) throw new Exception("Early pout");
  CheckLiftPout(24.01);
  if (!poutShown || activeEmote!=Emote.Pout) throw new Exception("Pout");
  poutShown=false; HideBubble();
  walkEnabled=true;
  SetDockMode(DockMode.Taskbar,true);
  double target;
  if (!WalkDestination(new Rect(-100,0,1000,600),400,350,250,out target) || target!=500)
   throw new Exception("Walk boundary");
  double t=clock.Elapsed.TotalSeconds;
  lastInteract=t-10; last=t-1;
  if (!BeginWalk(t) || !TickWalk(t+.35) || !TickWalk(t+1.5) || walkDrawing.Bounds.IsEmpty ||
      walkTo<DockWork().Left || walkTo+Width>DockWork().Right+.01) throw new Exception("Start walk");
  Hit(false);
  if (walking || !LiveSit || art.Source!=frame) throw new Exception("Walk interruption");
  lastInteract=t-10;
  if (!BeginWalk(t) || !TickWalk(t+walkDuration+1) || TickWalk(t+walkDuration+1.5) || Math.Abs(Left-walkTo)>.01)
   throw new Exception("Walk completion");
  lastInteract=t-10;
  stroke=t-2;
  nearX=nearY=0;
  if (!BeginWalk(t) || !TickWalk(t+1.5)) throw new Exception("Pat walk setup");
  CheckWalkStroke(Width/2+side*.1,SeatY-side*.99,t+1.5);
  if (walking || !LiveSit || art.Source!=frame || stroke!=t+1.5 || !headPat)
   throw new Exception("Hover pat during walk");
  Touch(new Point(Width/2,SeatY-side),true);
  patGlyph.Opacity=0.8; twinkle.Opacity=0.5; twinkle.Visibility=Visibility.Visible;
  ClearPatFeedback(false);
  if (patGlyph.Opacity!=0 || twinkle.Opacity!=0 || twinkle.Visibility!=Visibility.Collapsed)
   throw new Exception("Lift did not clear pat feedback");
  CompanionPreview();
 }
 void CompanionPreview() {
  var sheet=new DrawingVisual();
  var original=currentAccessory;
  int originalRole=currentBirthdayRole;
  var accessories=new[]{AccessoryMode.Xmas,AccessoryMode.Cny,AccessoryMode.Party,AccessoryMode.BirthdayStar,AccessoryMode.Animal};
  using (var g=sheet.RenderOpen()) {
   for(int row=0;row<6;row++) {
    double top=row*380;
    g.DrawRectangle(Ink(row==0 ? "#F9EEE7" : "#EEEAF9"),null,new Rect(0,top,1600,380));
    g.DrawRectangle(Ink("#302C43"),null,new Rect(0,top+239,1600,141));
    for(int i=0;i<6;i++) {
     int role=row!=1 ? i : new[]{0,3,4,5,0,2}[i];
     SetAccessory(row==5 ? AccessoryMode.Animal : row==3 ? AccessoryMode.BirthdayStar : row>=2 ? AccessoryMode.Party : row==0 ? accessories[i/2] : i==4 ? AccessoryMode.Xmas : i==5 ? AccessoryMode.Cny : AccessoryMode.None,row==4 ? 0 : -1);
     Emote mood=row==1 && i<4 ? (Emote)(i+1) : Emote.None;
     double x=(i+.5)*1600/6;
     g.PushTransform(new TranslateTransform(x-122,top+239-244*845.0/1024));
     g.PushTransform(new ScaleTransform(244.0/N,244.0/N));
     if(row>=2) RenderRoleFrame(g,role,true,.15,14,1,1,.92,0);
     else RenderRoleFrame(g,role,true,1,0,0,0,0,0,row==1 && i>=4,0,0,mood);
     g.Pop(); g.Pop();
     string title=row==5 ? "动物塑" : row==3 || (row==4 && i==0) ? "寿星皇冠" : row>=2 ? "派对帽 · 演奏" : row==0 ? names[i] : new[]{"开心","害羞","气鼓鼓","惊讶","反向 · 圣诞帽","反向 · 围巾"}[i];
     var text=new FormattedText(title,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
      new Typeface(uiFont,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),16,Ink("#F6E8FA"),1.0);
     g.DrawText(text,new Point(x-text.Width/2,top+345));
    }
   }
  }
  SetAccessory(original,originalRole);
  var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1600,2280,96,96,System.Windows.Media.PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
  enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
  using(var f=System.IO.File.Create("companion_check.png")) enc.Save(f);
  CheckFreeAccessories(accessories);
 }

 void CheckFreeAccessories(AccessoryMode[] modes) {
  const int cell=240, rowHeight=300;
  var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(6*cell,modes.Length*rowHeight,96,96,PixelFormats.Pbgra32);
  var saved = currentAccessory;
  int savedBirthday=currentBirthdayRole;
  try {
   for (int row=0; row<modes.Length; row++) {
    SetAccessory(modes[row],-1);
    for (int r=0; r<6; r++) {
     if (currentAccessory == AccessoryMode.Xmas || currentAccessory == AccessoryMode.Party || currentAccessory == AccessoryMode.BirthdayStar || currentAccessory == AccessoryMode.Animal) {
      var active = new DrawingVisual();
      using (var g=active.RenderOpen()) RenderRoleFrame(g,r,false,.15,14,1,1,.92,0);
      if (active.ContentBounds.Top > -145*N/1254.0)
       throw new Exception("Clipped active hat " + currentAccessory + r);
     }
     using (var g=live.Open()) {
      if(currentAccessory!=AccessoryMode.Xmas) RenderRoleFrame(g,r,false,.15,14,1,1,.92,0);
      else RenderRoleFrame(g,r,false,1,0,0,0,0,0);
     }
     // Use the live PetImage path with the same quarter-side headroom as free mode.
     var canvas = new Canvas { Background=Ink(row==1 ? "#EEEAF9" : "#F9EEE7") };
     var pet = new PetImage(this) { Source=frame, Width=cell, Height=cell };
     Canvas.SetTop(pet,cell*.25);
     canvas.Children.Add(pet);
     canvas.Measure(new Size(cell,rowHeight));
     canvas.Arrange(new Rect(0,0,cell,rowHeight));
     canvas.UpdateLayout();
     var tile = new System.Windows.Media.Imaging.RenderTargetBitmap(cell,rowHeight,96,96,PixelFormats.Pbgra32);
     tile.Render(canvas);
     if (currentAccessory == AccessoryMode.Party) {
      // The pom must paint above the square body, with clear space above it.
      var pixels = new int[cell*rowHeight];
      tile.CopyPixels(pixels,cell*4,0);
      int first = Array.FindIndex(pixels,pixel => pixel!=pixels[0]);
      if (first < 30*cell || first >= 54*cell)
       throw new Exception("Party tip outside expected headroom " + r);
     }
     var visual = new DrawingVisual();
     using (var g=visual.RenderOpen()) g.DrawImage(tile,new Rect(r*cell,row*rowHeight,cell,rowHeight));
     bmp.Render(visual);
    }
   }
  } finally {
   SetAccessory(saved,savedBirthday);
   pId = -1;
  }
  var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
  enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
  using (var f=System.IO.File.Create("free_acc_wpf_check.png")) enc.Save(f);
 }

}
partial class Band {
 void CheckWindowsFixes() {
  bool savedSound=sound;
  try {
   sound=false;
   foreach(int effect in new[]{7,8}) {
    eatQuietUntil=0;
    PlayRole(effect);
    Require636(eatQuietUntil-lastSound>=(effect==7 ? 1.34 : 2.34),"effect suppression "+effect);
   }
   manualWeather=WeatherMode.Rain; autoWeatherEnabled=true;
   Save636(); activeWeather=WeatherMode.Rain; Load636();
   Require636(autoWeatherEnabled && manualWeather==WeatherMode.Rain && activeWeather==WeatherMode.Off,"weather startup");
   lastOffWorkDate="";
   StartCurtain(false);
   Require636(curtain!=null && lastOffWorkDate=="","manual curtain");
   curtain.Close();
   StartCurtain(true);
   Require636(curtain!=null && lastOffWorkDate==DayKey(DateTime.Now),"automatic curtain");
   curtain.Close();
   SaveOffWork(DateTime.Today.AddMinutes((offWorkMinute+1)%60).AddHours(offWorkHour),true);
   Load636();
   Require636(lastOffWorkDate=="","edited curtain time");

   SetEnsemble(1,false);
   walkEnabled=true; Wake();
   SetAccessory(AccessoryMode.None,-1);
   Require636(CanWalk(lastInteract+10),"walking control");
   SetAccessory(AccessoryMode.Animal,-1);
   Require636(!CanWalk(lastInteract+10),"animal walk");
   singerLayers.Clear();
   try {
    SetEnsemble(6,false);
    Require636(singerLayers.Count==0,"animal singer preload");
   } finally { singerLayers.Clear(); }
   SetAccessory(AccessoryMode.None,-1);
   SetEnsemble(1,false);
   Rect work=DockWork();
   double mid=work.Left+work.Width/2;
   Action<string> checkCenter=name=>Require636(Math.Abs(Left+Width/2-mid)<.01,name);
   SetEnsemble(2,false,mid); checkCenter("restore center");
   SwapOrder(0,1); checkCenter("swap center");
   ResetOrder(); checkCenter("reset center");
   EnsembleDoubleClick(); checkCenter("duo center");
   SetEnsemble(3,false); checkCenter("trio center");
   EnsembleDoubleClick(); checkCenter("trio rotation center");

   awards.Clear();
   Opacity=0; Show();
   hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
   Left=work.Left+work.Width*.65-HeadAt(seats[0]).X;
   Top=work.Top-HeadAt(seats[0]).Y-10;
   SetNote("test",false);
   StartCountdown(1,"test",0);
   UtilityTick(1);
   Require636(timerPill.Top>=work.Top && notePaper.Top>=timerPill.Top+timerPill.ActualHeight+3.99,
    "utility overlap: "+timerPill.Top+" + "+timerPill.ActualHeight+" vs "+notePaper.Top);
   ToggleCountdown(2);
   timerPill.Close(); notePaper.Close();
   Require636(timerPill==null && notePaper==null && deadline==0 && !paused,"external close");
   UtilityTick(3);
   Require636(timerPill==null && notePaper!=null && notePaper.IsVisible,"utility reopen");
  } finally {
   sound=savedSound;
   hwnd=IntPtr.Zero;
   CloseUtilities();
   if(IsVisible) Close();
  }
 }

 void CheckLiving() {
  Verify636();
 }
}
partial class Band {
 static void Require636(bool ok,string test) { if(!ok) throw new Exception("v6.36 "+test); }
 void Verify636() {
  weatherRetried=false;
  foreach(double delay in new double[]{120,3600,120,3600})
   Require636(NextWeatherDelay()==delay,"weather retry cycle");
  Require636(NextWeatherDelay()==120,"weather first request");
  double forecastTime=pomoClock.Elapsed.TotalSeconds;
  WeatherSucceeded();
  Require636(nextWeather>=forecastTime+3600 && NextWeatherDelay()==120,"weather success reset");
  weatherRetried=false;
  nextWeather=0;
  WeatherMode mode; int degrees; string desc;
  string[] skies={"Light rain","Snow","Cloudy","Sunny","Fair"};
  int[] temps={32,-2,6,33,21};
  WeatherMode[] modes={WeatherMode.Rain,WeatherMode.Rain,WeatherMode.Cold,WeatherMode.Hot,WeatherMode.Off};
  for(int i=0;i<skies.Length;i++) {
   string json="{\"current_condition\":[{\"temp_C\":\""+temps[i]+"\",\"weatherDesc\":[{\"value\":\""+skies[i]+"\"}]}]}";
   Require636(ParseWttrJson(json,out mode,out degrees,out desc) && mode==modes[i] && degrees==temps[i] && desc==skies[i],"weather "+i);
  }
  Require636(!ParseWttrJson("{oops",out mode,out degrees,out desc) && mode==WeatherMode.Off && !autoWeatherEnabled,"privacy");
  string huge="{\"current_condition\":[{\"temp_C\":20,\"weatherDesc\":[{\"value\":\"Rain"+new string('x',40001)+"\"}]}]}";
  Require636(ParseWttrJson(huge,out mode,out degrees,out desc) && desc=="Rain"+new string('x',60),"weather cap");
  string weatherSummary=mode+"\r\n\t"+desc;
  Require636(ReadWeather(new System.IO.MemoryStream(new byte[WeatherByteLimit+1]))==null,"weather response cap");
  utilityDialog=new Window();
  Require636(!IsMenuOpen,"hidden utility dialog");
  utilityDialog.Close(); utilityDialog=null;
  DateTime monday=new DateTime(2026,1,5);
  Require636(Phase(monday.AddMinutes(390))==Routine.Morning && Phase(monday.AddHours(10))==Routine.None &&
   Phase(monday.AddMinutes(690))==Routine.Noon && Phase(monday.AddHours(15))==Routine.AfternoonTea &&
   Phase(monday.AddMinutes(1350))==Routine.Night && Phase(monday.AddHours(4))==Routine.Night &&
   Phase(monday.AddDays(5).AddHours(14))==Routine.Weekend,"routine");
  for(int i=0;i<7;i++) {
   DateTime end=monday.AddDays(i).AddHours(18);
   Require636(!DueOffWork(end.AddMinutes(-1)) && DueOffWork(end)==(i<5),"weekday");
   lastOffWorkDate=DayKey(end);
   Require636(!DueOffWork(end),"duplicate curtain");
  }
  HideBubble(); alerts.Clear(); sound=false;
  SetEnsemble(6,false);
  for(int i=0;i<6;i++) {
   for(int j=i+1;j<6;j++) {
    TriggerBanterForTest(i,j);
    Require636(bubbleRole==i && lookBias[i]*lookBias[j]<0,"banter "+i+j);
    AdvanceScene(sceneStart+2.31);
    Require636(replied && bubbleRole==j,"reply");
    Hit(true);
    Require636(sceneA==-1 && lookBias[i]==0 && companionBubble.Visibility!=Visibility.Visible,"interrupt");
   }
   TriggerMishapForTest(i);
   Require636(sceneA==i && !replied && bubbleRole==i,"mishap");
   AdvanceScene(sceneStart+2.1);
   Require636(mishaps==i+1 && Member(i).activeEmote==Emote.Happy,"recovery");
   AdvanceScene(sceneStart+4);
  }
  Seat first=seats[0];
  int r=first.id,before=affection[r],pats=patsTotal;
  Vector offset=new Vector(.13*side,-.1*side);
  double t=clock.Elapsed.TotalSeconds;
  Proximity(first,offset,.1,true,t,.04);
  Proximity(first,offset,.1,true,t+2.39,.04);
  Require636(offer<0 && proximityTilt>0 && proximityTilt<=3,"gentle hover");
  Proximity(first,offset,.1,true,t+2.41,.04);
  Require636(offer==r && ConsumeFive(HeadAt(first)) && !ConsumeFive(HeadAt(first)) &&
   affection[r]==before+2 && patsTotal==pats && highFives==1,"five");
  HideBubble();
  StartCountdown(3,"泡面",10);
  Require636(CountdownCaption(12)=="⏱ 02:58 泡面","caption");
  ToggleCountdown(12); AdvanceCountdown(300);
  Require636(Remaining636(300)==178 && paused,"pause");
  ToggleCountdown(300);
  Require636(CountdownCaption(478).Contains("00:00"),"resume");
  sound=true; AdvanceCountdown(478); sound=false;
  Require636(deadline==0 && countdowns==1 && clips[7,0]!=null && companionBubble.IsHitTestVisible &&
   ((TextBlock)companionBubble.Child).Text=="🔔 倒计时结束啦：泡面","gong");
  DismissAlert();
  SetNote(new string('乐',90),false); FoldNote();
  Require636(stickyText.Length==80 && stickyFolded,"fold");
  FoldNote(); Require636(!stickyFolded && CleanNote("1\n2\n3\n4")=="1\n2\n3","expand");
  SetNote("",false); Require636(stickyText=="","clear");
  SetNote("谱子=一页\n记得带伞",true);
  RenderLiving(); RenderCurtainToPng("curtain_check.png");
  RenderAchievementsToPng("achievements_check.png");
  unlocked.Clear(); awards.Clear(); daysSeen.Clear();
  highFives=patsTotal=feedsTotal=trashTotal=countdowns=mishaps=curtainCalls=focusDone=0;
  nightSeen=ensemble6Seen=false;
  Progress636(); Require636(unlocked.Count==0,"locked");
  for(int i=0;i<12;i++) {
   switch(i) {
    case 0: highFives=1; break;
    case 1: highFives=10; break;
    case 2: patsTotal=20; break;
    case 3: feedsTotal=15; break;
    case 4: trashTotal=10; break;
    case 5: focusDone=3; break;
    case 6: countdowns=3; break;
    case 7: ensemble6Seen=true; break;
    case 8: mishaps=5; break;
    case 9: curtainCalls=1; break;
    case 10: nightSeen=true; break;
    case 11: for(int j=0;j<7;j++) AddDay(DayKey(monday.AddDays(j))); break;
   }
   Progress636();
   Require636(unlocked.Count==i+1 && awards.Count==i+1 && unlocked.ContainsKey(badgeIds[i]),"unlock "+i);
  }
  for(int j=0;j<35;j++) AddDay(DayKey(monday.AddDays(j)));
  manualWeather=WeatherMode.Hot; offWorkHour=17; offWorkMinute=35;
  Save(); string original=System.IO.File.ReadAllText(prefs);
  lastWeatherSummary=weatherSummary;
  Save636();
  lastWeatherSummary="";
  stickyText=""; highFives=0; daysSeen.Clear(); unlocked.Clear(); manualWeather=WeatherMode.Off; offWorkMinute=0;
  Load636();
  Require636(lastWeatherSummary=="Rain   Rain"+new string('x',53),"weather prefs");
  Require636(unlocked.Count==12 && daysSeen.Count==30 && daysSeen[0]==DayKey(monday.AddDays(5)) &&
   highFives==10 && manualWeather==WeatherMode.Hot && offWorkMinute==35 && stickyFolded && stickyText=="谱子=一页\n记得带伞" &&
   System.IO.File.ReadAllLines(prefs).Length==17 && original==System.IO.File.ReadAllText(prefs),"prefs");
 }
}
