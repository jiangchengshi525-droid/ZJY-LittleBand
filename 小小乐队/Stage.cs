using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

partial class Band {
 static BitmapSource ReadArt(string name, int width) {
  using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) {
   var b = new BitmapImage();
   b.BeginInit();
   b.CacheOption = BitmapCacheOption.OnLoad;
   b.StreamSource = s;
   b.DecodePixelWidth = width;
   b.EndInit();
   b.Freeze();
   return b;
  }
 }

 BitmapSource[] full = new BitmapSource[6], walk = new BitmapSource[6];
 static readonly Rect box = new Rect(0, 0, 1254, 1254);
 static readonly Rect tallFreeBox = new Rect(0, -146, 1254, 1400);
 static readonly Geometry tallFreeBoxGeo = FrozenRect(0, -146, 1254, 1400);
 static readonly RectangleGeometry boxGeo = FrozenRect(0, 0, 1254, 1254);

 static Geometry FrozenGeo(string path) {
  var g = Geometry.Parse(path);
  g.Freeze();
  return g;
 }
 static RectangleGeometry FrozenRect(double x, double y, double w, double h) {
  var g = new RectangleGeometry(new Rect(x, y, w, h));
  g.Freeze();
  return g;
 }
 static Pen FrozenPen(string hex, double thickness) {
  var p = new Pen(Ink(hex), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
  p.Freeze();
  return p;
 }
 static Brush SkinBrush(string innerHex, string outerHex, double cx, double cy, double rx, double ry) {
  var b = new RadialGradientBrush(new GradientStopCollection {
   new GradientStop((Color)ColorConverter.ConvertFromString(innerHex), 0.0),
   new GradientStop((Color)ColorConverter.ConvertFromString(innerHex), 0.55),
   new GradientStop((Color)ColorConverter.ConvertFromString(outerHex), 1.0)
  }) {
   Center = new Point(cx / 1254.0, cy / 1254.0),
   GradientOrigin = new Point(cx / 1254.0, cy / 1254.0),
   RadiusX = rx / 1254.0,
   RadiusY = ry / 1254.0
  };
  b.Freeze();
  return b;
 }

 static readonly System.Collections.Generic.Dictionary<string, Geometry> shapes = new System.Collections.Generic.Dictionary<string, Geometry>();
 static Geometry Shape(string path) {
  Geometry geo;
  if (!shapes.TryGetValue(path, out geo)) { geo = FrozenGeo(path); shapes[path] = geo; }
  return geo;
 }

 // ---- Guitarist (id=0) resources ----
 static readonly Geometry guitarHandCut = FrozenGeo("M255,824 Q274,781 337,777 Q374,809 394,811 Q451,812 477,836 L505,840 478,890 453,914 420,935 386,920 346,881 310,867 255,839Z");
 static readonly Geometry guitarHandShape = FrozenGeo("M261,831 Q278,789 328,777 Q364,812 396,814 Q448,816 473,843 L501,843 475,883 467,883 Q454,907 436,920 Q414,944 382,911 L347,874 304,861Z");
 static readonly Geometry guitarPickShape = FrozenGeo("M446,837 Q461,834 499,842 L473,884 448,867Z");
 static readonly Geometry guitarBodyUnderPatch = FrozenGeo("M252,875 L325,767 520,810 510,940 320,940Z");
 static Pen penStringBass, penStringTreble, penPickupRim, penPickEdge;

 // ---- Accordionist (id=2) resources ----
 static readonly Geometry accBellowsClip = FrozenGeo("M616,687 L640,677 656,690 673,671 691,686 714,663 733,683 754,665 770,681 790,666 807,674 925,655 930,703 797,1011 770,1021 680,1016Z");
 static readonly Geometry accRightClip = FrozenGeo("M922,686 L1070,680 1100,950 1010,1016 991,1011 956,986 937,985 922,997 Q864,985 786,1013Z");
 static readonly Rect sitAccRect = new Rect(0, 0, 1024, 1280);
 static readonly Geometry sitAccBoxGeo = FrozenRect(0, 0, 1024, 1280);
 static readonly Geometry sitAccBellowsClip = FrozenGeo("M518,529 L540,524 550,530 565,521 575,530 590,520 601,528 616,521 628,530 640,523 651,526 727,505 728,546 634,749 565,746Z");
 static readonly Geometry sitAccRightClip = FrozenGeo("M720,535 L842,533 842,755 718,751 704,766 695,765 Q669,747 624,746Z");
 static readonly Geometry accInset = FrozenGeo("M622,691 L792,697 847,859 791,1008 680,1018Z");
 static readonly Geometry sitAccInset = FrozenGeo("M522,532 L642,535 682,643 631,746 565,746Z");
 // Guard the fixed grille from the tilted folds during compression.
 static readonly Geometry accMovingSide = FrozenGeo("M606,630 L1254,630 1254,1100 696,1100Z");
 static readonly Geometry sitAccMovingSide = FrozenGeo("M506,470 L1024,470 1024,820 582,820Z");
 // The sloping folds need overlap at the bottom as the two ends separate.
 static readonly Geometry accHinge = FrozenGeo("M616,687 L641,718 713,1016 680,1016Z");
 static readonly Geometry sitAccHinge = FrozenGeo("M518,529 L536,546 589,745 565,746Z");
 static readonly Geometry accEndFold = FrozenGeo("M866,729 L907,729 791,1011 749,1015Z");
 static readonly Geometry sitAccEndFold = FrozenGeo("M676,567 L711,567 630,746 598,746Z");
 static readonly Brush accBacking = AccordionBacking();
 static Brush AccordionBacking() {
  var brush = new LinearGradientBrush(Color.FromRgb(219, 227, 241), Color.FromRgb(161, 179, 209), 90);
  brush.GradientStops.Add(new GradientStop(Color.FromRgb(189, 204, 228), .55));
  brush.Freeze();
  return brush;
 }
 static Geometry accBodyWithout, accBodyWithoutTall, sitAccBodyWithout;

 // ---- Singers (id=1, 3, 4, 5): WHOLE microphone + hand lowering smoothly away from the mouth ----
 static readonly Geometry[] micHandCut = {
  null,
  // id=1 黄夹克: tight around white mic head + shaft + right fingers (keeps outer ear/cheek intact)
  FrozenGeo("M624,462 C620,418 692,400 738,448 L758,472 812,494 846,546 888,602 918,648 892,684 844,648 780,602 722,576 696,552 686,522 C652,520 628,498 624,462Z"),
  null,
  // id=3 粉西装: tight around black mic head + fingers + shaft down to palm base
  FrozenGeo("M658,548 C656,488 768,480 784,548 L784,602 808,644 820,706 828,766 814,798 780,796 742,752 710,738 682,714 676,674 694,624 682,598 C664,584 658,566 658,548Z"),
  // id=4 蕾丝衬衫: tight around silver mic head + fingers + left shaft
  FrozenGeo("M260,646 L342,566 364,524 414,486 454,480 C512,444 576,496 554,554 L528,576 498,586 486,620 448,660 400,658 358,662 302,690Z"),
  // id=5 黑风衣: tight around mic head + bare white hand (tucks seamlessly behind black glove below)
  FrozenGeo("M676,548 C674,474 794,462 812,542 L816,596 832,626 854,670 872,722 854,756 820,762 786,742 754,730 714,720 698,682 702,640 698,610 C680,594 676,574 676,548Z")
 };

 // Inner face/chin clip strictly following each singer's real cheek & jawline (pulled slightly inward so zero skin tabs protrude past the cheek)
 static readonly Geometry[] faceClip = {
  null,
  FrozenGeo("M600,420 L748,420 Q742,470 704,516 Q664,544 606,536 Q590,480 600,420Z"),
  null,
  FrozenGeo("M640,484 L778,484 Q772,540 728,588 Q682,612 640,586 Q630,536 640,484Z"),
  FrozenGeo("M498,464 L584,464 L584,542 Q558,546 532,526 Q506,506 498,464Z"),
  FrozenGeo("M652,472 L796,472 Q788,528 746,578 Q700,606 654,580 Q646,528 652,472Z")
 };

 // Clothing-matched backing strictly inside real torso below neck/collar (drawn UNDER bodyNoMic so edges tuck cleanly!)
 static readonly Geometry[] torsoBackClip = {
  null,
  FrozenGeo("M694,552 L855,576 896,672 752,650 692,592Z"),
  null,
  FrozenGeo("M700,656 L802,656 818,782 706,756Z"),
  FrozenGeo("M348,602 L476,588 460,664 336,672Z"),
  FrozenGeo("M712,638 L840,642 856,756 714,732Z")
 };

 // Wrist/cuff rotation pivots + strong downward translation so the WHOLE mic clears the mouth cleanly!
 static readonly double[] micPivotX = { 0, 892, 0, 770, 342, 818 };
 static readonly double[] micPivotY = { 0, 666, 0, 774, 682, 776 };
 static readonly double[] micAngle = { 0, -5.0, 0, 5.5, 5.5, 4.5 };
 static readonly double[] micShiftX = { 0, -10, 0, 12, -10, 8 };
 static readonly double[] micShiftY = { 0, 42, 0, 42, 38, 42 };
 static readonly int[] mx = { 0, 664, 0, 698, 546, 714 };
 static readonly int[] my = { 0, 474, 0, 540, 514, 534 };

 static Geometry[] bodyNoMicTall = new Geometry[6];
 static Geometry[] bodyNoMic = new Geometry[6];
 static Geometry[] facePatchClip = new Geometry[6];
 static Geometry[] torsoPatchClip = new Geometry[6];
 static Brush[] skinFill = new Brush[6];
 static Brush[] torsoBackFill = new Brush[6];

 // ---- Standing relaxed arm CSG cache ----
 static readonly Geometry[] sleeves = Array.ConvertAll(new[] {
  "M190,510 L395,540 Q475,556 429,701 L392,812 386,897 372,937 336,995 304,1079 180,1086Z",
  "M709,553 L694,716 703,854 722,912 714,1037 877,1041 870,523Z",
  "M250,445 L422,463 Q481,514 451,646 L401,882 400,948 428,1046 272,1051Z",
  "M694,553 L680,722 687,862 699,1000 840,1000 843,554Z",
  "M225,549 L390,541 415,598 403,695 415,761 369,816 381,924 330,1044 214,1046Z",
  "M660,579 L659,708 686,849 671,964 836,972 844,551Z"
 }, FrozenGeo);
 static readonly Rect standRect = new Rect(0, 0, 1086, 1448);
 static readonly RectangleGeometry standRectGeo = FrozenRect(0, 0, 1086, 1448);
 static readonly RectangleGeometry standTorsoClip = FrozenRect(0, 0, 1086, 1010);
 static Geometry[] relaxedBodyClip = new Geometry[3];
 static bool stageInitialized;

 void InitStageResources() {
  if (stageInitialized) return;
  stageInitialized = true;
  var upper = FrozenRect(0, 0, 1254, 892);
  for (int r = 0; r < 6; r++) {
   reachUpper[r] = new CombinedGeometry(GeometryCombineMode.Exclude, upper, reachSleeves[r]);
   reachJoint[r] = new EllipseGeometry(new Point(elbowX[r] * 1254, elbowY[r] * 1254 + 18), 84, 82);
   reachUpper[r].Freeze();
   reachJoint[r].Freeze();
  }
  penStringBass = FrozenPen("#C7A984", 2.0);
  penStringTreble = FrozenPen("#EFD8B5", 1.7);
  penPickupRim = FrozenPen("#FFE8BE", 4.0);
  penPickEdge = FrozenPen("#681526", 3.0);

  var accExcl = new CombinedGeometry(GeometryCombineMode.Union, accBellowsClip, accRightClip);
  accExcl.Freeze();
  var sitAccExcl = new CombinedGeometry(GeometryCombineMode.Union, sitAccBellowsClip, sitAccRightClip);
  sitAccExcl.Freeze();
  accBodyWithout = new CombinedGeometry(GeometryCombineMode.Exclude, boxGeo, accExcl);
  accBodyWithout.Freeze();
  accBodyWithoutTall = new CombinedGeometry(GeometryCombineMode.Exclude, tallFreeBoxGeo, accExcl);
  accBodyWithoutTall.Freeze();
  sitAccBodyWithout = new CombinedGeometry(GeometryCombineMode.Exclude, sitAccBoxGeo, sitAccExcl);
  sitAccBodyWithout.Freeze();

  for (int i = 0; i < 6; i++) {
   if (micHandCut[i] != null) {
    InitSitSinger(i);
    var ex = new CombinedGeometry(GeometryCombineMode.Exclude, boxGeo, micHandCut[i]);
    ex.Freeze();
    bodyNoMic[i] = ex;
    bodyNoMicTall[i] = new CombinedGeometry(GeometryCombineMode.Exclude, tallFreeBoxGeo, micHandCut[i]);
    bodyNoMicTall[i].Freeze();
    // ONLY fill skin inside the intersection of (old mic+hand) AND (real jawline)!
    var fp = new CombinedGeometry(GeometryCombineMode.Intersect, micHandCut[i], faceClip[i]);
    fp.Freeze();
    facePatchClip[i] = fp;
    // ONLY fill clothing backing inside the intersection of (old mic+hand) AND (real torso below collar)!
    var tp = new CombinedGeometry(GeometryCombineMode.Intersect, micHandCut[i], torsoBackClip[i]);
    tp.Freeze();
    torsoPatchClip[i] = tp;
   }
  }

  // Warm matched skin tones sampled directly from each character's PNG
  skinFill[1] = SkinBrush("#FCE3D4", "#F5CCBE", 656, 478, 86, 80);
  skinFill[3] = SkinBrush("#FBE0D1", "#F4C8BA", 694, 542, 90, 82);
  skinFill[4] = SkinBrush("#FBDAC7", "#F3C7B7", 548, 514, 72, 68);
  skinFill[5] = SkinBrush("#FBE0D2", "#F2C4B7", 710, 534, 90, 82);

  // Subtle clothing-matched backing colors sampled from each character's jacket/suit
  torsoBackFill[1] = Ink("#2A2220"); // dark jacket/tee
  torsoBackFill[3] = Ink("#DFA9A2"); // dusty pink suit lapel
  torsoBackFill[4] = Ink("#E3D2BE"); // cream lace collar shadow
  torsoBackFill[5] = Ink("#29262A"); // dark trench/suit

  for (int g = 0; g < 3; g++) {
   var arms = new CombinedGeometry(GeometryCombineMode.Union, sleeves[g * 2], sleeves[g * 2 + 1]);
   arms.Freeze();
   var body = new CombinedGeometry(GeometryCombineMode.Exclude, standRectGeo, arms);
   body.Freeze();
   relaxedBodyClip[g] = body;
  }
 }

 double strumAt = -5, fromAngle, goalAngle, angle;
 double singUntil = -5, singEnv;
 double bellowsPos, bellowsTarget, bellowsAt = -5;
 int bellowsDir = 1;
 bool frameIsSit;
 BitmapSource[] liftArt = new BitmapSource[6];
 BitmapSource[] sleepArt = new BitmapSource[6];
 bool LiveSit { get { return dockMode == DockMode.Taskbar && !relaying && !dragging && !Sleeping && sitBar[id] != null; } }
 double phrase = -5;

 void Strum(double t, double strength = 1.0) {
  if (t - strumAt < 0.075) return;
  double span = 0.38 + 0.62 * ClampRange(strength, 0.20, 1.45);
  fromAngle = angle;
  goalAngle = goalAngle > 0 ? -13.5 * span : 14.5 * span;
  strumAt = t;
 }

 static void Layer(DrawingContext g, BitmapSource b, Geometry clip, Transform tr) {
  g.PushTransform(tr);
  g.PushClip(clip);
  g.DrawImage(b, box);
  g.Pop(); g.Pop();
 }

 void Instrument(DrawingContext g, double elapsed, double angle) {
  var b = full[0];
  g.PushClip(guitarHandCut);
  // Texture-cloned dark guitar body instead of a stark flat-black triangle
  g.DrawRectangle(Ink("#231C19"), null, box);
  g.DrawImage(b, new Rect(58, -172, 1254, 1254));
  g.PushOpacity(0.32);
  g.DrawGeometry(Ink("#201815"), null, guitarBodyUnderPatch);
  g.Pop();
  // Subtle natural guitar pickup backing (slightly darker metallic gold to match photo texture)
  g.PushTransform(new RotateTransform(-34, 414, 907));
  g.DrawRoundedRectangle(Ink("#B4915C"), null, new Rect(381, 851, 66, 112), 6, 6);
  g.DrawRectangle(Ink("#46352A"), penPickupRim, new Rect(389, 862, 50, 91));
  g.Pop();
  g.Pop();

  for (int n = 0; n < 6; n++) {
   double u = 355 + n * 8, v = 900 + n * 11;
   double z = elapsed - 0.032 - 0.011 * n;
   double ring = z > 0 ? Math.Sin(96 * z) * Math.Exp(-10.5 * z) * 4.2 : 0;
   g.DrawLine(penStringBass, new Point(u, v), new Point(487 + 8 * n, 809 + 11 * n + ring));
   g.DrawLine(penStringTreble, new Point(487 + 8 * n, 809 + 11 * n + ring), new Point(625 + 8 * n, 715 + 11 * n));
  }

  g.DrawEllipse(Ink("#F0C5B4"), null, new Point(309, 823), 30, 28);
  g.PushTransform(new RotateTransform(angle, 290, 816));
  g.DrawEllipse(Ink("#F9D9C8"), null, new Point(299, 822), 31, 25);
  g.DrawGeometry(Ink("#B91939"), penPickEdge, guitarPickShape);
  Layer(g, b, guitarHandShape, Transform.Identity);
  g.Pop();
 }

 void Singer(DrawingContext g, int id, double micMove, double mouthOpen, ImageSource sprite = null, bool tallFree = false) {
  var body = sprite ?? full[id];
  Rect bounds = tallFree ? tallFreeBox : box;
  if (micMove < 0.002 && mouthOpen < 0.002) {
   g.DrawImage(body, bounds);
   return;
  }
  var b = full[id];
  double move = Ease(micMove);

  // 1. Draw clothing backing & warm skin fill UNDER bodyNoMic to eliminate 1px anti-aliasing seam lines!
  g.PushClip(torsoPatchClip[id]);
  g.DrawRectangle(torsoBackFill[id], null, box);
  g.Pop();

  g.PushClip(facePatchClip[id]);
  g.DrawRectangle(skinFill[id], null, box);
  g.Pop();

  // 2. Original body excluding old mic+hand cleanly overlays the edges of both backing patches
  g.PushClip(tallFree ? bodyNoMicTall[id] : bodyNoMic[id]);
  g.DrawImage(body, bounds);
  g.Pop();

  // 3. Expressive singing mouth revealed cleanly once the whole mic drops below the lip line
  double lip = Ease((move - 0.18) / 0.52) * Math.Max(0.35, mouthOpen);
  if (lip > 0.02) {
   double u = mx[id], v = my[id];
   double rw = 11.5 + 3.0 * mouthOpen;
   double rh = Math.Max(3.0, lip * 13.0);
   g.DrawEllipse(Ink("#6C3632"), null, new Point(u, v), rw, rh);
   g.DrawEllipse(Ink("#F89290"), null, new Point(u, v + rh * 0.40), rw * 0.58, rh * 0.34);
  }

  // 4. Move the WHOLE microphone + holding hand smoothly downward around the wrist pivot!
  var tr = new TransformGroup();
  tr.Children.Add(new RotateTransform(micAngle[id] * move, micPivotX[id], micPivotY[id]));
  tr.Children.Add(new TranslateTransform(micShiftX[id] * move, micShiftY[id] * move));
  Layer(g, b, micHandCut[id], tr);
 }

 void Reeds(DrawingContext g, double pull, ImageSource sprite = null, bool tallFree = false) {
  Accordion(g, pull, false, sprite ?? full[2], tallFree);
 }

 void ReedsSitBar(DrawingContext g, double pull, BitmapSource sprite) {
  Accordion(g, pull, true, sprite);
 }

 void Accordion(DrawingContext g, double pull, bool sit, ImageSource src, bool tallFree = false) {
  Rect rect = sit ? sitAccRect : box;
  ImageSource body = src;
  if (tallFree) src = full[2]; // Animated folds use the original square coordinates.
  Rect bounds = tallFree ? tallFreeBox : rect;
  if (Math.Abs(pull) < 0.004) {
   g.DrawImage(body, bounds);
   return;
  }
  double dx = (sit ? 54.0 : 72.0) * pull;
  double sx = 1.0 + dx / (sit ? 185.0 : 240.0);
  g.DrawGeometry(accBacking, null, sit ? sitAccInset : accInset);
  g.PushClip(sit ? sitAccBodyWithout : tallFree ? accBodyWithoutTall : accBodyWithout);
  g.DrawImage(body, bounds);
  g.Pop();

  g.PushClip(sit ? sitAccMovingSide : accMovingSide);
  if (dx > 0) {
   g.PushClip(sit ? sitAccHinge : accHinge);
   g.DrawImage(src, rect);
   g.Pop();
  }
  // Both moving pieces fan around the same lower hinge.
  g.PushTransform(new RotateTransform(-2.2 * pull, sit ? 565 : 672, sit ? 745 : 1018));
  if (dx > 0) {
   g.PushTransform(new TranslateTransform(dx, 0));
   g.PushClip(sit ? sitAccEndFold : accEndFold);
   g.DrawImage(src, rect);
   g.Pop(); g.Pop();
  }
  g.PushTransform(new ScaleTransform(sx, 1, sit ? 518 : 608, sit ? 635 : 855));
  g.PushClip(sit ? sitAccBellowsClip : accBellowsClip);
  g.DrawImage(src, rect);
  g.Pop(); g.Pop();
  g.PushTransform(new TranslateTransform(dx, 0));
  g.PushClip(sit ? sitAccRightClip : accRightClip);
  g.DrawImage(src, rect);
  g.Pop();
  g.Pop(); g.Pop(); g.Pop();
 }

 struct EyeOverlay {
  public double Cx, Cy, Rx, Ry;
  public string SkinHex;
  public EyeOverlay(double cx, double cy, double rx, double ry, string skinHex) {
   Cx = cx; Cy = cy; Rx = rx; Ry = ry; SkinHex = skinHex;
  }
 }

 static readonly EyeOverlay[][] seatEyeOverlays = {
  new[] { new EyeOverlay(601.16, 470.49, 22.0, 29.5, "#FCDCCE"), new EyeOverlay(736.00, 427.86, 16.5, 26.0, "#FBDDCF") },
  new EyeOverlay[0], // id=1 wears dark sunglasses
  new[] { new EyeOverlay(575.76, 461.91, 21.0, 31.0, "#FBDDCC"), new EyeOverlay(732.72, 417.36, 18.5, 28.5, "#FCDBCA") },
  new[] { new EyeOverlay(618.59, 468.55, 22.0, 26.0, "#FBE0D2"), new EyeOverlay(766.05, 427.25, 18.0, 26.0, "#FCDDCD") },
  new[] { new EyeOverlay(502.44, 397.15, 20.0, 31.0, "#FACFBA"), new EyeOverlay(661.91, 425.65, 19.0, 21.5, "#FBDCCA") },
  new[] { new EyeOverlay(623.90, 428.92, 20.0, 26.5, "#FCE0D2"), new EyeOverlay(768.57, 381.84, 20.0, 22.5, "#FBDED0") }
 };

 static readonly Pen blinkLashPen=FrozenPen("#2B1A16",6.2);
 double blinkNext = double.PositiveInfinity, blinkStart = -10;

 bool Blinking(double t) { return t >= blinkStart && t - blinkStart < 0.265; }

 double UpdateBlink(double t, bool forceHappyClose) {
  if (t < 0) return 0;
  if (Sleeping && dockMode == DockMode.Free) return 1.0;
  if (double.IsPositiveInfinity(blinkNext)) blinkNext = t + 3.0 + random.NextDouble() * 2.4;
  if (t >= blinkNext) {
   blinkStart = t;
   blinkNext = t + 3.2 + random.NextDouble() * 2.5;
  }
  double el = t - blinkStart;
  double natural = 0;
  if (el >= 0 && el < 0.065) natural = Smooth5(el / 0.065);
  else if (el >= 0.065 && el < 0.175) natural = 1.0;
  else if (el >= 0.175 && el < 0.265) natural = 1.0 - Smooth5((el - 0.175) / 0.090);
  if (forceHappyClose) {
   double pf = t - touched;
   if (pf >= 0 && pf < 0.68) {
    double happy = Smooth5(pf / 0.09) * (1.0 - Smooth5((pf - 0.48) / 0.20));
    if (happy > natural) natural = happy;
   }
  }
  return dockMode == DockMode.Free ? Math.Max(natural, Chew(t)) : natural;
 }

 void DrawSeatBlink(DrawingContext g, int r, double closeAmount) {
  DrawLids(g, seatEyeOverlays[r], closeAmount);
 }

 void DrawSitBarBlink(DrawingContext g, int r, double closeAmount) {
  DrawLids(g, sitEyeOverlays[r], closeAmount);
 }

 void DrawLids(DrawingContext g, EyeOverlay[] eyes, double closeAmount) {
  if (eyes == null || eyes.Length == 0 || closeAmount <= 0.015) return;

  double c = ClampRange(closeAmount, 0, 1);
  double tiltDeg = 0;
  if (eyes.Length >= 2) {
   tiltDeg = Math.Atan2(eyes[1].Cy - eyes[0].Cy, eyes[1].Cx - eyes[0].Cx) * 180.0 / Math.PI;
   tiltDeg = ClampRange(tiltDeg * 0.55, -14.0, 14.0);
  }
  for (int i = 0; i < eyes.Length; i++) {
   EyeOverlay e = eyes[i];
   double padX = e.Rx * 1.40, padY = e.Ry * 1.32;
   double top = e.Cy - padY;
   double lidBottom = top + (padY * 2.04) * Math.Min(1.0, c * 1.38);
   g.PushClip(new EllipseGeometry(new Point(e.Cx, e.Cy), padX, padY));
   g.DrawRectangle(Ink(e.SkinHex), null, new Rect(e.Cx - padX - 2, top - 2, padX * 2 + 4, lidBottom - top + 2));
   g.Pop();
   double lashY = e.Cy - e.Ry * 0.80 + e.Ry * 1.32 * c;
   double arch = (c < 0.68) ? (3.5 * (1.0 - c / 0.68)) : (-e.Ry * 0.60 * Smooth5((c - 0.68) / 0.32));
   double halfW = e.Rx * (0.98 + 0.24 * c);
   var fig = new PathFigure(new Point(e.Cx - halfW, lashY + Math.Max(0, -arch * 0.35)), new PathSegment[] {
    new QuadraticBezierSegment(new Point(e.Cx, lashY + arch), new Point(e.Cx + halfW, lashY + Math.Max(0, -arch * 0.35)), true)
   }, false);
   g.PushTransform(new RotateTransform(tiltDeg, e.Cx, e.Cy));
   g.PushOpacity(Math.Min(1.0, c * 1.6));
   g.DrawGeometry(null, blinkLashPen, new PathGeometry(new[] { fig }));
   g.Pop(); g.Pop();
  }
 }


 static readonly EyeOverlay[][] sitAltEyeOverlays = {
  new[] { new EyeOverlay(329.62,365.24,14.0,20.0,"#FAD4C4"), new EyeOverlay(423.08,390.82,17.5,22.0,"#FAD4C5") },
  new EyeOverlay[0],
  new[] { new EyeOverlay(400.69,345.88,14.5,21.0,"#FBD8C5"), new EyeOverlay(500.79,374.17,17.5,21.5,"#FBD9C8") },
  new[] { new EyeOverlay(352.55,370.52,13.5,17.5,"#FAD5C1"), new EyeOverlay(447.79,395.86,17.0,21.0,"#FBD5C3") },
  new[] { new EyeOverlay(370.21,351.32,12.0,21.5,"#FAD0BC"), new EyeOverlay(444.18,370.77,14.5,17.5,"#FBD7C4") },
  new[] { new EyeOverlay(385.21,327.00,15.5,22.5,"#FAD5C9"), new EyeOverlay(479.19,355.64,18.5,23.0,"#FBD4C7") }
 };
 static readonly EyeOverlay[][] sitEyeOverlays = {
  new[] { new EyeOverlay(488.82,385.14,15.5,19,"#FBDDCC"), new EyeOverlay(584.11,356.96,12,16.5,"#FBDECD") },
  new EyeOverlay[0],
  new[] { new EyeOverlay(511.23,380.17,15.5,19,"#FCDFCF"), new EyeOverlay(615.32,352.05,12.5,18,"#FBDECE") },
  new[] { new EyeOverlay(576.5,398.09,15,19,"#FBDAC9"), new EyeOverlay(673.05,373.95,11,17,"#FBD7C5") },
  new[] { new EyeOverlay(578.82,375.93,14,19,"#FBD8C7"), new EyeOverlay(656.26,354.86,9.5,18.5,"#FBD5C4") },
  new[] { new EyeOverlay(534.43,358.1,15.5,20.5,"#FBDCCE"), new EyeOverlay(629.04,329.22,13,20,"#FBDCCE") }
 };

 static readonly Geometry[] sitMicHandCut = {
  null,
  FrozenGeo("M269,496 Q269,454 291,449 Q307,425 337,426 C344,384 410,388 415,431 Q417,468 369,470 Q374,488 346,509 L335,527 Q319,532 305,526 L283,547 280,547 Q254,578 235,544 L245,523 247,517Z"),
  null,
  FrozenGeo("M585,484 C573,429 669,425 663,487 L658,501 664,514 Q679,518 675,533 L681,572 685,611 Q683,628 652,627 L641,598 Q628,606 616,605 L590,575 611,541 615,527 606,514Z"),
  FrozenGeo("M662,481 C609,459 632,389 690,418 Q700,426 704,432 Q722,430 735,443 Q756,456 760,479 L760,495 785,518 789,529 Q810,553 777,570 L749,545 744,545 735,538 Q717,550 694,529 L696,523 Q663,501 667,480Z"),
  FrozenGeo("M510,572 L509,548 C500,501 579,498 576,551 L573,572 567,581 Q581,588 573,597 Q583,606 573,616 L574,629 Q610,634 601,684 Q598,705 567,701 L566,727 Q550,747 533,727 L532,701 Q512,697 521,679 L520,659 517,645 504,650 Q491,633 492,610 L507,582Z")
 };
 static readonly Geometry[] sitFaceClip = {
  null,FrozenGeo("M312,379 H440 V464 Q364,452 327,426 L312,408Z"),null,
  FrozenGeo("M558,415 H683 V454 Q633,486 558,485Z"),
  FrozenGeo("M610,390 H684 L682,413 Q665,443 610,455Z"),
  FrozenGeo("M520,393 H634 L620,428 Q575,446 520,443Z")
 };
 static readonly Geometry[] sitTorsoBackClip = {
  null,FrozenGeo("M243,555 Q266,520 323,513 L347,511 337,572 320,604 H243Z"),null,
  FrozenGeo("M570,482 L604,477 622,504 653,530 696,594 V641 H570Z"),
  FrozenGeo("M678,584 L689,526 Q706,508 740,538 L731,587Z"),
  FrozenGeo("M470,490 H670 V755 H530Z")
 };
 static readonly Geometry[] sitFacePatchClip = new Geometry[6], sitTorsoPatchClip = new Geometry[6], sitBodyNoMic = new Geometry[6];
 static readonly Brush[] sitSkinFill = new Brush[6], sitTorsoBackFill = new Brush[6];
 static readonly double[] sitMx={0,398,0,626,624,571}, sitMy={0,423,0,449,427,420},
  sitMicPivotX={0,320,0,605,713,600}, sitMicPivotY={0,521,0,591,531,646},
  sitMicShiftX={0,-4,0,8,6,0}, sitMicShiftY={0,32,0,29,23,16}, sitMicAngle={0,9,0,4,-12,2};

 static Geometry SitCombine(GeometryCombineMode op, Geometry a, Geometry b) {
  var clip = new CombinedGeometry(op,a,b);
  clip.Freeze();
  return clip;
 }

 static void InitSitSinger(int r) {
  Geometry cut = sitMicHandCut[r];
  sitBodyNoMic[r] = SitCombine(GeometryCombineMode.Exclude,sitAccBoxGeo,cut);
  var under=SitCombine(GeometryCombineMode.Union,cut,cut.GetWidenedPathGeometry(new Pen(Brushes.Black,5)));
  sitFacePatchClip[r] = SitCombine(GeometryCombineMode.Intersect,under,sitFaceClip[r]);
  sitTorsoPatchClip[r] = SitCombine(GeometryCombineMode.Intersect,under,sitTorsoBackClip[r]);
  string[] skin={null,"#FBDBCE",null,"#FCDBCB","#FDDCCA","#FBDED2"};
  string[] edge={null,"#F5CABD",null,"#FACBBB","#F9C7B3","#F7CBBC"};
  string[] cloth={null,"#382D29",null,"#EFAE9D","#FAE5D7","#292429"};
  var brush=new RadialGradientBrush((Color)ColorConverter.ConvertFromString(skin[r]),(Color)ColorConverter.ConvertFromString(edge[r])) {
   MappingMode=BrushMappingMode.Absolute, Center=new Point(sitMx[r],sitMy[r]-10),
   GradientOrigin=new Point(sitMx[r],sitMy[r]-10), RadiusX=148,RadiusY=108
  };
  brush.Freeze();
  sitSkinFill[r]=brush;
  sitTorsoBackFill[r]=Ink(cloth[r]);
 }

 static readonly Pen sitJawPen=FrozenPen("#975743",2.2);
 static readonly Geometry[] sitJaw={
  null,FrozenGeo("M326,425 Q364,452 440,464"),null,
  FrozenGeo("M558,485 Q633,486 683,454"),
  FrozenGeo("M610,455 Q665,443 682,413"),null
 };

 // Cache the two fixed cutouts in source coordinates. Mouth, pivot and blink stay live.
 // A baked sprite owns both cached layers, including during ensemble preloading.
 readonly System.Collections.Generic.Dictionary<BitmapSource,BitmapSource[]> singerLayers =
  new System.Collections.Generic.Dictionary<BitmapSource,BitmapSource[]>();
 bool UseFormArt(int r) {
  return AccessoryForRole(r)!=AccessoryMode.Animal && IsAltForm(r);
 }
 BitmapSource TaskbarSprite(int r,bool alt) {
  if(UseFormArt(r)) {
   EnsureAltFormArt();
   return (alt ? altFormAlt : altFormSit)[r];
  }
  return SittingSprite(r,alt) ?? (alt ? sitBarAlt : sitBar)[r];
 }
 BitmapSource SittingSprite(int r,bool alt) {
  var set=EnsureAccessoryArt(AccessoryForRole(r));
  return set==null ? null : (alt ? set.alt[r] : set.sit[r]);
 }
 BitmapSource SingerLayer(int r,bool hand) {
  return SingerLayer(r,hand,SittingSprite(r,false) ?? sitBar[r]);
 }
 BitmapSource SingerLayer(int r,bool hand,BitmapSource sprite) {
  BitmapSource[] cache;
  if(!singerLayers.TryGetValue(sprite,out cache)) singerLayers[sprite]=cache=new BitmapSource[2];
  int index=hand ? 1 : 0;
  if(cache[index]!=null) return cache[index];
  var visual=new DrawingVisual();
  using(var g=visual.RenderOpen()) {
   g.PushTransform(new ScaleTransform(.5,.5));
   if(hand) DrawSingerHand(g,r,sprite); else DrawSingerBody(g,r,sprite);
   g.Pop();
  }
  var layer=new RenderTargetBitmap(512,640,96,96,PixelFormats.Pbgra32);
  layer.Render(visual);
  layer.Freeze();
  return cache[index]=layer;
 }
 void DrawSingerHand(DrawingContext g,int r,BitmapSource sprite) {
  g.PushClip(sitMicHandCut[r]);
  g.DrawImage(sprite,sitAccRect);
  g.Pop();
 }
 void DrawSingerBody(DrawingContext g,int r,BitmapSource sprite) {
  var b=sprite;
  g.DrawGeometry(sitTorsoBackFill[r],null,sitTorsoPatchClip[r]);
  if(r==3) {
   g.PushClip(sitTorsoPatchClip[r]);
   g.PushOpacity(.54);
   g.DrawImage(b,new Rect(149,-28,1024,1280));
   g.Pop(); g.Pop();
  }
  g.DrawGeometry(sitSkinFill[r],null,sitFacePatchClip[r]);
  if(sitJaw[r]!=null) {
   g.PushClip(sitMicHandCut[r]);
   g.DrawGeometry(null,sitJawPen,sitJaw[r]);
   g.Pop();
  }
  g.PushClip(sitBodyNoMic[r]);
  g.DrawImage(b,sitAccRect);
  g.Pop();
 }
 void SingerSitBar(DrawingContext g,int r,double sing,double mouth,BitmapSource sprite) {
  var b=sprite;
  if(sing<.002 && mouth<.002) { g.DrawImage(b,sitAccRect); return; }
  double move=Ease(sing);
  if(ensembleCount>1) g.DrawImage(SingerLayer(r,false,sprite),sitAccRect);
  else DrawSingerBody(g,r,sprite);
  double lip=Ease((move-.18)/.52)*Math.Max(.35,mouth);
  if(lip>.02) {
   double x=sitMx[r], y=sitMy[r], w=8+2*mouth, h=Math.Max(2,10*lip);
   g.DrawEllipse(Ink("#6C3632"),null,new Point(x,y),w,h);
   g.DrawEllipse(Ink("#F89290"),null,new Point(x,y+.4*h),.58*w,.34*h);
  }
  g.PushTransform(new TranslateTransform(move*sitMicShiftX[r],move*sitMicShiftY[r]));
  g.PushTransform(new RotateTransform(move*sitMicAngle[r],sitMicPivotX[r],sitMicPivotY[r]));
  if(ensembleCount>1) g.DrawImage(SingerLayer(r,true,sprite),sitAccRect);
  else DrawSingerHand(g,r,sprite);
  g.Pop(); g.Pop();
 }

 static readonly Geometry sitStrumCut=FrozenGeo("M242,653 Q261,615 302,616 L329,635 Q379,638 396,654 L423,660 403,687 398,684 Q385,710 356,719 Q338,715 303,682Z");
 static readonly Geometry sitStrumHand=FrozenGeo("M245,653 Q264,616 301,618 L329,638 Q378,639 395,656 L420,660 402,684 398,682 Q386,696 381,697 Q374,704 368,704 Q360,716 349,711 L307,678Z");

 void InstrumentSitBar(DrawingContext g,double elapsed,double a,BitmapSource sprite) {
  var b=sprite;
  g.DrawImage(b,sitAccRect);
  if(elapsed>=.85) return;
  g.PushClip(sitStrumCut);
  g.DrawRectangle(Ink("#271F1D"),null,sitAccRect);
  g.PushOpacity(.45);
  g.DrawImage(b,new Rect(24,-76,1024,1280));
  g.Pop();
  g.PushTransform(new RotateTransform(-32,370,704));
  g.DrawRoundedRectangle(Ink("#DAA768"),null,new Rect(349,670,42,68),4,4);
  g.DrawRectangle(Ink("#594336"),penPickupRim,new Rect(354,676,32,56));
  g.Pop();
  for(int n=0;n<6;n++) {
   double x=304+5*n,y=688+8*n,z=elapsed-.032-.011*n;
   double ring=z>0?Math.Sin(96*z)*Math.Exp(-10.5*z)*3:0;
   Point mid=new Point(x+70,y-43+ring);
   g.DrawLine(penStringBass,new Point(x,y),mid);
   g.DrawLine(penStringTreble,mid,new Point(x+122,y-75));
  }
  g.DrawEllipse(Ink("#F8D5C3"),null,new Point(279,644),42,30);
  g.Pop();
  g.PushTransform(new RotateTransform(a,276,642));
  g.PushClip(sitStrumHand);
  g.DrawImage(b,sitAccRect);
  g.Pop(); g.Pop();
 }

 static ScaleTransform SitScale() {
  var scale = new ScaleTransform(N/1024.0,N/1024.0);
  scale.Freeze();
  return scale;
 }
 static readonly ScaleTransform sitScale = SitScale();
 static RectangleGeometry SitClip(Rect rect) {
  var clip = new RectangleGeometry(rect);
  clip.Freeze();
  return clip;
 }
 // Fill the wedge exposed at the knee when the lower mask rotates.
 static readonly RectangleGeometry kneeBacking = SitClip(new Rect(0,843,1024,42));
 static readonly RectangleGeometry sitUpperClip = SitClip(new Rect(0,0,1024,848));
 static readonly RectangleGeometry sitLeftLegClip = SitClip(new Rect(0,843,512,437));
 static readonly RectangleGeometry sitRightLegClip = SitClip(new Rect(512,843,512,437));
 // Some drawings are off-center. Place the mask boundary in the transparent
 // gap between boots. The reverse black coat and crossed boots move together.
 static readonly int[] legSplit = { 512,460,540,574,582,534, 512,564,512,450,442,800 };
 static RectangleGeometry[] LegClips(bool leftLeg) {
  var clips = new RectangleGeometry[legSplit.Length];
  for (int i = 0; i < clips.Length; i++) {
   int split = legSplit[i];
   clips[i] = split == 512 ? (leftLeg ? sitLeftLegClip : sitRightLegClip) :
    SitClip(new Rect(leftLeg ? 0 : split,843,leftLeg ? split : 1024-split,437));
  }
  return clips;
 }
 static readonly RectangleGeometry[] leftLegMasks = LegClips(true), rightLegMasks = LegClips(false);
 const int SwingSteps = 200;
 static RotateTransform[] LegTurns(int sign, int pivot) {
  var turns = new RotateTransform[2 * SwingSteps + 1];
  for (int i = -SwingSteps; i <= SwingSteps; i++) {
   var rotation = new RotateTransform(sign * i * 6.5 / SwingSteps, pivot, 845);
   rotation.Freeze();
   turns[i + SwingSteps] = rotation;
  }
  return turns;
 }
 static readonly RotateTransform[] leftTurns = LegTurns(1,435), rightTurns = LegTurns(-1,589);
 static void DrawLeg(DrawingContext g, BitmapSource sprite, Geometry clip, Transform rotation) {
  g.PushTransform(rotation);
  g.PushClip(clip);
  g.DrawImage(sprite,sitAccRect);
  g.Pop(); g.Pop();
 }

 // Move the complete alternate illustration, including leg masks and eyelids,
 // in one coordinate system. The seated pivot keeps the hips near the ledge.
 BitmapSource[] altFormFull, altFormSit, altFormAlt;
 void EnsureAltFormArt() {
  if(altFormFull!=null) return;
  altFormFull=new BitmapSource[6];
  altFormSit=new BitmapSource[6];
  altFormAlt=new BitmapSource[6];
  for(int r=0;r<6;r++) {
   altFormFull[r]=ReadArt("petform"+r,0);
   altFormSit[r]=ReadArt("sitbarform"+r,0);
   altFormAlt[r]=ReadArt("sitbaraltform"+r,0);
  }
 }

 // Alternate vocalists use the existing strum/bellows envelopes. The other
 // four members already have a sustained singing envelope and syllable pulse.
 static Matrix FormPerformance(int r,double elapsed,double bellows,double sing,double mouth,double time,bool free) {
  double power=r==0 ? Ease(elapsed/.09)*(1-Ease((elapsed-.24)/.44)) : r==2 ? Math.Abs(bellows) : sing;
  Matrix pose=Matrix.Identity;
  if(power<=.004 && mouth<=.004) return pose;
  double phase=time*10+r*1.13, tilt, lift;
  switch(r) {
   case 1: tilt=1.8*Math.Sin(phase*2); lift=-12*Math.Pow(Math.Sin(phase*1.6),4); break;
   case 3: tilt=4*Math.Sin(phase*1.5); lift=25*Math.Abs(Math.Sin(phase*1.5)); break;
   case 4: tilt=6*Math.Sin(phase*1.25); lift=16+12*Math.Cos(phase*2.5); break;
   case 5: tilt=2.5*Math.Sin(phase*.68); lift=-14*(1-Math.Cos(phase*.68)); break;
   default: tilt=3.6*Math.Sin(phase); lift=17+10*Math.Cos(phase*2); break;
  }
  pose.RotateAt(power*tilt,free ? 627 : 512,free ? 1080 : 845);
  pose.Translate(0,-power*lift+(r==5 || r==1 ? 8 : -8)*mouth);
  return pose;
 }

 static Matrix AltPerformance(int roleId, double strumElapsed, double strumAngle,
     double bellows, double sing, double mouth, double time, bool free = false) {
  double x = free ? 627 : 512, y = free ? 1080 : (roleId == 2 ? 650 : 845);
  Matrix pose = Matrix.Identity;
  if (roleId == 0) {
   if (strumElapsed >= .85) return pose;
   pose.RotateAt(strumAngle * .22, x, y);
   pose.Translate(0, -14 * Math.Sin(Math.PI * Ease(strumElapsed / .32)));
  } else if (roleId == 2) {
   if (Math.Abs(bellows) <= .004) return pose;
   pose.ScaleAt(1.0 + .045 * bellows, 1, x, y);
   pose.RotateAt(-2.0 * bellows, x, y);
  } else if (sing > .004 || mouth > .004) {
   double phase = time * 10 + roleId * 1.13;
   pose.RotateAt(sing * 2.8 * Math.Sin(phase), x, y);
   pose.Translate(0, -12 * mouth - sing * (8 + 7 * Math.Cos(2 * phase)));
  }
  return pose;
 }

 void RenderRoleFrame(DrawingContext g, int roleId, bool sit, double strumElapsed, double strumAngle, double bellows, double sing, double mouth, double blinkClose, bool useAlt = false, double legSwing = 0, double performanceTime = 0, Emote expression = Emote.None) {
  bool isAnimal = AccessoryForRole(roleId) == AccessoryMode.Animal;
  bool form = UseFormArt(roleId);
  if(sit) {
   g.PushTransform(sitScale);
   bool alt = useAlt && sitBarAlt[roleId] != null;
   BitmapSource sprite = TaskbarSprite(roleId,alt);
   bool baked = !form && sprite != (alt ? sitBarAlt : sitBar)[roleId];
   Matrix groove = form ? FormPerformance(roleId,strumElapsed,bellows,sing,mouth,performanceTime,false) :
    (alt || isAnimal) ? AltPerformance(roleId, strumElapsed, strumAngle, bellows, sing, mouth, performanceTime) : Matrix.Identity;
   if (!groove.IsIdentity) g.PushTransform(new MatrixTransform(groove));
   DrawLivingBackdrop(g,roleId,alt,true,false);
   bool swing = !form && !isAnimal && Math.Abs(legSwing) > .004;
   if (swing) {
    int key = SwingSteps + (int)Math.Round(Clamp(legSwing) * SwingSteps);
    g.PushClip(kneeBacking);
    g.DrawImage(sprite,sitAccRect);
    g.Pop();
    int mask = roleId + (alt ? 6 : 0);
    DrawLeg(g, sprite, leftLegMasks[mask], leftTurns[key]);
    if (mask != 11) DrawLeg(g, sprite, rightLegMasks[mask], rightTurns[key]);
    g.PushClip(sitUpperClip);
   }
   if (form || alt || isAnimal) g.DrawImage(sprite, sitAccRect);
   else if(roleId==0) InstrumentSitBar(g,strumElapsed,strumAngle,sprite);
   else if(roleId==2) ReedsSitBar(g,bellows,sprite);
   else SingerSitBar(g,roleId,sing,mouth,sprite);
   if(swing) g.Pop();
   if (!isAnimal && blinkClose > .015) {
    if(alt) DrawLids(g,sitAltEyeOverlays[roleId],blinkClose);
    else DrawSitBarBlink(g,roleId,blinkClose);
   }
   if (!baked) DrawAccessory(g,roleId,alt,true,false);
   DrawExpression(g,roleId,alt ? sitAltEyeOverlays[roleId] : sitEyeOverlays[roleId],expression,alt,false);
   DrawLivingProps(g,roleId,alt,true,false);
   if (!groove.IsIdentity) g.Pop();
  } else {
   g.PushTransform(new ScaleTransform(N/1254.0,N/1254.0));
   var accessory = AccessoryForRole(roleId);
   if(form) EnsureAltFormArt();
   var set = form ? null : EnsureAccessoryArt(accessory);
   var sprite = form ? altFormFull[roleId] : set==null ? null : set.full[roleId];
   bool baked = !form && sprite != null;
   Matrix groove = form ? FormPerformance(roleId,strumElapsed,bellows,sing,mouth,performanceTime,true) :
    isAnimal ? AltPerformance(roleId, strumElapsed, strumAngle, bellows, sing, mouth, performanceTime, true) : Matrix.Identity;
   if (!groove.IsIdentity) g.PushTransform(new MatrixTransform(groove));
   DrawLivingBackdrop(g,roleId,false,false,false);
   bool tallFree = baked && (accessory == AccessoryMode.Animal || accessory == AccessoryMode.BirthdayStar || accessory == AccessoryMode.Xmas || accessory == AccessoryMode.Party);
   if (form || isAnimal) g.DrawImage(sprite ?? full[roleId], tallFree ? tallFreeBox : box);
   else if(roleId==0) {
    g.DrawImage(sprite ?? full[0], tallFree ? tallFreeBox : box);
    if(strumElapsed<.85) Instrument(g,strumElapsed,strumAngle);
   } else if(roleId==2) Reeds(g,bellows,sprite,tallFree);
   else Singer(g,roleId,sing,mouth,sprite,tallFree);
   if (!isAnimal && blinkClose > .015) DrawSeatBlink(g,roleId,blinkClose);
   if (!baked) DrawAccessory(g,roleId,false,false,false);
   DrawExpression(g,roleId,seatEyeOverlays[roleId],expression,false,true);
   DrawLivingProps(g,roleId,false,false,false);
   if (!groove.IsIdentity) g.Pop();
  }
  g.Pop();
 }

 int pId = -1;
 bool pSit, pAlt;
 double pSwing;
 double pStrum = -1, pAng = 999, pBellows = 999, pSing = -1, pMouth = -1, pBlink = -1;

 void Perform(double time, double dt) {
  frameIsSit=LiveSit;
  if (time >= 0 && Sleeping && dockMode == DockMode.Taskbar && drawn == id && pId == id) return;
  double elapsed=time>=0 ? time-strumAt : 1;
  if(id==0 && elapsed<.85) {
   double a = Ease(elapsed / 0.105);
   angle = fromAngle + (goalAngle - fromAngle) * a;
   if (elapsed > 0.22) angle *= 1 - Ease((elapsed - 0.22) / 0.26);
  }
  double f=time-phrase;
  double mouth=time>=0 && f>=0 && f<.40 ? Ease(f/.075)*(1-Ease((f-.16)/.22)) : 0;
  mouth *= 0.45 + 0.55 * Math.Min(1.2, singPower);
  double blink=time>=0 && id!=1 ? UpdateBlink(time,headPat) : 0;
  bool useAlt = frameIsSit && UseAltSit(id, WantRight(id,0,1));
  double legSwing = frameIsSit ? Math.Round(soloIdle.swing * SwingSteps) / SwingSteps : 0;
  blink = Math.Max(blink, soloIdle.lids);
  double bPos = time >= 0 ? bellowsPos : 0;
  double eKey = (id == 0 && elapsed < 0.85) ? elapsed : 1.0;
  double aKey = (id == 0 && elapsed < 0.85) ? angle : 0.0;
  bool singingAlt = (useAlt || IsAltForm(id) || AccessoryForRole(id) == AccessoryMode.Animal) && (singEnv > .004 || mouth > .004 || elapsed < .85 || Math.Abs(bPos) > .004);
  Emote expression = Expression(null,time);
  if (lastExpression == expression && !singingAlt && time >= 0 && drawn == id && pId == id && pSit == frameIsSit && pAlt == useAlt && pSwing == legSwing &&
      Math.Abs(eKey - pStrum) < 0.0005 && Math.Abs(aKey - pAng) < 0.05 &&
      Math.Abs(bPos - pBellows) < 0.002 && Math.Abs(singEnv - pSing) < 0.002 &&
      Math.Abs(mouth - pMouth) < 0.002 && Math.Abs(blink - pBlink) < 0.002) return;
  lastExpression = expression;
  pAlt = useAlt; pSwing = legSwing;
  pId = id; pSit = frameIsSit; pStrum = eKey; pAng = aKey; pBellows = bPos; pSing = singEnv; pMouth = mouth; pBlink = blink;
  using(var g=live.Open())
   RenderRoleFrame(g,id,frameIsSit,elapsed,angle,bPos,singEnv,mouth,blink,useAlt,legSwing,time,expression);
 }

 void CheckSitBarAnim() {
  var sheet=new DrawingVisual();
  int[] cx={425,382,584,620,643,564}, cy={518,445,534,494,447,507};
  using(var g=sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#263042"),null,new Rect(0,0,1920,1280));
   for(int row=0;row<3;row++) for(int r=0;r<6;r++) {
    double x=320*r,y=row*426;
    string label=r+" "+"生醒亮糊虎远"[r]+"    "+new[]{"rest","live","blink"}[row];
    g.DrawText(new FormattedText(label,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei"),16,Brushes.White,1.0),new Point(x+12,y+4));
    g.PushClip(new RectangleGeometry(new Rect(x+2,y+30,316,394)));
    g.PushTransform(new TranslateTransform(x+160-cx[r]*2.0*N/1024,y+227-cy[r]*2.0*N/1024));
    g.PushTransform(new ScaleTransform(2,2));
    double active=row==0?0:1;
    RenderRoleFrame(g,r,true,row==0?1:.14,row==1?-14:14,active,active,.92*active,row==2?1:0);
    g.Pop(); g.Pop(); g.Pop();
   }
  }
  var bmp=new RenderTargetBitmap(1920,1280,96,96,PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var enc=new PngBitmapEncoder();
  enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create("sitbar_anim_check.png")) enc.Save(file);
 }

 readonly DrawingGroup stageGroup = new DrawingGroup();
 Image visitor = new Image { IsHitTestVisible = false, Opacity = 0 };
 int leaving;
 // One unit is the seated figure height. Both players share the same ground.
 const double Duration = 5.0;
 BitmapSource[] upright = new BitmapSource[6];
 static readonly double[] heights = { 1.50, 1.57, 1.53, 1.55, 1.60, 1.55 };
 static readonly double[] divide = { 0.526, 0.52, 0.487, 0.52, 0.49, 0.50 };
 static readonly double[] touchHeight = { 1.49, 1.53, 1.50, 1.47, 1.49, 1.51 };
 static readonly double[] hip = { 0.395, 0.37, 0.39, 0.365, 0.32, 0.375 };
 static readonly double[] tipX = { 0.885, 0.88, 0.86, 0.84, 0.82, 0.87 }, tipY = { 0.514, 0.45, 0.495, 0.53, 0.5, 0.51 };
 static readonly double[] shoulderX = { 0.28, 0.29, 0.25, 0.32, 0.34, 0.33 }, shoulderY = { 0.565, 0.57, 0.56, 0.59, 0.595, 0.56 };
 // Exact measured alpha-contour head anchors (world Y and offset relative to character center X)
 static readonly double[] seatedHeadY = { 0.909, 0.904, 0.903, 0.907, 0.906, 0.906 };
 static readonly double[] standHeadY = { 0.418, 0.346, 0.378, 0.364, 0.304, 0.355 };
 static readonly double[] seatedHeadX = { -0.074, -0.097, -0.093, -0.096, 0.103, -0.079 };
 static readonly double[] standHeadX = { -0.087, -0.009, -0.085, -0.020, -0.014, -0.074 };
 static readonly Rect field = new Rect(0, 0, 4.4, 1.94);
 static readonly RectangleGeometry fieldClip = FrozenRect(0, 0, 4.4, 1.94);
 const double ground = 1.9, seat = 2.2;
 Rect relayWorkArea;
 double relayStartAngle, relayStartSwayX, relayStartSwayY;

 BitmapSource Stand(int r) {
  if (upright[r] != null) return upright[r];
  // All 6 standing sprites are now pre-cleaned transparent PNGs — instant load, zero BFS or dashed halo.
  return upright[r] = ReadArt("stand" + r, 560);
 }

 void Relaxed(DrawingContext g, int r, BitmapSource b, Rect all, double gait, double crouch, double lean, double drop, double bounce, double waist) {
  int n = r == 1 ? 0 : r == 3 ? 2 : 4;
  var body = relaxedBodyClip[n / 2];
  double cx = all.X + all.Width * 0.5;
  double split = r == 3 ? 492 : 531;
  for (int j = 0; j < 2; j++) {
   int sign = j * 2 - 1;
   g.PushTransform(new TranslateTransform(sign * crouch * 0.015, -Math.Pow(Math.Max(0, sign * gait), 2) * 0.042));
   g.PushTransform(new RotateTransform(-gait * sign * (r == 3 ? 8 : 12.5), cx + sign * 0.098, waist));
   g.PushTransform(new TranslateTransform(all.X, all.Y));
   g.PushTransform(new ScaleTransform(all.Width / 1086, all.Height / 1448));
   g.PushClip(new RectangleGeometry(new Rect(j == 0 ? 0 : split, 940 + drop * 1448 / all.Height * 0.55, j == 0 ? split : 1086 - split, 560)));
   g.PushClip(body);
   g.DrawImage(b, standRect);
   for (int p = 0; p < 6; p++) g.Pop();
  }
  g.PushTransform(new TranslateTransform(0, drop - bounce));
  g.PushTransform(new RotateTransform(lean + gait * 1.8 + crouch * 4.5, cx, waist));
  g.PushTransform(new TranslateTransform(all.X, all.Y));
  g.PushTransform(new ScaleTransform(all.Width / 1086, all.Height / 1448));
  g.PushClip(standTorsoClip);
  g.PushClip(body);
  g.DrawImage(b, standRect);
  g.Pop(); g.Pop();
  for (int j = 0; j < 2; j++) {
   double swing = (j == 0 ? 1 : -1) * gait * 5.8 + (j == 0 ? 1 : -1) * crouch * 8;
   g.PushTransform(new RotateTransform(swing, j == 0 ? 407 : 700, 576));
   g.PushClip(sleeves[n + j]);
   g.DrawImage(b, standRect);
   g.Pop(); g.Pop();
  }
  for (int p = 0; p < 4; p++) g.Pop();
 }

 static readonly double[] elbowX={.65,.606,.65,.56,.57,.582};
 static readonly double[] elbowY={.46,.401,.45,.44,.446,.434};
 static readonly Geometry[] reachSleeves=Array.ConvertAll(new[]{
  "M808,573 L903,448 1220,461 1220,736 784,716Z",
  "M777,440 L982,432 1216,491 1216,704 757,699 733,568Z",
  "M833,500 L1000,440 1210,516 1210,734 837,724 785,614Z",
  "M709,484 L1155,477 1166,729 726,728 674,599Z",
  "M704,437 L886,440 1195,532 1143,732 699,699 651,559Z",
  "M754,450 L1035,484 1219,560 1219,731 739,681 683,547Z"
 },FrozenGeo);
 readonly Geometry[] reachUpper = new Geometry[6], reachJoint = new Geometry[6];

 void Person(DrawingContext g, int r, double x, double gait, double lean, double relaySec) {
  var b = Stand(r);
  double h = heights[r], w = h * b.PixelWidth / b.PixelHeight;
  var all = new Rect(x - w * .5, ground - h, w, h);
  double waist = ground - h * .32, bounce = .022 * gait * gait;
  if (gait == 0 && lean == 0) {
   double breath = Math.Sin(relaySec * 2.2) * Smooth5((relaySec - 1.82) / .25)
    * (1 - Smooth5((relaySec - 3.32) / .12)) * (1 - Smooth5((relaySec - 3.92) / .22));
   g.PushTransform(new ScaleTransform(1 - .004 * breath, 1 + .006 * breath, x, ground));
   g.DrawImage(b, all);
   g.Pop();
   return;
  }
  if (r == 1 || r == 3 || r == 4) {
   Relaxed(g, r, b, all, gait, 0, lean, 0, bounce, waist);
   return;
  }
  double split = all.Left + w * divide[r];
  for (int j = 0; j < 2; j++) {
   int sign = j * 2 - 1;
   double lift = Math.Pow(Math.Max(0, gait * sign), 2) * .038;
   g.PushTransform(new TranslateTransform(0, -lift));
   g.PushTransform(new RotateTransform(-gait * sign * 11.5, split + sign * .096 * w, waist));
   g.PushClip(new RectangleGeometry(new Rect(j == 0 ? all.Left : split, waist - .04,
    j == 0 ? split - all.Left : all.Right - split, h * .32 + .05)));
   g.DrawImage(b, all);
   g.Pop(); g.Pop(); g.Pop();
  }
  g.PushTransform(new TranslateTransform(0, -bounce));
  g.PushTransform(new RotateTransform(lean + gait * 1.8, x, waist));
  g.PushClip(new RectangleGeometry(new Rect(all.Left, all.Top, w, h * .72)));
  g.DrawImage(b, all);
  g.Pop(); g.Pop(); g.Pop();
 }

 // Pixel coordinates in the 1086 x 1448 source. Keep coats and instruments above the joint.
 readonly BitmapSource[] sideArt = new BitmapSource[6];
 readonly BitmapSource[] sideArtB = new BitmapSource[6];

 void PersonSide(DrawingContext g, int r, double x, double phase, double walkBlend, double lean, double relaySec, double turnScaleX = 1.0) {
  double wb = Smooth5(ClampRange(walkBlend, 0, 1));
  double s = Math.Sin(phase * Math.PI);
  bool useB = (wb > 0.08) && (s < 0);
  double idleBr = Math.Sin(relaySec * 2.2) * Smooth5((relaySec - 1.68) / .34)
   * (1 - Smooth5((relaySec - 3.92) / .22)) * (1 - wb);
  double h = heights[r], w = h * .75;
  var wseq = walkFrames[r];
  if (wseq != null && wseq.Length >= 2 && wb > 0.04) {
   double cyc = ((phase * 0.5) % 1.0 + 1.0) % 1.0;
   int idx = ((int)Math.Floor(cyc * wseq.Length)) % wseq.Length;
   // Align the 540x720 core to ground, leaving the bottom 8px below it.
   double drawW = w * (560.0 / 540.0);
   double drawH = h * (760.0 / 720.0);
   double drawLeft = -drawW * 0.5;
   double drawTop = -h * ((720.0 + 32.0) / 720.0);
   g.PushTransform(new TranslateTransform(x, ground));
   g.PushTransform(new RotateTransform(lean * 0.65));
   g.PushTransform(new ScaleTransform((1.0 - 0.008 * idleBr) * turnScaleX, 1.0 + 0.010 * idleBr));
   g.DrawImage(wseq[idx], new Rect(drawLeft, drawTop, drawW, drawH));
   g.Pop(); g.Pop(); g.Pop();
   return;
  }
  double step = Math.Abs(s);
  double hop = 0.040 * step * wb;
  double swayDeg = 2.4 * s * wb;
  double sx = (1.0 + 0.018 * (1.0 - step) * wb - 0.008 * idleBr) * turnScaleX;
  double sy = 1.0 - 0.018 * (1.0 - step) * wb + 0.010 * idleBr;
  g.PushTransform(new TranslateTransform(x, ground - hop));
  g.PushTransform(new RotateTransform(lean + swayDeg));
  g.PushTransform(new ScaleTransform(sx, sy));
  g.DrawImage(useB ? sideArtB[r] : sideArt[r], new Rect(-w / 2, -h, w, h));
  g.Pop(); g.Pop(); g.Pop();
 }

 void WalkTurn(DrawingContext g, int r, double x, double phase, double walkBlend, double lean, double sec, double sideAmount) {
  if (r == 3 || sideAmount >= 1) {
   PersonSide(g, r, x, phase, walkBlend, lean, sec);
   return;
  }
  double width = .88 + .12 * Smooth5(Math.Abs(2 * sideAmount - 1));
  if (sideAmount >= .5) {
   double weight = Smooth5(2 * sideAmount - 1);
   PersonSide(g, r, x, phase, walkBlend * weight, lean * weight, sec, width);
  } else {
   var b = Stand(r);
   double h = heights[r], w = h * b.PixelWidth / b.PixelHeight * width;
   g.DrawImage(b, new Rect(x - w / 2, ground - h, w, h));
  }
 }

 const double reachStart = .26;
 void Reach(DrawingContext g, int r, double x, double h, double bend, double theta, double pat) {
  double t = Smooth5((bend - reachStart) / (1 - reachStart));
  double settle = 4 * t * (1 - t);
  h += (heights[r] - h) * (1 - t);
  double pivot = ground - (.32 - .02 * t) * h;
  var body = new Rect(x - hip[r] * h, ground - h, h, h);
  for (int j = 0; j < 2; j++) {
   g.PushTransform(new RotateTransform((2 * j - 1) * settle * 3, x, pivot));
   g.PushClip(new RectangleGeometry(new Rect(j == 0 ? body.Left : x, ground - .30 * h - .055,
    j == 0 ? x - body.Left : body.Right - x, .31 * h + .055)));
   g.DrawImage(walk[r], body);
   g.Pop(); g.Pop();
  }
  g.PushTransform(new TranslateTransform(0, .018 * t));
  g.PushTransform(new RotateTransform(theta * 180 / Math.PI * bend - (1 - pat) * 2 * t, x, pivot));
  g.PushTransform(new TranslateTransform(body.Left, body.Top));
  g.PushTransform(new ScaleTransform(h / 1254, h / 1254));
  Layer(g, walk[r], reachUpper[r], Transform.Identity);
  double swing = (1 - Smooth5(ClampRange((bend - .24) / .72, 0, 1))) * 58 - (1 - pat) * 4.5 * bend;
  Layer(g, walk[r], reachJoint[r], Transform.Identity);
  Layer(g, walk[r], reachSleeves[r], new RotateTransform(swing, elbowX[r] * 1254, elbowY[r] * 1254));
  g.Pop(); g.Pop(); g.Pop(); g.Pop();
 }
 void Seated(DrawingContext g, int r, double amount, double angleDeg) {
  g.PushTransform(new RotateTransform(angleDeg + amount * 14, seat, ground - 0.18));
  g.DrawImage(full[r], new Rect(seat - 0.5, ground - 1, 1, 1));
  g.Pop();
 }

 // Ease in over a short part of a stride, keep the planted foot moving smoothly.
 static double Travel(double p) {
  if (p <= 0) return 0;
  if (p >= 1) return 1;
  const double a = 0.20;
  if (p < a) return p * p / (2 * a * (1 - a));
  if (p > 1 - a) return 1 - (1 - p) * (1 - p) / (2 * a * (1 - a));
  return (p - 0.5 * a) / (1 - a);
 }

 // C2-continuous quintic smootherstep (zero velocity AND zero acceleration at both ends)
 static double Smooth5(double t) {
  t = Math.Max(0, Math.Min(1, t));
  return t * t * t * (t * (t * 6 - 15) + 10);
 }

 // Taper walking swing smoothly to 0 at both ends of a stride segment
 static double WalkBlend(double p) {
  if (p <= 0 || p >= 1) return 0;
  return Math.Min(1, Math.Min(p, 1 - p) / .16);
 }

 readonly BitmapSource[] look = new BitmapSource[6];
 readonly BitmapSource[][] vidFrames = new BitmapSource[6][];
 readonly BitmapSource[][] walkFrames = new BitmapSource[6][];
 bool posesInitialized;
 static readonly double[] lookShift = { -.004, .004, -.008, .013, -.015, -.012 };

 sealed class SeasonalArt {
  public readonly BitmapSource[] full=new BitmapSource[6], sit=new BitmapSource[6], alt=new BitmapSource[6];
  public SeasonalArt(string suffix) {
   for(int i=0;i<6;i++) {
    full[i]=ReadArt("pet"+suffix+i,560);
    sit[i]=ReadArt("sitbar"+suffix+i,i==2 ? 560 : 768);
    alt[i]=ReadArt("sitbaralt"+suffix+i,560);
   }
  }
 }
 readonly SeasonalArt[] seasonal = new SeasonalArt[(int)AccessoryMode.Animal + 1];
 SeasonalArt EnsureAccessoryArt(AccessoryMode mode) {
  int key=(int)mode;
  if(seasonal[key]!=null) return seasonal[key];
  string suffix;
  switch(mode) {
   case AccessoryMode.Xmas: suffix="xmas"; break;
   case AccessoryMode.Cny: suffix="cny"; break;
   case AccessoryMode.Party: suffix="party"; break;
   case AccessoryMode.BirthdayStar: suffix="bstar"; break;
   case AccessoryMode.Animal: suffix="animal"; break;
   default: return null;
  }
  return seasonal[key]=new SeasonalArt(suffix);
 }
 void SetAccessory(AccessoryMode mode,int birthdayRole) {
  currentAccessory=mode;
  currentBirthdayRole=birthdayRole;
  for(int i=0;i<seasonal.Length;i++) {
   if(seasonal[i]==null || i==(int)mode) continue;
   if(mode==AccessoryMode.Party && birthdayRole>=0 && i==(int)AccessoryMode.BirthdayStar) continue;
   // Singer layers are keyed by the source sprite and would keep it alive.
   foreach(var sprite in seasonal[i].sit) singerLayers.Remove(sprite);
   foreach(var sprite in seasonal[i].alt) singerLayers.Remove(sprite);
   seasonal[i]=null;
  }
 }
 BitmapSource[] sitBarAlt = new BitmapSource[6];
 static readonly bool[] defaultFacesRight = { true, false, true, true, true, true };
 static bool UseAltSit(int roleId, bool wantFaceRight) { return wantFaceRight != defaultFacesRight[roleId]; }
 BitmapSource[] sitBar = new BitmapSource[6];
 BitmapSource[] peekTopArt = new BitmapSource[6];
 BitmapSource[] peekLeftArt = new BitmapSource[6];
 BitmapSource[] peekRightArt = new BitmapSource[6];
 void InitPoses() {
  if (posesInitialized) return;
  posesInitialized = true;
  umbrella=ReadArt("prop_umbrella",384);
  earmuffs=ReadArt("prop_earmuffs",384);
  popsicle=ReadArt("prop_popsicle",384);
  coffee=ReadArt("prop_coffee",384);
  lamp=ReadArt("prop_lamp",384);
  accXmas = ReadArt("acc_xmas",384);
  accCny = ReadArt("acc_cny",256);
  accParty = ReadArt("acc_party",256);
  accBStar = ReadArt("acc_bstar",384);
  var today = DateTime.Now;
  SetAccessory(ResolveAccessory(accessoryMode,today),BirthdayRoleOn(today));
  var asm = Assembly.GetExecutingAssembly();
  var allRes = asm.GetManifestResourceNames();
  for (int i = 0; i < 6; i++) {
   liftArt[i] = ReadArt("lift" + i, 560);
   sitBarAlt[i] = ReadArt("sitbaralt" + i, 560);
   sitBar[i] = ReadArt("sitbar" + i, i == 2 ? 560 : 768);
   sleepArt[i] = ReadArt("sleep" + i, 560);
   peekTopArt[i] = ReadArt("peektop" + i, 560);
   peekLeftArt[i] = ReadArt("peekleft" + i, 480);
   peekRightArt[i] = ReadArt("peekright" + i, 480);
   Stand(i);
   sideArt[i] = ReadArt("side" + i, 560);
   sideArtB[i] = ReadArt("sideb" + i, 560);
   walk[i] = ReadArt("walk" + i, 640);
   look[i] = ReadArt("look" + i, 560);
   string prefix = "vid" + i + "_";
   var names = new System.Collections.Generic.List<string>();
   for (int k = 0; k < allRes.Length; k++) {
    if (allRes[k].StartsWith(prefix, StringComparison.Ordinal)) names.Add(allRes[k]);
   }
   names.Sort(StringComparer.Ordinal);
   if (names.Count >= 2) {
    vidFrames[i] = new BitmapSource[names.Count];
    for (int k = 0; k < names.Count; k++) vidFrames[i][k] = ReadArt(names[k], 512);
   }
   prefix = "wvid" + i + "_";
   names.Clear();
   for (int k = 0; k < allRes.Length; k++) {
    if (allRes[k].StartsWith(prefix, StringComparison.Ordinal)) names.Add(allRes[k]);
   }
   names.Sort(StringComparer.Ordinal);
   if (names.Count >= 2) {
    walkFrames[i] = new BitmapSource[names.Count];
    for (int k = 0; k < names.Count; k++) walkFrames[i][k] = ReadArt(names[k], 560);
   }
  }
 }

 // Intact whole-image ergonomic look-back (ZERO neck cut, ZERO mirror flip!)
 Matrix AnswerPose(int r, double sec, out bool useLook) {
  double startle = Math.Sin(Math.PI * Smooth5((sec - 1.08) / 0.18));
  double turnIn = Smooth5((sec - 1.20) / 0.26);
  double turnOut = Smooth5((sec - 1.94) / 0.28);
  double turned = turnIn * (1.0 - turnOut);
  double nod = Math.Sin(Math.PI * Smooth5((sec - 1.54) / 0.34));
  useLook = sec >= 1.34 && sec < 2.08;
  double dy = -0.012 * startle + 0.010 * nod;
  double rot = 2.0 * startle - 2.6 * turned - 3.6 * nod;
  double sx = 1.0 - 0.03 * Math.Max(
   Math.Sin(Math.PI * ClampRange((sec - 1.25) / 0.18, 0, 1)),
   Math.Sin(Math.PI * ClampRange((sec - 1.99) / 0.18, 0, 1))
  );
  var pose = Matrix.Identity;
  pose.Scale(sx, 1);
  pose.RotateAt(rot, 0, -.22);
  pose.Translate(seat + (useLook ? lookShift[r] : 0), ground + dy);
  return pose;
 }

 void Answer(DrawingContext g, int r, double sec) {
  bool useLook;
  g.PushTransform(new MatrixTransform(AnswerPose(r, sec, out useLook)));
  g.DrawImage(useLook ? look[r] : full[r], new Rect(-.5, -1, 1, 1));
  g.Pop();
 }

 void CheckWalkPat() {
  double[] times = { .56, .76, .98, 1.12, 1.28, 1.44, 1.59, 1.82 };
  int oldId = id, oldLeaving = leaving;
  var page = new DrawingVisual();
  using (var d = page.RenderOpen()) {
   d.DrawRectangle(Ink("#232B3D"), null, new Rect(0, 0, 1920, 840));
   for (int row = 0; row < 2; row++) {
    d.PushTransform(new TranslateTransform(0, row * 280));
    d.PushTransform(new ScaleTransform(140, 140));
    for (int r = 0; r < 6; r++) PersonSide(d, r, (160 + 320 * r) / 140.0, row + .1, 1, 0, -1);
    d.Pop(); d.Pop();
   }
   try {
    id = 1; leaving = 0;
    for (int i = 0; i < times.Length; i++) {
     Change(times[i] / Duration);
     var shot = new DrawingVisual();
     using (var c = shot.RenderOpen()) {
      c.PushTransform(new TranslateTransform(i == 0 ? 40 : -60, 13));
      c.PushTransform(new ScaleTransform(111, 111));
      c.DrawDrawing(stageGroup);
      c.Pop(); c.Pop();
     }
     var snap = new RenderTargetBitmap(240, 260, 96, 96, PixelFormats.Pbgra32);
     snap.Render(shot);
     d.DrawImage(snap, new Rect(i * 240, 560, 240, 260));
    }
   } finally { id = oldId; leaving = oldLeaving; }
  }
  var bmp = new RenderTargetBitmap(1920, 840, 96, 96, PixelFormats.Pbgra32);
  bmp.Render(page);
  var png = new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp));
  using (var f = File.Create("walk_pat_check.png")) png.Save(f);
 }
 void CheckLook() {
  CheckWalkPat();
  double[] times = { 1.02, 1.14, 1.28, 1.38, 1.52, 1.70, 1.86, 1.98, 2.08, 2.18, 2.34, 2.52 };
  var page = new DrawingVisual();
  using (var d = page.RenderOpen()) {
   d.DrawRectangle(Ink("#232B3D"), null, new Rect(0, 0, 1200, 1240));
   for (int r = 0; r < 6; r++) {
    int x = (r % 3) * 400, y = (r / 3) * 200;
    d.DrawImage(full[r], new Rect(x, y, 196, 196));
    d.DrawImage(look[r], new Rect(x + 200, y, 196, 196));
    d.DrawLine(FrozenPen("#648295", 1), new Point(x, y + 196), new Point(x + 397, y + 196));
   }
   for (int n = 0; n < 12; n++) {
    Change(times[n] / Duration); root.UpdateLayout();
    var snap = new RenderTargetBitmap(792, 360, 96, 96, PixelFormats.Pbgra32); snap.Render(root);
    d.DrawImage(new CroppedBitmap(snap, new Int32Rect(80, 0, 410, 355)), new Rect(n % 4 * 300, 400 + n / 4 * 280, 300, 260));
   }
  }
  var bmp = new RenderTargetBitmap(1200, 1240, 96, 96, PixelFormats.Pbgra32); bmp.Render(page);
  var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
  using (var f = File.Create("lookback_check.png")) png.Save(f);
 }

 // Primary: Play true continuous video-extracted transparent frames (forward for Stand-Up, reverse for Sit-Down!)
 // Fallback (before user adds videos): Clean intact whole-body chibi hop/settle with ZERO layering cracks or rubber legs!
 // Alpha >= 128 after WPF decode. Scale about the ground anchor, then translate.
 static readonly double[] vidScale0 = { 1.0057936508, 1.0129942014, 1.0092699580, 1.0113648433, 1.0150292087, 1.0057195572 };
 static readonly double[] vidShiftX0 = { 0.0034986772, -0.0458322351, -0.0268283876, -0.0581286511, 0.0124369357, -0.0116796257 };
 static readonly double[] vidShiftY0 = { 0.0037896825, 0.0110108065, 0.0091846113, 0.0038502390, 0.0056757833, 0.0055745915 };
 static readonly double[] vidScale1 = { 1.0190571376, 1.0421274247, 1.0363666920, 1.0325076929, 1.0422976769, 1.0283184282 };
 static readonly double[] vidShiftX1 = { -0.0501566710, -0.0315374152, -0.0346924893, 0.0112305861, 0.0122836949, -0.0793487407 };
 static readonly double[] vidShiftY1 = { -0.0050090829, -0.0012998738, -0.0010407747, -0.0053990742, -0.0015393101, -0.0012891137 };

 void StandOrSit(DrawingContext g, int r, double posX, double p, bool sitting, double nod, double exitP, double exitDist, double walkLean, double startFade = 0) {
  if (exitDist >= 1) return;
  double q = ClampRange(sitting ? 1.0 - p : p, 0, 1);
  if (!sitting && exitP > 0) {
   WalkTurn(g, r, posX + 3.65 * exitDist, exitP * 5.0, WalkBlend(exitP), walkLean, -1, exitP / .10);
   return;
  }

  var seq = vidFrames[r];
  if (seq != null && seq.Length >= 2) {
   int idx = Math.Max(0, Math.Min(seq.Length - 1, (int)Math.Round(q * (seq.Length - 1))));
   double t = Smooth5(q);
   double scale = vidScale0[r] + (vidScale1[r] - vidScale0[r]) * t;
   double dx = vidShiftX0[r] + (vidShiftX1[r] - vidShiftX0[r]) * t;
   double dy = vidShiftY0[r] + (vidShiftY1[r] - vidShiftY0[r]) * t;
   double drawSize = (512.0 / 276.0) * scale;
   double ox = posX + dx - drawSize * 0.5;
   double oy = ground + dy - drawSize * (496.0 / 512.0);
   g.DrawImage(seq[idx], new Rect(ox, oy, drawSize, drawSize));
   return;
  }

  // Clean intact whole-body fallback until video frames are imported into 过渡视频帧/{r}/
  double arc = Math.Sin(Math.PI * q);
  if (q < 0.46) {
   double u = Smooth5(q / 0.46);
   double sq = Math.Sin(Math.PI * Math.Min(1.0, q / 0.24));
   double hopY = 0.08 * Math.Max(0, u - 0.35) / 0.65;
   double sx = 1.0 + 0.055 * sq - 0.04 * u;
   double sy = 1.0 - 0.055 * sq + 0.06 * u;
   g.PushTransform(new TranslateTransform(posX, ground - hopY));
   g.PushTransform(new RotateTransform(nod * (1.0 - u) + 5.0 * u, 0, -0.25));
   g.PushTransform(new ScaleTransform(sx, sy, 0, 0));
   g.DrawImage(full[r], new Rect(-0.5, -1.0, 1.0, 1.0));
   g.Pop(); g.Pop(); g.Pop();
  } else {
   double u = Smooth5((q - 0.46) / 0.54);
   var b = Stand(r);
   double h = heights[r], w = h * b.PixelWidth / b.PixelHeight;
   double land = Math.Sin(Math.PI * ClampRange((u - 0.45) / 0.55, 0, 1));
   double hopY = 0.09 * (1.0 - u) * arc;
   double sx = 0.94 + 0.06 * u + 0.035 * land;
   double sy = 0.96 + 0.04 * u - 0.035 * land;
   g.PushTransform(new TranslateTransform(posX, ground - hopY));
   g.PushTransform(new RotateTransform(4.0 * (1.0 - u), 0, -h * 0.35));
   g.PushTransform(new ScaleTransform(sx, sy, 0, 0));
   g.DrawImage(b, new Rect(-w * 0.5, -h, w, h));
   g.Pop(); g.Pop(); g.Pop();
  }
 }
 void CheckPoses(){
  var sheet=new DrawingVisual();
  using(var d=sheet.RenderOpen()){
   d.DrawRectangle(Ink("#232B3D"),null,new Rect(0,0,1440,1920));
   for(int j=0;j<12;j++)for(int i=0;i<12;i++){
    var v=new DrawingVisual();
    using(var g=v.RenderOpen()){
     g.PushTransform(new TranslateTransform(60-seat*90,156-ground*90));
     g.PushTransform(new ScaleTransform(90,90));
     StandOrSit(g,j/2,seat,i/11.0,j%2==1,0,0,0,0);
     g.Pop();g.Pop();
    }
    var framePic=new RenderTargetBitmap(120,160,96,96,PixelFormats.Pbgra32);
    framePic.Render(v);
    d.DrawImage(framePic,new Rect(i*120,j*160,120,160));
   }
  }
  var pic=new RenderTargetBitmap(1440,1920,96,96,PixelFormats.Pbgra32);pic.Render(sheet);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
  using(var file=File.Create("stand_sit_check.png"))enc.Save(file);
 }
 void Change(double t) {
  double sec = t * Duration;
  double pan = 0;
  if (IsVisible) {
   double cx = Left + Width / 2;
   var work = relayWorkArea.IsEmpty ? SystemParameters.WorkArea : relayWorkArea;
   if (work.Contains(new Point(cx, Top + side * 1.85))) {
    double room = (work.Right - cx) / side;
    pan = -Math.Min(0.87, Math.Max(0, 1.5 - room)) * Smooth5((sec - 2.60) / 0.80) * (1 - Smooth5((sec - 3.95) / 0.90));
    pan += Math.Min(1.15, Math.Max(0, 1.65 - (cx - work.Left) / side)) * Smooth5(sec / 0.80) * (1 - Smooth5((sec - 3.90) / 0.95));
   }
  }
  // Flowing 5.0s choreography — 100% component-based layered puppet for ALL 6 band members!
  double enterP = ClampRange(sec / 0.88, 0, 1);
  double enter = Travel(enterP);
  double bend = Smooth5((sec - 0.78) / 0.34) * (1 - Smooth5((sec - 1.44) / 0.38));
  double tap = (sec - .96) / .64;
  double pat = tap > 0 && tap < 1 ? Math.Pow(Math.Sin(tap * 2 * Math.PI), 2) : 0;
  double riseP = ClampRange((sec - 2.22) / 0.82, 0, 1);
  double exitP = ClampRange((sec - 3.04) / 1.16, 0, 1);
  double exit = Travel(exitP);
  double advP = ClampRange((sec - 3.44) / 0.70, 0, 1);
  double advance = Travel(advP);
  double sitP = ClampRange((sec - 4.14) / 0.86, 0, 1);

  double idleFade = 1.0 - Smooth5(sec / 0.28);
  double startOffX = relayStartSwayX * idleFade;
  double startOffY = relayStartSwayY * idleFade;
  double startAng = relayStartAngle * idleFade;

  double baseTarget = seat - 0.5 + shoulderX[leaving] - 0.034;
  double h = touchHeight[id], dx = (tipX[id] - hip[id]) * h, dy = (tipY[id] - .70) * h;
  double baseShoulder = shoulderY[leaving] - 1;
  double target = baseTarget, baseTheta = Math.Asin((baseShoulder + .30 * h - .018) / Math.Sqrt(dx * dx + dy * dy)) - Math.Atan2(dy, dx);
  double wait = baseTarget - (dx * Math.Cos(baseTheta) - dy * Math.Sin(baseTheta));
  double theta = baseTheta;
  double x = wait - (wait + 0.7) * (1 - enter) + (seat - wait) * advance;

  var group = stageGroup;
  using (var g = group.Open()) {
   g.DrawRectangle(Brushes.Transparent, null, field);
   g.PushClip(fieldClip);
   g.PushTransform(new TranslateTransform(pan, 0));
   double leavingNod = startAng;
   g.PushTransform(new TranslateTransform(startOffX, startOffY));
   if (sec >= 1.08 && sec < 2.22) Answer(g, leaving, sec);
   else StandOrSit(g, leaving, seat, riseP, false, leavingNod, exitP, exit, 3.6 * Math.Sin(exitP * Math.PI), idleFade);
   g.Pop();

   if (sec >= 4.14) {
    StandOrSit(g, id, seat, sitP, true, 0, 0, 0, 0);
   } else if (bend > reachStart) {
    Reach(g, id, x, h, bend, theta, pat);
   } else {
    WalkTurn(g, id, x, enterP * 4.0 + advP * 2.0, WalkBlend(enterP) + WalkBlend(advP), theta * 180 / Math.PI * bend, sec, (4.14 - sec) / .14);
   }
   g.Pop(); g.Pop();
  }
  visitor.Width = side * field.Width;
  visitor.Height = side * field.Height;
  Canvas.SetLeft(visitor, side * (0.74 - seat));
  Canvas.SetTop(visitor, side * (1.25 - ground));
  visitor.Opacity = 1;
  if (visitor.Visibility != Visibility.Visible) visitor.Visibility = Visibility.Visible;
  art.Opacity = 0;
  relay.FontSize = side * 0.11;
  relay.Opacity = pat;
  Canvas.SetLeft(relay, side * (target - seat + 0.64 + pan));
  Canvas.SetTop(relay, side * 0.50);
 }

 void CheckAccordion() {
  var sheet = new DrawingVisual();
  double[] pulls = { -0.82, 0, 1.0 };
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#263042"), null, new Rect(0, 0, 960, 640));
   for (int i = 0; i < pulls.Length; i++) {
    for (int row = 0; row < 2; row++) {
     Rect crop = row == 0 ? new Rect(120, 620, 1020, 460) : new Rect(180, 460, 720, 360);
     double scale = 320.0 / crop.Width;
     g.PushTransform(new TranslateTransform(i * 320, row * 320 + (320 - crop.Height * scale) / 2));
     g.PushTransform(new ScaleTransform(scale, scale));
     g.PushTransform(new TranslateTransform(-crop.X, -crop.Y));
     g.PushClip(new RectangleGeometry(crop));
     if (row == 1) ReedsSitBar(g, pulls[i], sitBar[2]); else Reeds(g, pulls[i]);
     g.Pop(); g.Pop(); g.Pop(); g.Pop();
    }
   }
  }
  var bmp = new RenderTargetBitmap(1920, 1280, 192, 192, PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var encoder = new PngBitmapEncoder();
  encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(new TransformedBitmap(bmp, new ScaleTransform(.5, .5)), PixelFormats.Bgr24, null, 0)));
  using (var f = File.Create("accordion_check.png")) encoder.Save(f);
 }

 void Inspect() {
  InitStageResources();
  var sheet = new DrawingVisual();
  using (var g = sheet.RenderOpen()) {
   g.DrawRectangle(Ink("#364256"), null, new Rect(0, 0, 1200, 540));
   // Top row: Guitarist strum left/right, Accordion expanded, Yellow jacket lowered
   // Bottom row: Pink suit lowered, Lace shirt lowered, Black trench lowered, Yellow jacket rest
   int[] ids = { 0, 0, 2, 1, 3, 4, 5, 1 };
   for (int i = 0; i < 8; i++) {
    int col = i % 4, row = i / 4;
    LoadPet(ids[i]);
    double u = (i < 2) ? 410 : (i == 2 ? 640 : mx[id]);
    double v = (i < 2) ? 847 : (i == 2 ? 860 : my[id] + 100);
    g.PushClip(new RectangleGeometry(new Rect(col * 300, row * 270, 300, 270)));
    g.PushTransform(new TranslateTransform(col * 300 + 150 - u, row * 270 + 135 - v));
    if (i < 2) {
     g.DrawImage(full[0], box);
     goalAngle = i == 0 ? -13 : 14;
     fromAngle = 0;
     Instrument(g, 0.14, goalAngle);
    } else if (i == 2) {
     Reeds(g, 1.0);
    } else if (i == 7) {
     Singer(g, id, 0.0, 0.0);
    } else {
     Singer(g, id, 1.0, 0.92);
    }
    g.Pop(); g.Pop();
   }
  }
  var bmp = new RenderTargetBitmap(1200, 540, 96, 96, PixelFormats.Pbgra32);
  bmp.Render(sheet);
  var e = new PngBitmapEncoder();
  e.Frames.Add(BitmapFrame.Create(bmp));
  using (var f = File.Create("motion.png")) e.Save(f);
 }

 void Movie() {
  Expand(true);
  var html = new System.Text.StringBuilder(@"<!doctype html><meta charset=utf-8><title>小小乐队 · 拍肩接力</title><style>body{background:#191827;color:#fff8eb;text-align:center;font:16px 'Microsoft YaHei';margin:5vh auto}img{display:block;margin:auto;width:min(92vw,792px)}button{background:#f8d991;color:#322434;padding:11px 20px;border:0;border-radius:20px;font:inherit;margin:5px;cursor:pointer}input{display:block;width:min(80vw,440px);margin:20px auto;accent-color:#f8d991}small{color:#d1bcdf}</style><small>小 小 乐 队　 /　动作预览</small><h2 id=title></h2><img id=shot><input type=range id=seek min=0><button id=play>暂停</button><button id=slow>慢放</button><button id=next>下一组</button><script>const frames=[");
  var snap = new RenderTargetBitmap(792, 360, 96, 96, PixelFormats.Pbgra32);
  var bitmap = new RenderTargetBitmap(792, 360, 96, 96, PixelFormats.Pbgra32);
  for (int step = 0; step < 6; step++) {
   int i = order[step], next = order[(step + 1) % 6];
   LoadPet(i);
   phrase = strumAt = -8;
   singEnv = 0; bellowsPos = bellowsTarget = 0; bellowsAt = -5; bellowsDir = 1;
   goalAngle = angle = 0;
   Perform(0, 0);
   art.Opacity = 1;
   turn.Angle = 0; sway.X = sway.Y = 0; breath.ScaleX = breath.ScaleY = 1;
   for (int k = 0; k < 360; k++) {
    if (k < 60) {
     double kt = k * 1.0/60;
     if (k == 0 || k == 30) { phrase = kt; Strum(kt); }
     singEnv = (i != 0 && i != 2) ? Ease(kt / 0.2) : 0;
     bellowsPos = i == 2 ? Math.Sin(2 * Math.PI * k / 60.0) : 0;
     Perform(kt, 1.0/60);
    } else {
     if (k == 60) {
      leaving = id;
      relayStartAngle = relayStartSwayX = relayStartSwayY = 0;
      LoadPet(next);
      phrase = strumAt = -9;
      singEnv = 0; bellowsPos = bellowsTarget = 0; bellowsAt = -5; bellowsDir = 1;
      angle = goalAngle = 0;
      Perform(0, 0);
      relay.Visibility = Visibility.Visible;
     }
     Change((k - 60) / 299.0);
    }
    root.Measure(new Size(Width, Height));
    root.Arrange(new Rect(0, 0, Width, Height));
    root.UpdateLayout();
    bitmap.Clear();
    bitmap.Render(root);
    var enc = new JpegBitmapEncoder { QualityLevel = 88 };
    var stage = new DrawingVisual();
    using (var d = stage.RenderOpen()) {
     d.DrawRectangle(Ink("#191827"), null, new Rect(0, 0, 792, 360));
     d.DrawImage(bitmap, new Rect(0, 0, 792, 360));
    }
    snap.Clear();
    snap.Render(stage);
    enc.Frames.Add(BitmapFrame.Create(snap));
    using (var m = new MemoryStream()) { enc.Save(m); html.Append("'" + Convert.ToBase64String(m.ToArray()) + "',"); }
   }
   visitor.Opacity = 0;
   relay.Visibility = Visibility.Hidden;
  }
  html.Append(@"];let i=0,on=true,delay=1000/60;const roles=['生','醒','糊','远','亮','虎'];seek.max=frames.length-1;function paint(){shot.src='data:image/jpeg;base64,'+frames[i];seek.value=i;let j=Math.floor(i/360);document.querySelector('h2').textContent=roles[j]+'　→　'+roles[(j+1)%6]}let due=0;function loop(t){if(on&&t>=due-1){paint();i=(i+1)%frames.length;due=Math.max(t-5,due)+delay}if(!on)due=t;requestAnimationFrame(loop)}play.onclick=()=>{on=!on;play.textContent=on?'暂停':'继续'};slow.onclick=()=>{delay=delay<20?50:1000/60;slow.textContent=delay<20?'慢放':'原速'};next.onclick=()=>{i=(Math.floor(i/360)+1)*360%frames.length;paint()};seek.oninput=()=>{i=+seek.value;on=false;play.textContent='继续';paint()};requestAnimationFrame(loop)</script>");
  File.WriteAllText("动作预览.html", html.ToString());
 }
}















