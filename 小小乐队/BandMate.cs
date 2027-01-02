using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Band {
 sealed class Seat {
  public Emote activeEmote;
  public double emoteUntil;
  public readonly IdleMotion idle = new IdleMotion();
  public int id;
  public double cx, phase;
  public double power = 1.0;
  public double strumAt = -5, fromAngle, goalAngle, angle;
  public double singUntil = -5, singEnv, phrase = -5;
  public double bellowsPos, bellowsTarget, bellowsAt = -5;
  public int bellowsDir = 1;
  public double blinkNext = double.PositiveInfinity, blinkStart = -10;
  public double last = -10, heat, beat, tilt, altitude, bounceScale, x;
  public double touched = -10, stroke = -10, nearX, nearY, pat, dir = 1;
  public bool headPat;
 }

 readonly List<Seat> seats = new List<Seat>();
 readonly DrawingGroup ensembleLive = new DrawingGroup();
 Image ensembleArt;
 int ensembleCount = 1, ensembleNoteCursor;
 Seat foodSeat;
 bool draggingEnsemble;
 double dragEnsembleStartLeft, dragEnsembleStartScreenX;

 bool IsMenuOpen { get { return (utilityDialog != null && utilityDialog.IsVisible) || chooser != null || trayMenu != null || (reminderDialog != null && reminderDialog.IsActive); } }

 static FormattedText[] zGlyphCache;
 static FormattedText heartGlyph, starGlyph;
 static void EnsureEnsembleGlyphs() {
  if (zGlyphCache != null) return;
  var bold = new Typeface(uiFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
  var sym = new Typeface(symbolFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
  zGlyphCache = new[] {
   new FormattedText("z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, 16, Ink("#8B69C8"), 1.0),
   new FormattedText("Z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, 21, Ink("#8B69C8"), 1.0),
   new FormattedText("z", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, bold, 14, Ink("#8B69C8"), 1.0)
  };
  heartGlyph = new FormattedText("♥", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, sym, 20, Ink("#FF5975"), 1.0);
  starGlyph = new FormattedText("✦ !", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, sym, 17, Ink("#FFAE24"), 1.0);
 }

 void InitEnsembleSurface() {
  if (ensembleArt != null) return;
  ensembleArt = new Image {
   Source = new DrawingImage(ensembleLive),
   Visibility = Visibility.Collapsed,
   Stretch = Stretch.None
  };
  RenderOptions.SetBitmapScalingMode(ensembleArt, BitmapScalingMode.LowQuality);
  Panel.SetZIndex(ensembleArt, 0);
  root.Children.Insert(0, ensembleArt);
 }

 bool IsOnStage(int role) {
  if (ensembleCount <= 1) return id == role;
  for (int i = 0; i < seats.Count; i++) if (seats[i].id == role) return true;
  return false;
 }

 Seat SeatByRole(int role) {
  for (int i = 0; i < seats.Count; i++) if (seats[i].id == role) return seats[i];
  return null;
 }

 Seat SeatAtX(double winX) {
  if (seats.Count == 0) return null;
  Seat best = seats[0];
  double bestD = Math.Abs(winX - best.cx);
  for (int i = 1; i < seats.Count; i++) {
   double d = Math.Abs(winX - seats[i].cx);
   if (d < bestD) { bestD = d; best = seats[i]; }
  }
  return best;
 }

 bool AnySeatActive(double now) {
  if (musicLevel > 0.015) return true;
  for (int i = 0; i < seats.Count; i++) {
   Seat s = seats[i];
   if ((now >= s.blinkStart && now - s.blinkStart < 0.265) ||
       now - s.last < 1.35 || now - s.touched < 0.90 ||
       s.singEnv > 0.004 || Math.Abs(s.bellowsPos) > 0.004) return true;
  }
  return false;
 }

 static int NormalizeCount(int n) { return n == 2 || n == 3 || n == 6 ? n : 1; }
 static int ReadCount(string[] lines) {
  int n;
  return lines.Length >= 8 && int.TryParse(lines[7], out n) ? NormalizeCount(n) : 1;
 }

 void SetEnsemble(int count, bool save = true, double? targetMidX = null) {
  AbortWalk();
  if (wide) return;
  int next = NormalizeCount(count);
  bool wasMulti = ensembleCount > 1;
  CancelScene();
  ensembleCount = next;
  if(next==6 && !ensemble6Seen) { ensemble6Seen=true; Progress636(); }
  pairAt = -10; nextPair = 0;
  ensembleNoteCursor = 0;
  foodSeat = null;
  draggingEnsemble = false;
  EndDragLift(false);
  ClearNotes();
  Wake(true);
  if (ensembleCount == 1) {
   seats.Clear();
   if (ensembleArt != null) ensembleArt.Visibility = Visibility.Collapsed;
   artHost.Visibility = Visibility.Visible;
   RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
   if (wasMulti) {
    ResizePet(side);
    ApplyDockPosition(dockMode, false);
    UpdateDockVisual(0);
    Perform(clock.Elapsed.TotalSeconds, 0);
   }
  } else {
   InitEnsembleSurface();
   artHost.Visibility = Visibility.Collapsed;
   ensembleArt.Visibility = Visibility.Visible;
   dockMode = DockMode.Taskbar;
   while (seats.Count > ensembleCount) seats.RemoveAt(seats.Count - 1);
   while (seats.Count < ensembleCount) {
    int idx = seats.Count;
    seats.Add(new Seat {
     phase = idx * 1.13,
     blinkNext = clock.Elapsed.TotalSeconds + idx * 0.52 + random.NextDouble() * 0.45
    });
   }
   int start = ensembleCount == 6 ? 0 : Array.IndexOf(order, id);
   for (int i = 0; i < ensembleCount; i++) {
    int r = order[(start + i) % 6];
    seats[i].id = r;
    if (r != 0 && r != 2 && AccessoryForRole(r) != AccessoryMode.Animal &&
        !UseFormArt(r) && !UseAltSit(r, WantRight(r, i, ensembleCount))) {
     SingerLayer(r, false);
     SingerLayer(r, true);
    }
   }
   id = seats[0].id;
   if (tray != null) tray.Text = "小小乐队 · " + names[id];
   ArrangeEnsemble(!wasMulti && !targetMidX.HasValue, targetMidX);
   RenderEnsemble(clock.Elapsed.TotalSeconds, 0, double.NaN, double.NaN);
  }
  if (save) Save();
  if (trayMenu != null) RefreshTrayMenu();
 }

 void ArrangeEnsemble(bool resetRight = true, double? targetMidX = null) {
  if (ensembleCount <= 1 || seats.Count == 0) return;
  Rect work = DockWork();
  double wNorm = DockWidth(DockMode.Taskbar) / side;
  int fit = (int)Math.Floor((work.Width - 12) / (wNorm + 0.86 * (ensembleCount - 1) + 0.44));
  if (side > fit && fit >= 90) side = fit;
  double w = DockWidth(DockMode.Taskbar);
  double half = w / 2;
  double padX = side * 0.22;
  double slotStep = Math.Min(side * 0.86, (work.Width - w - padX * 2) / Math.Max(1, ensembleCount - 1));
  double spanW = w + slotStep * (ensembleCount - 1) + padX * 2;
  double oldMid = Left + Width / 2;
  Width = spanW;
  Height = side * 2;
  Canvas.SetLeft(panel, Width / 2 - 0.74 * side);
  Canvas.SetTop(panel, side * 0.65);
  if (ensembleArt != null) {
   ensembleArt.Width = Width;
   ensembleArt.Height = Height;
   Canvas.SetLeft(ensembleArt, 0);
   Canvas.SetTop(ensembleArt, 0);
  }
  Left = resetRight && !targetMidX.HasValue ? work.Right - Width :
   ClampRange((targetMidX ?? oldMid) - Width / 2, work.Left, work.Right - Width);
  Top = work.Bottom - SeatY;
  for (int i = 0; i < seats.Count; i++) seats[i].cx = padX + half + i * slotStep;
  lastActiveTime = clock.Elapsed.TotalSeconds;
 }

 void StrikeSeat(Seat s, double t, double strength = 1.0) {
  double p = ClampRange(strength, 0.20, 1.45);
  s.power = p;
  if (s.id == 0) {
   if (t - s.strumAt >= 0.075) {
    double span = 0.38 + 0.62 * p;
    s.fromAngle = s.angle;
    s.goalAngle = s.goalAngle > 0 ? -13.5 * span : 14.5 * span;
    s.strumAt = t;
   }
  } else if (s.id == 2) {
   if (t - s.bellowsAt >= 0.145) {
    double amp = 0.36 + 0.64 * Math.Min(1.20, p);
    s.bellowsDir = -s.bellowsDir;
    s.bellowsTarget = s.bellowsDir > 0 ? 1.0 * amp : -0.82 * amp;
    s.bellowsAt = t;
   }
  } else {
   s.singUntil = Math.Max(s.singUntil, t + 0.28 + 0.24 * p);
   if (t - s.phrase > 0.22) s.phrase = t;
  }
  double heatCap = Math.Min(1.0, 0.22 + 0.78 * p);
  s.heat = Math.Min(heatCap, s.heat + 0.08 + 0.20 * p);
  s.last = t;
 }

 void TouchSeat(Seat s, double winX, double winY, bool clicked) {
  if (s == null || frozen || relaying) return;
  Wake(true);
  double w = DockWidth(DockMode.Taskbar), h = w * 1.25;
  double ax = s.cx - w / 2, ay = SeatY - h * 845.0 / 1280.0;
  double u = (winX - ax) / w, v = (winY - ay) / h;
  s.headPat = !clicked || v < 0.44;
  s.dir = u < 0.5 ? -1 : 1;
  s.touched = clock.Elapsed.TotalSeconds;
  lastActiveTime = s.touched;
  if (s.headPat) RecordPat(s, s.touched);
  if (clicked && !s.headPat) {
   StrikeSeat(s, s.touched);
   if (sound) PlayRole(s.id);
  }
 }

 void CheerSeat(Seat s) {
  if (s == null || frozen) return;
  double t = clock.Elapsed.TotalSeconds;
  s.headPat = true;
  s.touched = t;
  s.altitude = 16;
  s.bounceScale = 2;
  StrikeSeat(s, t);
  lastActiveTime = t;
 }

 void EnsembleFlourish() {
  for (int i = 0; i < seats.Count; i++) CheerSeat(seats[i]);
 }

 void EnsembleDoubleClick() {
  if (ensembleCount == 1) Switch(NextRole(id));
  else if (ensembleCount == 6) EnsembleFlourish();
  else { LoadPet(NextRole(id)); SetEnsemble(ensembleCount); }
 }

 double UpdateSeatBlink(Seat s, double t) {
  if (s.id == 1 || t < 0) return 0;
  if (double.IsPositiveInfinity(s.blinkNext)) s.blinkNext = t + 3.0 + random.NextDouble() * 2.4;
  if (t >= s.blinkNext) {
   s.blinkStart = t;
   s.blinkNext = t + 3.2 + random.NextDouble() * 2.5;
  }
  double el = t - s.blinkStart;
  double natural = 0;
  if (el >= 0 && el < 0.065) natural = Smooth5(el / 0.065);
  else if (el >= 0.065 && el < 0.175) natural = 1.0;
  else if (el >= 0.175 && el < 0.265) natural = 1.0 - Smooth5((el - 0.175) / 0.090);
  if (s.headPat) {
   double pf = t - s.touched;
   if (pf >= 0 && pf < 0.68) {
    double happy = Smooth5(pf / 0.09) * (1.0 - Smooth5((pf - 0.48) / 0.20));
    if (happy > natural) natural = happy;
   }
  }
  return natural;
 }

 double nextPair, pairAt = -10;
 int pairSeat;
 bool wave = true;
 void UpdatePair(double t) {
  if (sceneA>=0 || curtain!=null || !IdleAllowed || t - lastInteract <= 4) { pairAt = -10; return; }
  if (nextPair == 0) nextPair = lastInteract + 32 + random.NextDouble() * 18;
  if (t >= nextPair) {
   nextPair = t + 32 + random.NextDouble() * 18;
   pairAt = t;
   wave = !wave;
   pairSeat = random.Next(ensembleCount - 1);
  }
  if (t - pairAt < (wave ? .75 + .14 * (ensembleCount - 1) : 1.8)) idleAnimating = true;
 }

 static void DrawPairHeart(DrawingContext g, double center, double top, double progress) {
  g.PushOpacity(Math.Sin(progress * Math.PI));
  g.DrawText(heartGlyph, new Point(center - heartGlyph.Width / 2, top - progress * 26));
  g.Pop();
 }

 void RenderEnsemble(double t, double dt, double curWinX, double curWinY) {
  if (ensembleArt == null || seats.Count == 0) return;
  EnsureEnsembleGlyphs();
  bool hasCursor = !double.IsNaN(curWinX) && !double.IsNaN(curWinY);
  double w = DockWidth(DockMode.Taskbar), h = w * 1.25;
  double follow = dt > 0 ? 1 - Math.Exp(-dt * 12) : 1;
  bool anyNear = false;
  bool sleepingNow = Sleeping;
  UpdatePair(t);
  double bite = Chew(t);

  if (hasCursor && !through && !sleepingNow && !armed && !draggingEnsemble) {
   Seat hover = SeatAtX(curWinX);
   if (hover != null) {
    double hy = SeatY - h * 845.0 / 1280.0 + h * 0.23;
    double u = (curWinX - hover.cx) / side;
    double vHead = (curWinY - hy) / side;
    double vBody = vHead - 0.26;
    bool overHair = Math.Abs(u) < 0.30 && Math.Abs(vHead) < 0.16;
    if (overHair && Math.Abs(u - hover.nearX) + Math.Abs(vHead - hover.nearY) > 0.025 && t - hover.stroke > 0.78) {
     TouchSeat(hover, curWinX, curWinY, false);
     hover.stroke = t;
    }
    hover.nearX = u; hover.nearY = vHead;
    double d = Math.Sqrt(u * u + vBody * vBody);
    anyNear = d < 0.58;
    double twOp = Math.Max(0, 1 - d * 1.72) * (0.8 + 0.2 * Math.Sin(t * 9));
    if (twOp > 0.008) {
     if (twinkle.Visibility != Visibility.Visible) twinkle.Visibility = Visibility.Visible;
     twinkle.Opacity = twOp;
     Canvas.SetLeft(twinkle, curWinX - Canvas.GetLeft(panel) + 8);
     Canvas.SetTop(twinkle, curWinY - 0.65 * side - 20);
    } else if (twinkle.Visibility != Visibility.Collapsed) {
     twinkle.Opacity = 0; twinkle.Visibility = Visibility.Collapsed;
    }
   }
  } else if (twinkle.Visibility != Visibility.Collapsed) {
   twinkle.Opacity = 0; twinkle.Visibility = Visibility.Collapsed;
  }
  cursorNear = anyNear;
  patGlyph.Opacity = 0;

  using (var g = ensembleLive.Open()) {
   g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height));
   for (int i = 0; i < seats.Count; i++) {
    Seat s = seats[i];
    bool alt = UseAltSit(s.id, WantRight(s.id,i,ensembleCount));
    UpdateIdle(s.idle, s, t, alt || UseFormArt(s.id) || AccessoryForRole(s.id) == AccessoryMode.Animal);
    if (dt > 0) {
     s.heat = Math.Max(0, s.heat - dt * 1.25);
     double singTarget = (s.id != 0 && s.id != 2 && t < s.singUntil) ? 1.0 : 0.0;
     double singRate = singTarget > s.singEnv ? 14.0 : 6.2;
     s.singEnv += (singTarget - s.singEnv) * (1 - Math.Exp(-dt * singRate));
     if (s.singEnv < 0.002 && singTarget == 0) s.singEnv = 0;
     if (s.id == 2) {
      if (t - s.bellowsAt > 0.42) s.bellowsTarget = s.idle.pull ? .45 : 0;
      double bRate = s.bellowsTarget == 0 ? 6.5 : 15.5;
      s.bellowsPos += (s.bellowsTarget - s.bellowsPos) * (1 - Math.Exp(-dt * bRate));
      if (Math.Abs(s.bellowsPos) < 0.003 && s.bellowsTarget == 0) s.bellowsPos = 0;
     } else s.bellowsPos = s.bellowsTarget = 0;
     double tx = hasCursor ? Clamp((curWinX - s.cx) / 115) : 0;
     s.x += (tx - s.x) * follow;
     s.beat += dt * (11 + s.heat * 18);
     double amp = Math.Exp(-4.6 * (t - s.last));
     double gLevel = musicReact && !sleepingNow ? musicLevel : 0;
     double gp = musicPhase + i * 0.38;
     double tTilt = amp * Math.Sin((t - s.last) * 18) * (1.8 * s.power) + s.heat * 1.05 * Math.Sin(s.beat) + gLevel * 3.6 * Math.Sin(gp);
     double tAlt = 1.5 * Math.Sin(BreathTime(t) * 2.1 + s.phase) + amp * (6.2 * s.power) + s.heat * 1.8 * Math.Cos(s.beat) + gLevel * 4.5 * Math.Abs(Math.Sin(gp));
     s.tilt += (tTilt - s.tilt) * (1 - Math.Exp(-dt * 20));
     s.altitude += (tAlt - s.altitude) * (1 - Math.Exp(-dt * 18));
     double tBounce = amp * (1.05 * s.power) + s.heat * 0.32 * Math.Abs(Math.Sin(s.beat * 0.5)) + gLevel * 0.45 * Math.Abs(Math.Sin(gp));
     s.bounceScale += (tBounce - s.bounceScale) * (1 - Math.Exp(-dt * 22));
    }
    double fTouch = t - s.touched;
    s.pat = fTouch < 0.82 ? Math.Sin(fTouch * Math.PI / 0.82) * Math.Sin(fTouch * 14) : 0;

    if (sleepingNow && sleepArt[s.id] != null) {
     double sbr = Math.Sin(BreathTime(t) * 1.25 + s.phase);
     double nod = Math.Sin(t * 0.85 + s.phase);
     g.PushTransform(new TranslateTransform(s.cx, SeatY));
     g.PushTransform(new RotateTransform(1.8 + 1.4 * nod));
     g.PushTransform(new ScaleTransform(1.0 - 0.014 * sbr, 1.0 + 0.018 * sbr));
     g.PushTransform(new TranslateTransform(-w / 2, -h * 845.0 / 1280));
     g.PushTransform(new ScaleTransform(w / 1024, w / 1024));
     DrawLivingBackdrop(g,s.id,false,true,true);
     g.DrawImage(sleepArt[s.id], sitAccRect);
     DrawAccessory(g, s.id, false, true, true);
     DrawLivingProps(g,s.id,false,true,true);
     g.Pop(); g.Pop();
     g.Pop(); g.Pop(); g.Pop();

     double hx = s.cx + w * 0.14, hy = SeatY - h * 0.44;
     for (int z = 0; z < 3; z++) {
      double cyc = ((t * 0.38 + s.phase * 0.17 + z * 0.333) % 1.0 + 1.0) % 1.0;
      double op = Math.Sin(cyc * Math.PI) * 0.92;
      double sc = (side / 180.0) * (0.75 + 0.35 * cyc);
      g.PushOpacity(op);
      g.PushTransform(new TranslateTransform(hx + side * (0.04 + 0.20 * cyc + 0.04 * Math.Sin(cyc * Math.PI * 2 + z)), hy - side * (0.04 + 0.36 * cyc)));
      g.PushTransform(new ScaleTransform(sc, sc));
      g.DrawText(zGlyphCache[z], new Point(0, 0));
      g.Pop(); g.Pop(); g.Pop();
     }
     continue;
    }

    double elapsed = t - s.strumAt;
    if (s.id == 0 && elapsed < 0.85) {
     double a = Ease(elapsed / 0.105);
     s.angle = s.fromAngle + (s.goalAngle - s.fromAngle) * a;
     if (elapsed > 0.22) s.angle *= 1 - Ease((elapsed - 0.22) / 0.26);
    }
    double pf = t - s.phrase;
    double mouth = pf >= 0 && pf < 0.40 ? Ease(pf / 0.075) * (1 - Ease((pf - 0.16) / 0.22)) : 0;
    mouth *= 0.45 + 0.55 * Math.Min(1.2, s.power);
    double blink = UpdateSeatBlink(s, t);
    double br = Math.Sin(BreathTime(t) * 2.10 + s.phase);
    double gain = s == teaseSeat ? teaseBoost : 1;
    double rot = gain * s.x * 3.2 + s.tilt + s.pat * s.dir * (s.headPat ? 5.2 : 3.2);
    double sx = 1.0 - 0.010 * br + s.bounceScale * 0.022;
    double sy = 1.0 + 0.012 * br - s.bounceScale * 0.018;
    double dxSway = gain * s.x * side * 0.024;
    double dyLift = -side * 0.0045 * Math.Max(0, s.altitude);
    CompanionPose(s, t, ref rot, ref dxSway, ref dyLift);
    rot += s.idle.lean;
    sy += s.idle.stretch;
    blink = Math.Max(blink, s.idle.lids);
    double interaction = t - pairAt;
    if (wave) {
     double u = (interaction - .14 * i) / .75;
     if (u >= 0 && u < 1) {
      double bounce = Math.Pow(Math.Sin(Math.PI * u), 2);
      rot += 4 * bounce;
      dyLift -= side * .0045 * 8 * bounce;
     }
    } else if (interaction >= 0 && interaction < 1.8 && (i == pairSeat || i == pairSeat + 1)) {
     rot += (i == pairSeat ? 5 : -5) * Math.Sin(Math.PI * interaction / 1.8);
    }
    bool isFoodTarget = snackActive || foodSeat == s;
    if (fileHover && isFoodTarget) {
     double hop = Math.Abs(Math.Sin(t * 8));
     rot += 3 * Math.Sin(t * 8);
     sy += 0.04 * hop;
     dyLift -= side * 0.025 * hop;
    }
    if (eatActive && isFoodTarget && bite > 0) {
     sx += 0.085 * bite;
     sy -= 0.105 * bite;
     rot += 5 * bite * Math.Sin((t - eatStart - 0.38) * Math.PI / 0.24);
    }

    g.PushTransform(new TranslateTransform(s.cx + dxSway, SeatY + dyLift));
    g.PushTransform(new RotateTransform(rot));
    g.PushTransform(new ScaleTransform(sx, sy));
    g.PushTransform(new TranslateTransform(-w / 2, -h * 845.0 / 1280.0));
    g.PushTransform(new ScaleTransform(w / N, h / (N * 1.25)));
    RenderRoleFrame(g, s.id, true, elapsed, s.angle, s.bellowsPos, s.singEnv, mouth, blink, alt, s.idle.swing, t, Expression(s,t));
    g.Pop(); g.Pop(); g.Pop(); g.Pop(); g.Pop();

    if (fTouch >= 0 && fTouch < 0.85) {
     double hy = SeatY - h * 845.0 / 1280.0 + h * 0.23;
     g.PushOpacity(Math.Sin(fTouch * Math.PI / 0.85));
     g.DrawText(s.headPat ? heartGlyph : starGlyph,
      new Point(s.cx + side * (-0.08 + s.dir * (0.34 + 0.08 * fTouch)), hy - side * (0.04 + fTouch * 0.36)));
     g.Pop();
    }
   }
   if (!wave && t >= pairAt && t - pairAt < 1.8)
    DrawPairHeart(g, (seats[pairSeat].cx + seats[pairSeat+1].cx) / 2, SeatY - h * .46, (t - pairAt) / 1.8);
  }
 }

 Border GroupStrip(bool compact) {
  var row = TrayRow(0);
  string[] labels = compact ? new[] { "单人", "2人", "3人", "全员6人" } : new[] { "单人", "2人合奏", "3人合奏", "全员6人" };
  for (int i = 0; i < 4; i++) {
   int n = i == 3 ? 6 : i + 1;
   bool active = ensembleCount == n;
   row.Children.Add(TrayButton(labels[i], compact ? 68.5 : 85.5, 28, delegate {
    SetEnsemble(n);
    if (chooser != null) RefreshBoard(false);
   }, active ? "#E4D6FF" : "#00FFFFFF", active ? "#7644BF" : "#44354F"));
  }
  return new Border { Background = Ink("#F6F0FC"), CornerRadius = new CornerRadius(11), Child = row, Margin = new Thickness(0, 5, 0, 0) };
 }

 void CheckFacingAndIdle() {
  for (int r = 0; r < 6; r++)
   if (sitBarAlt[r] == null || UseAltSit(r,true) != (r == 1) || UseAltSit(r,false) != (r != 1))
    throw new Exception("Facing art " + r);
  SetGlobalFacing(FacingMode.Right);
  ToggleMemberFacing(2);
  if (WantRight(2,0,6) || !WantRight(3,5,6)) throw new Exception("Member override");
  string[] lines = File.ReadAllLines(prefs);
  if (lines.Length != 17 || lines[8] != "2" || ReadFacing(lines) != FacingMode.Right ||
      lines[16] != "0,0,1,0,0,0") throw new Exception("Facing save");
  Array.Resize(ref lines,16);
  ReadMemberFacing(lines,memberFacing);
  if (HasCustomFacing()) throw new Exception("Legacy member facing");
  ReadMemberFacing(File.ReadAllLines(prefs),memberFacing);
  facingMode = FacingMode.Smart;
  memberFacing[5] = FacingMode.Right;
  for (int r=0; r<6; r++)
   if (WantRight(r,r,6) != (r<2 || r==5)) throw new Exception("Mixed facing");
  for (int r=0; r<6; r++) memberFacing[r] = FacingMode.Left;
  SetGlobalFacing(FacingMode.Right);
  if (HasCustomFacing() || !WantRight(5,5,6)) throw new Exception("Facing reset");
  Array.Resize(ref lines, 8);
  File.WriteAllLines(prefs, lines);
  facingMode = ReadFacing(File.ReadAllLines(prefs));
  if (facingMode != FacingMode.Smart) throw new Exception("Legacy facing");
  Save();
  if (Math.Abs(LegSwing(.5) - 1) > .001 || HabitBlink(.1) < .99) throw new Exception("Idle");
  var probe = new IdleMotion { nextLeg = 500, nextHabit = 500 };
  UpdateIdle(probe, null, lastInteract + EffectiveSleepSeconds - 60 + 2.6, false);
  if (Math.Abs(probe.lids - .72) > .001 || Math.Abs(probe.lean - 8.5) > .001 || !idleAnimating)
   throw new Exception("Drowsy drop");
  UpdateIdle(probe, null, lastInteract + EffectiveSleepSeconds - 60 + 2.82, false);
  if (probe.lids > .001 || Math.Abs(probe.lean + 2) > .001) throw new Exception("Drowsy snap");
  idleAnimating = false;
  EnsureEnsembleGlyphs();
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#DAE6FA"), null, new Rect(0,0,1600,720));
   for (int row = 0; row < 2; row++) {
    double baseline = 245 + 360 * row;
    g.DrawRectangle(Ink("#303445"), null, new Rect(0,baseline,1600,115));
    for (int i = 0; i < 6; i++) {
     int r = row == 0 ? defaultOrder[i] : i;
     bool right = WantRight(r,i,6);
     if (right != (i < 3)) throw new Exception("Smart seats");
     g.PushTransform(new TranslateTransform(150 + 260*i, baseline));
     g.PushTransform(new RotateTransform(row == 0 && i == 2 ? 5 : row == 0 && i == 3 ? -5 : 0));
     g.PushTransform(new TranslateTransform(-134,-268*845.0/1024));
     g.PushTransform(new ScaleTransform(268.0/N,268.0/N));
     RenderRoleFrame(g,r,true,1,0,0,0,0,row,row == 1 || UseAltSit(r,right),row == 0 ? .85 : 0);
     g.Pop(); g.Pop(); g.Pop(); g.Pop();
    }
   }
   DrawPairHeart(g,800,85,.5);
  }
  var bmp = new RenderTargetBitmap(1600,720,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using (var file = File.Create("facing_idle_check.png")) enc.Save(file);
 }

 void CheckEnsemble() {
  SetEnsemble(6);
  Rect work = DockWork();
  double lastX = work.Left, half = DockWidth(DockMode.Taskbar) / 2;
  if (seats.Count != 6) throw new Exception("Seats");
  for (int i = 0; i < 6; i++) {
   Seat s = seats[i];
   double cx = Left + s.cx;
   if (s.id != order[i] || cx <= lastX || cx < work.Left + half - 0.001 || cx > work.Right - half + 0.001 ||
       Math.Abs(Top + SeatY - work.Bottom) > 0.001) throw new Exception("Seat " + i);
   lastX = cx;
  }
  string[] lines = File.ReadAllLines(prefs);
  if (lines.Length != 17 || ReadCount(lines) != 6) throw new Exception("Group save");
  Array.Resize(ref lines, 7);
  File.WriteAllLines(prefs, lines);
  if (ReadCount(File.ReadAllLines(prefs)) != 1) throw new Exception("Legacy settings");
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#DAE6FA"), null, new Rect(0, 0, 1600, 360));
   g.DrawRectangle(Ink("#303445"), null, new Rect(0, 245, 1600, 115));
   for (int i = 0; i < 6; i++) {
    double x = 150 + i * 260;
    g.PushTransform(new TranslateTransform(x - 134, 245 - 268 * 845.0 / 1024));
    g.PushTransform(new ScaleTransform(268.0 / N, 268.0 / N));
    RenderRoleFrame(g, seats[i].id, true, 0.14, -14, 1, 1, 0.92, 0);
    g.Pop(); g.Pop();
    g.DrawText(new FormattedText(i % 2 == 0 ? "♪" : "♫", CultureInfo.InvariantCulture,
     FlowDirection.LeftToRight, new Typeface(symbolFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 36,
     Ink(new[] { "#DC4175", "#7644BF", "#007F89" }[i % 3]), 1.0), new Point(x + 80, 12 + i % 3 * 14));
   }
  }
  var bmp = new RenderTargetBitmap(1600, 360, 96, 96, PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc = new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using (var file = File.Create("ensemble_check.png")) enc.Save(file);
  for (int i = 0; i < 6; i++) {
   last = -10;
   Hit(true);
   if (activeNotes != i + 1 || seats[i].last != last)
    throw new Exception("Note rotation");
  }
  last = -10;
  SetEnsemble(2); EnsembleDoubleClick();
  if (id != 1 || seats[1].id != 3) throw new Exception("Duo");
  SetEnsemble(3);
  if (seats.Count != 3 || seats[2].id != 5) throw new Exception("Trio");
  SetEnsemble(1);
  if (seats.Count != 0 || artHost.Visibility != Visibility.Visible) throw new Exception("Solo");
  LoadPet(0);
 }
}
