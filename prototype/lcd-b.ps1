param([string]$Send = "", [int]$Page = 0, [string]$Marquee = "", [int]$Seconds = 60, [string]$SampleFile = "lcd-samples-b.json", [string]$Out = "lcd-preview-b", [string[]]$Only = @())
# Layout B (large title) with paging. Writes lcd-preview-b\index.html and sheet.png;
# -Send <variant>:<sample> (for example B1:0) uploads one page to the keyboard.
# Keep this file ASCII-only: Windows PowerShell reads a BOM-less script in the ANSI code page.
Add-Type -AssemblyName System.Drawing
$src = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Text;

public class PF { public Font f; public int top; public bool fit; }

public class Lcd {
  public int W, H; public bool[,] P;
  static Bitmap scratch = new Bitmap(8, 8);
  static StringFormat sf = MakeSf();
  static StringFormat MakeSf() { StringFormat s = new StringFormat(StringFormat.GenericTypographic); s.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces; return s; }

  public Lcd(int w, int h) { W = w; H = h; P = new bool[w, h]; }
  public void Set(int x, int y, bool on) { if (x >= 0 && y >= 0 && x < W && y < H) P[x, y] = on; }
  public void Rect(int x, int y, int w, int h, bool on) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Set(x + i, y + j, on); }
  public void Frame(int x, int y, int w, int h) { Rect(x, y, w, 1, true); Rect(x, y + h - 1, w, 1, true); Rect(x, y, 1, h, true); Rect(x + w - 1, y, 1, h, true); }
  public void Icon(string[] rows, int x, int y) { for (int j = 0; j < rows.Length; j++) for (int i = 0; i < rows[j].Length; i++) if (rows[j][i] == '#') Set(x + i, y + j, true); }

  static TextRenderingHint Hint(PF p) { return p.fit ? TextRenderingHint.SingleBitPerPixelGridFit : TextRenderingHint.SingleBitPerPixel; }

  public static int Measure(string s, PF p) {
    if (s.Length == 0) return 0;
    using (Graphics g = Graphics.FromImage(scratch)) {
      g.TextRenderingHint = Hint(p);
      return (int)Math.Ceiling(g.MeasureString(s, p.f, new PointF(0, 0), sf).Width - 0.01);
    }
  }

  // Draws s with the top of its glyphs at y. Returns the advance width.
  public int Text(string s, PF p, int x, int y) {
    int w = Measure(s, p); if (w <= 0) return 0;
    int bw = w + 6, bh = (int)p.f.Size + 12;
    using (Bitmap b = new Bitmap(bw, bh)) {
      using (Graphics g = Graphics.FromImage(b)) {
        g.Clear(Color.White); g.TextRenderingHint = Hint(p);
        g.DrawString(s, p.f, Brushes.Black, 0, 0, sf);
      }
      for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++)
        if (b.GetPixel(i, j).GetBrightness() < 0.5f) Set(x + i, y + j - p.top, true);
    }
    return w;
  }

  public static string Fit(string s, PF p, int maxW) {
    if (Measure(s, p) <= maxW) return s;
    int n = s.Length;
    while (n > 0 && Measure(s.Substring(0, n).TrimEnd() + "\u2026", p) > maxW) n--;
    return s.Substring(0, n).TrimEnd() + "\u2026";
  }

  public string RowsJson() {
    StringBuilder sb = new StringBuilder("[");
    for (int y = 0; y < H; y++) {
      if (y > 0) sb.Append(',');
      sb.Append('"'); for (int x = 0; x < W; x++) sb.Append(P[x, y] ? '1' : '0'); sb.Append('"');
    }
    return sb.Append(']').ToString();
  }

  // Keyboard layout: 8-row bands, one byte per column, top row = bit 7.
  public byte[] Pack() {
    byte[] o = new byte[W * H / 8]; int i = 0;
    for (int band = 0; band < H / 8; band++) for (int x = 0; x < W; x++) {
      int v = 0; for (int b = 0; b < 8; b++) if (P[x, band * 8 + b]) v |= 0x80 >> b;
      o[i++] = (byte)v;
    }
    return o;
  }
}