partial class Band {
 BitmapSource accXmas, accCny, accParty, accBStar;
 static readonly int[,] hatPlacement = {
  {508,128,415,-6},{522,126,425,5},{520,126,410,-4},{585,134,420,-4},{580,126,415,5},{548,122,405,-5}
 };
 static readonly bool[] freeFacesRight = { true, true, true, true, false, true };
 static readonly bool[] sleepFacesRight = { true, false, true, true, true, true };
 static readonly int[,] xmasSit = {
  {410,146,570,-16},{522,142,570,11},{456,145,555,-15},{486,148,585,-14},{482,146,575,-15},{452,142,565,-16}
 };
 static readonly int[,] xmasSitAlt = {
  {502,142,555,15},{498,146,565,-13},{560,145,535,15},{546,146,580,14},{540,144,565,14},{564,142,555,16}
 };
 static readonly int[,] xmasFree = {
  {420,178,795,-17},{419,154,815,-14},{416,173,800,-16},{397,183,835,-15},{841,176,835,11},{442,170,825,-18}
 };
 static readonly int[,] xmasSleep = {
  {410,146,570,-16},{514,142,550,10},{470,142,535,-15},{472,144,560,-14},{480,142,550,-15},{444,140,540,-16}
 };
 static readonly int[,] scarfSit = {
  {448,539,265,-5},{488,531,246,4},{501,529,230,-4},{513,557,215,-3},{535,541,252,-4},{470,513,209,-3}
 };
 static readonly int[,] scarfSitAlt = {
  {432,548,254,4},{541,534,248,-4},{494,528,230,4},{511,557,215,3},{485,540,252,4},{551,513,209,3}
 };
 static readonly int[,] scarfFree = {
  {565,701,350,-5},{597,679,338,-5},{584,688,334,-5},{593,727,350,-5},{689,689,356,4},{607,705,346,-6}
 };
 static readonly int[,] scarfSleep = {
  {450,541,264,-3},{506,578,252,-7},{511,530,229,-3},{536,574,250,-2},{524,545,252,3},{492,543,246,-6}
 };
 static readonly int[,] bstarSleep = {
  {507,107,578,-5},{395,113,552,-4},{580,108,548,0},{591,112,572,3},{609,130,549,12},{554,110,533,-7}
 };
 static readonly int[,] partySleep = {
  {386,84,292,-27},{496,97,288,0},{461,85,275,-26},{455,87,293,-24},{495,87,280,-7},{446,91,275,-32}
 };
 static readonly int[] altCorrection = {-102,48,10,-20,1,14};
 static readonly int[] freeCenter = {605,512,600,630,620,625};
 void DrawAccessory(DrawingContext g,int r,bool alt,bool sit,bool asleep) {
  BitmapSource image;
  int[,] table;
  switch (AccessoryForRole(r)) {
   case AccessoryMode.Xmas:
    image = accXmas;
    table = asleep ? xmasSleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit;
    break;
   case AccessoryMode.Cny:
    image = accCny;
    table = asleep ? scarfSleep : !sit ? scarfFree : alt ? scarfSitAlt : scarfSit;
    break;
   case AccessoryMode.BirthdayStar:
    if (!asleep && !IsAltForm(r)) return;
    image = accBStar;
    table = asleep ? bstarSleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit;
    break;
   case AccessoryMode.Party:
    if (!asleep && !IsAltForm(r)) return;
    image = accParty;
    table = asleep ? partySleep : !sit ? xmasFree : alt ? xmasSitAlt : xmasSit;
    break;
   default: return;
  }
  if (image == null) return;
  bool facesRight = asleep ? sleepFacesRight[r] : !sit ? freeFacesRight[r] : (alt ? !defaultFacesRight[r] : defaultFacesRight[r]);
  double size=table[r,2], x=table[r,0], y=table[r,1], tilt=table[r,3];
  if(!asleep && (image==accParty || image==accBStar)) {
   // Party hats are narrow. Center the broader crown over the hairline.
   if(image==accParty) size*=.51;
   else {
    x=sit ? (alt ? 1024-bstarSleep[r,0]+altCorrection[r] : bstarSleep[r,0]) : freeCenter[r];
    tilt*=.4;
   }
   y*=.74;
  }
  g.PushTransform(new TranslateTransform(x,y));
  g.PushTransform(new RotateTransform(tilt));
  if (!facesRight) g.PushTransform(new ScaleTransform(-1,1));
  g.DrawImage(image,new Rect(-size/2,-size/2,size,size));
  if (!facesRight) g.Pop();
  g.Pop();
  g.Pop();
 }

 static Pen FacePen(string color,double width) {
  var p = new Pen(Ink(color),width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round };
  p.Freeze();
  return p;
 }
 static readonly Pen smilePen = FacePen("#553333",7), blushPen = FacePen("#EB6D89",5), angerPen = FacePen("#DD413A",8);
 static readonly Geometry smileArc = FrozenGeo("M-17,5 Q0,-17 17,5");
 static readonly Geometry vein = FrozenGeo("M-26,-6 Q-6,-5 -6,-25 M6,-25 Q5,-6 26,-6 M26,6 Q6,5 6,25 M-6,25 Q-5,6 -26,6");
 static readonly Pen fiveSparkPen = FrozenPen("#FFD700", 17);
 static readonly Geometry shyHeart = FrozenGeo("M0,26 C-9,17 -34,2 -30,-15 C-27,-30 -9,-30 0,-16 C9,-30 27,-30 30,-15 C34,2 9,17 0,26 Z");
 static readonly Geometry glint = FrozenGeo("M0,-38 Q5,-5 30,0 Q5,5 0,38 Q-5,5 -30,0 Q-5,-5 0,-38 Z");
 static readonly Geometry alert = FrozenGeo("M-13,-50 Q0,-60 13,-50 L6,12 L-6,12 Z M-10,35 A10,10 0 1 0 10,35 A10,10 0 1 0 -10,35 Z");
 static readonly Pen goldEdge = FacePen("#FFDC76",5);
 void DrawExpression(DrawingContext g,int role,EyeOverlay[] eyes,Emote mood,bool alt,bool free) {
  if (mood == Emote.None) return;
  double center = free ? freeCenter[role] : alt ? 1024 - hatPlacement[role,0] + altCorrection[role] : hatPlacement[role,0];
  bool animal = AccessoryForRole(role)==AccessoryMode.Animal;
  for (int i=0;!animal && i<2;i++) {
   double sign = i==0 ? -1 : 1;
   EyeOverlay e = eyes.Length==0 ? new EyeOverlay(center + sign*59,free ? 415 : 360,0,0,"#FFDDCE") : eyes[i];
   double x=e.Cx+sign*26, y=e.Cy+38;
   if (mood==Emote.Happy) {
    if (eyes.Length!=0) {
     g.DrawEllipse(Ink(e.SkinHex),null,new Point(e.Cx,e.Cy),e.Rx+3,e.Ry+3);
     g.PushTransform(new TranslateTransform(e.Cx,e.Cy));
     g.DrawGeometry(null,smilePen,smileArc);
     g.Pop();
    }
    g.DrawEllipse(Ink("#99FF8396"),null,new Point(x,y),29,14);
   } else if (mood==Emote.Shy) {
    g.DrawEllipse(Ink("#66FF95A0"),null,new Point(x,y),32,15);
    for(int j=-1;j<=1;j++) g.DrawLine(blushPen,new Point(x+13*j-5,y+9),new Point(x+13*j+5,y-9));
   } else if (mood==Emote.Pout) {
    g.DrawLine(smilePen,new Point(e.Cx-sign*13,e.Cy-30),new Point(e.Cx+sign*18,e.Cy-44));
   }
  }
  if (mood==Emote.Shy && !animal) return;
  g.PushTransform(new TranslateTransform(center+(alt ? -1 : 1)*(free ? 345 : 272),free ? 275 : 238));
  if (mood==Emote.Shy) g.DrawGeometry(Ink("#FF7398"),null,shyHeart);
  if (mood==Emote.Happy) g.DrawGeometry(Ink("#FFBF26"),goldEdge,glint);
  if (mood==Emote.Pout) g.DrawGeometry(null,angerPen,vein);
  if (mood==Emote.Surprised) g.DrawGeometry(Ink("#EF4742"),goldEdge,alert);
  g.Pop();
 }