public static class LcdB {
  static Dictionary<string, PF> fonts = new Dictionary<string, PF>();
  static List<PrivateFontCollection> keep = new List<PrivateFontCollection>();
  public const int W = 100, H = 40, MaxPages = 6;
  static readonly string[] PLAY = { "#...", "##..", "###.", "####", "###.", "##..", "#..." };

  public static void LoadFont(string name, string path, float px, int top) {
    PrivateFontCollection c = new PrivateFontCollection(); c.AddFontFile(path); keep.Add(c);
    PF p = new PF(); p.f = new Font(c.Families[0], px, FontStyle.Regular, GraphicsUnit.Pixel); p.top = top; p.fit = false;
    fonts[name] = p;
  }
  public static void LoadSystemFont(string name, string family, float px, bool bold, int top) {
    PF p = new PF(); p.f = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); p.top = top; p.fit = true;
    fonts[name] = p;
  }

  static string Tm(int s) { return (s / 60) + ":" + (s % 60).ToString("00"); }

  static List<string> Units(string s) {
    List<string> u = new List<string>();
    for (int i = 0; i < s.Length; i++) {
      if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length) { u.Add(s.Substring(i, 2)); i++; } else u.Add(s.Substring(i, 1));
    }
    return u;
  }
  static bool IsLatin(string u) { return u[0] < 0x2E80 && u[0] != ' '; }
  static bool Opens(string u) { return "([{\u3010\uFF08\u300C\u300E\u3008\u300A".IndexOf(u[0]) >= 0; }
  static bool Closes(string u) { return ")]},.!?:;\u3011\uFF09\u300D\u300F\u3009\u300B\u3001\u3002\uFF0C\uFF01\uFF1F".IndexOf(u[0]) >= 0; }

  // How good a page break is between u[i-1] and u[i]: 0 = never, 1 = between two CJK characters,
  // 2 = after a closing mark or before an opening one, 3 = at a space.
  static int BreakScore(List<string> u, int i) {
    string a = u[i - 1], b = u[i];
    if (a == " " || b == " ") return 3;
    if (Closes(b) || Opens(a)) return 0;
    if (Closes(a) || Opens(b)) return 2;
    if (IsLatin(a) && IsLatin(b)) return 0;
    return 1;
  }

  // Splits a title into pages that each fit maxW, breaking at natural points and keeping pages even.
  public static List<string> Pages(string s, PF p, int maxW) {
    List<string> pages = new List<string>(); string rest = s.Trim();
    while (rest.Length > 0) {
      int total = Lcd.Measure(rest, p);
      if (total <= maxW) { pages.Add(rest); break; }
      if (pages.Count == MaxPages - 1) { pages.Add(Lcd.Fit(rest, p, maxW)); break; }
      List<string> u = Units(rest);
      double target = (double)total / Math.Ceiling((double)total / maxW);
      int best = 0; double bestVal = -1e9; int nmax = 0;
      for (int i = 1; i < u.Count; i++) {
        int w = Lcd.Measure(string.Concat(u.GetRange(0, i)).TrimEnd(), p);
        if (w > maxW) break;
        nmax = i;
        int sc = BreakScore(u, i);
        if (sc == 0) continue;
        double val = sc * 30 - Math.Abs(w - target);
        if (val > bestVal) { bestVal = val; best = i; }
      }
      if (best == 0) best = Math.Max(1, nmax);   // one long word: cut where it stops fitting
      pages.Add(string.Concat(u.GetRange(0, best)).Trim());
      rest = string.Concat(u.GetRange(best, u.Count - best)).Trim();
    }
    return pages;
  }
  public static List<string> TitlePages(string title) { return Pages(title, fonts["JB16"], W); }

  // Marquee that moves one character per step: the character index each step starts at.
  // The last step is the first one whose remaining text fits the width.
  public static List<int> MarqueeOffsets(string title) { return MarqueeOffsets(title, 12, false); }
  // minStep: how far (in pixels) the text moves per step at least.
  // wordAligned: a step never starts in the middle of a Latin word.
  public static List<int> MarqueeOffsets(string title, int minStep, bool wordAligned) {
    PF f = fonts["JB16"]; List<int> o = new List<int>(); List<string> u = Units(title); int acc = 0;
    for (int i = 0; i < u.Count; i++) {
      if (i > 0) acc += Lcd.Measure(u[i - 1], f);
      if (u[i] == " ") continue;
      bool fits = Lcd.Measure(string.Concat(u.GetRange(i, u.Count - i)), f) <= W;
      if (i == 0) { o.Add(0); acc = 0; if (fits) break; continue; }
      bool mid = wordAligned && IsLatin(u[i - 1]) && IsLatin(u[i]);
      if (mid && acc < W - 24) continue;
      if (acc >= minStep || fits) { o.Add(i); acc = 0; if (fits) break; }
    }
    if (o.Count == 0) o.Add(0);
    return o;
  }
  // M3 jumps about half a window (three full-width characters) per step; M1 and M2 one character.
  static List<int> Off(string variant, string title) { return variant == "M3" ? MarqueeOffsets(title, 44, true) : MarqueeOffsets(title, 12, false); }
  static string MarqueeText(string variant, string title, int step) {
    List<int> o = Off(variant, title); if (step >= o.Count) step = o.Count - 1;
    List<string> u = Units(title);
    return string.Concat(u.GetRange(o[step], u.Count - o[step]));
  }
  public static int FrameCount(string variant, string title) {
    return variant.StartsWith("M") ? Off(variant, title).Count : TitlePages(title).Count;
  }

  // The current page is a 7x3 bar, the others 3x3 squares, 3 apart.
  static int DotsWidth(int n) { return 7 + (n - 1) * 6; }
  static void Dots(Lcd c, int x, int y, int n, int cur) {
    for (int i = 0; i < n; i++) { int w = i == cur ? 7 : 3; c.Rect(x, y, w, 3, true); x += w + 3; }
  }

  // Elapsed time, a framed bar, and at the right either the total time or (rightW > 0) free space.
  static void TimeBar(Lcd c, int y, int pos, int dur, int rightW) {
    PF F8 = fonts["F8"];
    string a = Tm(pos), b = Tm(dur); int aw = Lcd.Measure(a, F8);
    c.Text(a, F8, 0, y);
    if (rightW == 0) { rightW = Lcd.Measure(b, F8); c.Text(b, F8, W - rightW, y); }
    int bx = aw + 3, bw = W - rightW - 3 - bx;
    c.Frame(bx, y + 1, bw, 5);
    int e = dur > 0 ? (int)Math.Round((double)(bw - 2) * pos / dur) : 0;
    c.Rect(bx + 1, y + 2, e, 3, true);
  }

  public static Lcd Draw(string variant, string artist, string title, int pos, int dur, int page) {
    PF F10 = fonts["F10"], F8 = fonts["F8"], JB16 = fonts["JB16"];
    Lcd c = new Lcd(W, H);
    if (variant == "M1" || variant == "M3") {
      // full layout, title moves one character per step (about one step a second on the keyboard)
      c.Icon(PLAY, 0, 1);
      c.Text(Lcd.Fit(artist, F10, W - 7), F10, 7, 0);
      string mt = MarqueeText(variant, title, page); int mw = Lcd.Measure(mt, JB16);
      c.Text(mt, JB16, mw <= W && Off(variant, title).Count == 1 ? (W - mw) / 2 : 0, 12);
      TimeBar(c, 32, pos, dur, 0);
      return c;
    }
    if (variant == "M2") {
      // title only: a 100x16 image uploads in about half the time, so two steps a second
      string mt = MarqueeText(variant, title, page); int mw = Lcd.Measure(mt, JB16);
      c.Text(mt, JB16, mw <= W && Off(variant, title).Count == 1 ? (W - mw) / 2 : 0, 12);
      return c;
    }
    List<string> pages = TitlePages(title);
    int n = pages.Count; if (page >= n) page = n - 1;
    string pg = pages[page]; int tx = (W - Lcd.Measure(pg, JB16)) / 2;
    c.Icon(PLAY, 0, 1);
    if (variant == "B1") {
      // header with elapsed time, title, thin progress line, page marks centred at the bottom
      string t = Tm(pos); int tw = Lcd.Measure(t, F8);
      c.Text(t, F8, W - tw, 1);
      c.Text(Lcd.Fit(artist, F10, W - 7 - tw - 4), F10, 7, 0);
      c.Text(pg, JB16, tx, 11);
      int e = dur > 0 ? (int)Math.Round((double)W * pos / dur) : 0;
      for (int i = 0; i < W; i++) { if (i < e) { c.Set(i, 30, true); c.Set(i, 31, true); } else if (i % 2 == 0) c.Set(i, 31, true); }
      if (n > 1) Dots(c, (W - DotsWidth(n)) / 2, 35, n, page);
    } else if (variant == "B2") {
      // page marks take the place of the total time in the bottom row
      c.Text(Lcd.Fit(artist, F10, W - 7), F10, 7, 0);
      c.Text(pg, JB16, tx, 12);
      if (n > 1) { int dw = DotsWidth(n); TimeBar(c, 32, pos, dur, dw + 1); Dots(c, W - dw, 34, n, page); }
      else TimeBar(c, 32, pos, dur, 0);
    } else if (variant == "B3") {
      // page number as digits in the header
      int pw = 0;
      if (n > 1) { string ps = (page + 1) + "/" + n; pw = Lcd.Measure(ps, F8); c.Text(ps, F8, W - pw, 1); pw += 4; }
      c.Text(Lcd.Fit(artist, F10, W - 7 - pw), F10, 7, 0);
      c.Text(pg, JB16, tx, 12);
      TimeBar(c, 32, pos, dur, 0);
    }
    return c;
  }

  public static string FramesJson(string[] variants, string[] artists, string[] titles, int[] pos, int[] dur) {
    StringBuilder sb = new StringBuilder("{");
    for (int v = 0; v < variants.Length; v++) {
      if (v > 0) sb.Append(',');
      sb.Append('"').Append(variants[v]).Append("\":[");
      for (int s = 0; s < titles.Length; s++) {
        if (s > 0) sb.Append(',');
        sb.Append('[');
        int n = FrameCount(variants[v], titles[s]);
        for (int p = 0; p < n; p++) { if (p > 0) sb.Append(','); sb.Append(Draw(variants[v], artists[s], titles[s], pos[s], dur[s], p).RowsJson()); }
        sb.Append(']');
      }
      sb.Append(']');
    }
    return sb.Append('}').ToString();
  }

  public static void SavePng(string[] variants, string[] artists, string[] titles, int[] pos, int[] dur, int scale, string path) {
    int gap = 10, cols = MaxPages, rows = variants.Length * titles.Length;
    using (Bitmap b = new Bitmap(cols * (W * scale + gap) + gap, rows * (H * scale + gap) + gap)) {
      using (Graphics g = Graphics.FromImage(b)) {
        g.Clear(Color.FromArgb(60, 60, 60));
        int r = 0;
        for (int v = 0; v < variants.Length; v++) for (int s = 0; s < titles.Length; s++, r++) {
          int n = FrameCount(variants[v], titles[s]);
          for (int p = 0; p < n && p < cols; p++) {
            Lcd c = Draw(variants[v], artists[s], titles[s], pos[s], dur[s], p);
            int ox = gap + p * (W * scale + gap), oy = gap + r * (H * scale + gap);
            g.FillRectangle(Brushes.White, ox, oy, W * scale, H * scale);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
              if (c.P[x, y]) g.FillRectangle(Brushes.Black, ox + x * scale, oy + y * scale, scale, scale);
          }
        }
      }
      b.Save(path, ImageFormat.Png);
    }
  }
}
'@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing

$root = $PSScriptRoot
$fontDir = Join-Path $root 'dl-fonts'
[LcdB]::LoadFont('F10', (Join-Path $fontDir 'fusion-10\fusion-pixel-10px-proportional-zh_tw.ttf'), 10, 3)
[LcdB]::LoadFont('F8', (Join-Path $fontDir 'fusion-8\fusion-pixel-8px-proportional-zh_tw.ttf'), 8, 3)
[LcdB]::LoadSystemFont('JB16', 'Microsoft JhengHei', 16, $true, 4)

$samplesRaw = Get-Content (Join-Path $root $SampleFile) -Raw -Encoding UTF8
$samples = @($samplesRaw | ConvertFrom-Json | ForEach-Object { $_ })
$variants = [string[]]('M3', 'M1', 'M2', 'B1')
if ($Only.Count -gt 0) { $variants = [string[]]$Only }
$artists = [string[]]($samples | ForEach-Object { $_.artist })
$titles = [string[]]($samples | ForEach-Object { $_.title })
$pos = [int[]]($samples | ForEach-Object { $_.pos })
$dur = [int[]]($samples | ForEach-Object { $_.dur })

if (-not $Send -and -not $Marquee) {
  $outDir = Join-Path $root $Out
  New-Item -ItemType Directory -Force $outDir | Out-Null
  [LcdB]::SavePng($variants, $artists, $titles, $pos, $dur, 3, (Join-Path $outDir 'sheet.png'))
  $json = '{"w":100,"h":40,"samples":' + $samplesRaw.Trim() + ',"frames":' + [LcdB]::FramesJson($variants, $artists, $titles, $pos, $dur) + '}'
  $tpl = Get-Content (Join-Path $root 'lcd-b-template.html') -Raw -Encoding UTF8
  [System.IO.File]::WriteAllText((Join-Path $outDir 'index.html'), $tpl.Replace('/*DATA*/null', $json), (New-Object System.Text.UTF8Encoding $false))
  "wrote " + (Join-Path $outDir 'index.html')
  for ($i = 0; $i -lt $titles.Count; $i++) { "sample ${i}: pages " + ([LcdB]::TitlePages($titles[$i]).Count) + ", one-char steps " + ([LcdB]::FrameCount('M1', $titles[$i])) + ", jump steps " + ([LcdB]::FrameCount('M3', $titles[$i])) }
}
else {
  . (Join-Path $root 'hidpp.ps1')
  # Uploads one 100x40 frame: begin, 13 data reports without waiting, commit.
  function Send-Lcd($lcd) {
    $text = [byte[]](0, 100, 40) + $lcd.Pack()
    if ($text.Length % 2) { $text = $text + [byte]0 }
    $data = [byte[]](0x01, 0, 0, 0, 0, 0x02, 0, 0, 0) + $text + [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, 1, 0, 0, 0)
    $first = Raw "10 01 80 A1 01 00 00"
    for ($r = 0; $r -lt 13; $r++) {
      $sub = 0x91; if ($r -eq 0) { $sub = 0x90 } elseif ($r -eq 12) { $sub = 0x93 }
      $rep = New-Object byte[] 46
      $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = $sub; $rep[3] = $r
      for ($k = 0; $k -lt 42; $k++) { $p = $r * 42 + $k; if ($p -lt $data.Length) { $rep[4 + $k] = $data[$p] } }
      [HidPP]::Write($rep) | Out-Null
    }
    return (Raw ("11 01 82 A0 01 00 00 {0:X2}" -f [int]($text.Length / 2)))
  }
  if ($Send) {
    $v, $si = $Send -split ':'; $i = [int]$si
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    Send-Lcd ([LcdB]::Draw($v, $artists[$i], $titles[$i], $pos[$i], $dur[$i], $Page))
    "upload took {0} ms" -f $sw.ElapsedMilliseconds
  }
  else {
    # Live marquee on the keyboard: hold the first and last step, loop until the time is up.
    $v, $si = $Marquee -split ':'; $i = [int]$si
    $n = [LcdB]::FrameCount($v, $titles[$i])
    $seq = @(0, 0) + @(1..([Math]::Max(1, $n - 1))) + @(($n - 1), ($n - 1))
    if ($n -eq 1) { $seq = @(0) }
    $all = [System.Diagnostics.Stopwatch]::StartNew(); $sent = 0; $bad = 0
    while ($all.Elapsed.TotalSeconds -lt $Seconds) {
      foreach ($step in $seq) {
        if ($all.Elapsed.TotalSeconds -ge $Seconds) { break }
        $elapsed = $pos[$i] + [int]$all.Elapsed.TotalSeconds
        $res = Send-Lcd ([LcdB]::Draw($v, $artists[$i], $titles[$i], $elapsed, $dur[$i], $step))
        $sent++; if ($res -notmatch '82-A0-00-00-00') { $bad++ }
      }
    }
    "marquee: {0} frames in {1:N1} s ({2:N0} ms per frame), {3} not confirmed" -f $sent, $all.Elapsed.TotalSeconds, ($all.ElapsedMilliseconds / [Math]::Max(1, $sent)), $bad
  }
}