 // Draw in the original coordinate system even when a hat extends above the bitmap.
 sealed class PetImage : Image {
  readonly Band band;
  public PetImage(Band owner) { band=owner; }
  protected override Size ArrangeOverride(Size size) {
   if (Source==band.frame && !band.wide) return size;
   return base.ArrangeOverride(size);
  }
  protected override void OnRender(DrawingContext g) {
   int r=band.id;
   if (band.walking) { g.DrawDrawing(band.walkDrawing); return; }
   if (Source==band.frame && !band.relaying && !band.wide) {
    g.PushTransform(new ScaleTransform(Width/N,Width/N));
    g.DrawDrawing(band.live);
    g.Pop();
    return;
   }
   if (Source==band.sleepArt[r]) {
    g.PushTransform(new ScaleTransform(Width/1024,Height/1280));
    band.DrawLivingBackdrop(g,r,false,true,true);
    g.Pop();
   }
   base.OnRender(g);
   if (Source==null) return;
   g.PushTransform(new ScaleTransform(Width/1024,Height/1280));
   if (Source==band.sleepArt[r]) { band.DrawAccessory(g,r,false,true,true); band.DrawLivingProps(g,r,false,true,true); }
   if (Source==band.liftArt[r] && band.poutShown) {
    g.PushTransform(new TranslateTransform(32,-5));
    band.DrawExpression(g,r,sitEyeOverlays[r],Emote.Pout,false,false);
    g.Pop();
   }
   g.Pop();
  }
 }
}

partial class Band {
 BitmapSource umbrella,earmuffs,popsicle,coffee,lamp;
 static readonly int[,] earX={
  {430,516,479,495,510,485},{478,508,539,532,519,543},
  {575,530,570,596,652,618},{426,516,463,474,486,460}
 };
 // The far cushion belongs behind the face. Only the near cushion and
 // the top of the headband pass in front of the sprite.
 void DrawEarLayer(DrawingContext g,int r,bool alt,bool sit,bool asleep,bool front) {
  if(activeWeather!=WeatherMode.Cold) return;
  AccessoryMode hat=AccessoryForRole(r);
  if(hat!=AccessoryMode.None && hat!=AccessoryMode.Cny) return;
  int row=asleep?3:!sit?2:alt?1:0;
  double size=(r==3?615:574)*(sit?1:1.3);
  double x=earX[row,r],y=asleep?20:-18;
  bool right=asleep?sleepFacesRight[r]:!sit?freeFacesRight[r]:alt?!defaultFacesRight[r]:defaultFacesRight[r];
  var dest=new Rect(x-size/2,y,size,size);
  if(front) {
   var near=new RectangleGeometry(new Rect(right?dest.Left:x,y,size*.5,size));
   var arch=new RectangleGeometry(new Rect(dest.Left,y,size,size*.30));
   g.PushClip(new CombinedGeometry(GeometryCombineMode.Union,near,arch));
  }
  g.DrawImage(earmuffs,dest);
  if(front) g.Pop();
 }
 void DrawLivingBackdrop(DrawingContext g,int r,bool alt,bool sit,bool asleep) {
  DrawEarLayer(g,r,alt,sit,asleep,false);
  if(activeWeather!=WeatherMode.Rain) return;
  // Keep the handle behind the instruments as it approaches the shoulder.
  double scale=sit?1:1.22;
  bool right=asleep?sleepFacesRight[r]:!sit?freeFacesRight[r]:alt?!defaultFacesRight[r]:defaultFacesRight[r];
  double cx=right?(sit?1024:1254)-124*scale:124*scale;
  g.PushTransform(new RotateTransform(right?-16:16,cx,290*scale));
  g.DrawImage(umbrella,new Rect(cx-254*scale,-82*scale,508*scale,508*scale));
  g.Pop();
 }
 void DrawLivingProps(DrawingContext g,int r,bool alt,bool sit,bool asleep) {
  DrawEarLayer(g,r,alt,sit,asleep,true);
  double scale=sit?1:1.22;
  bool right=asleep?sleepFacesRight[r]:!sit?freeFacesRight[r]:alt?!defaultFacesRight[r]:defaultFacesRight[r];
  double edge=sit?1024:1254,foot=sit?850:1135;
  if(activeWeather==WeatherMode.Hot) {
   double w=236*1.18*scale;
   g.DrawImage(popsicle,new Rect(right?edge-w*.78:-w*.22,foot-w,w,w));
  }
  if(routine==Routine.Morning || routine==Routine.Night) {
   double w=(routine==Routine.Morning?233:280)*1.18*scale;
   g.DrawImage(routine==Routine.Morning?coffee:lamp,new Rect(right?w*.08:edge-w*1.08,foot-w,w,w));
  }
  if(r==fiveRole && clock.Elapsed.TotalSeconds-fiveAt<.8) {
   pId=-1;
   for(int i=0;i<5;i++) {
    double sx=i%2==0?125:edge-125,sy=96+i*121;
    g.DrawLine(fiveSparkPen,new Point(sx-38,sy),new Point(sx+38,sy));
    g.DrawLine(fiveSparkPen,new Point(sx,sy-42),new Point(sx,sy+42));
   }
  }
 }
 void RenderLiving() {
  fiveRole=-1; // Keep the prop sheet independent of the preceding high-five test.
  var v=new DrawingVisual();
  using(var g=v.RenderOpen()) {
   g.DrawRectangle(Ink("#FFF9EF"),null,new Rect(0,0,1080,832));
   for(int i=0;i<6;i++) {
    int r=new[]{0,2,4,3,1,5}[i];
    activeWeather=new[]{WeatherMode.Rain,WeatherMode.Cold,WeatherMode.Cold,WeatherMode.Hot,WeatherMode.Off,WeatherMode.Off}[i];
    routine=i==4?Routine.Morning:i==5?Routine.Night:Routine.None;
    SetAccessory(i==2?AccessoryMode.Xmas:AccessoryMode.None,-1);
    g.PushTransform(new TranslateTransform(32+360*(i%3),30+416*(i/3)));
    g.PushTransform(new ScaleTransform(.8,.8));
    if(i==5) {
     g.PushTransform(sitScale); DrawLivingBackdrop(g,r,false,true,true); g.DrawImage(sleepArt[r],sitAccRect);
     DrawLivingProps(g,r,false,true,true); g.Pop();
    } else RenderRoleFrame(g,r,i!=3,2,0,0,0,0,0,i==4);
    g.Pop(); g.Pop();
   }
  }
  Snapshot636(v,1080,832,"living_check.png");
 }
}
