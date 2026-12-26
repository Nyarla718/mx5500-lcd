$src = @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

public static class HidPP {
  [StructLayout(LayoutKind.Sequential)]
  struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid g; public uint Flags; public IntPtr Reserved; }
  [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
  [DllImport("setupapi.dll", SetLastError=true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, uint flags);
  [DllImport("setupapi.dll", SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr h, IntPtr di, ref Guid g, uint idx, ref SP_DEVICE_INTERFACE_DATA d);
  [DllImport("setupapi.dll", SetLastError=true, CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr h, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, uint size, out uint req, IntPtr devinfo);
  [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
  [DllImport("kernel32.dll", SetLastError=true, CharSet=CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);

  class Chan { public FileStream fs; public byte[] buf; public Task<int> pending; public string name; }
  static List<Chan> chans = new List<Chan>();
  static Chan shortChan;

  public static List<string> Open(string filter) {
    List<string> o = new List<string>();
    Guid g; HidD_GetHidGuid(out g);
    IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
    for (uint i = 0; ; i++) {
      SP_DEVICE_INTERFACE_DATA d = new SP_DEVICE_INTERFACE_DATA();
      d.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
      if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
      uint req;
      SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
      IntPtr buf = Marshal.AllocHGlobal((int)req);
      Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
      string path = null;
      if (SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero))
        path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
      Marshal.FreeHGlobal(buf);
      if (path == null) continue;
      string lp = path.ToLowerInvariant();
      if (lp.IndexOf(filter.ToLowerInvariant()) < 0) continue;
      int len = 0; string name = null;
      if (lp.IndexOf("&col05#") >= 0) { len = 7; name = "short"; }
      else if (lp.IndexOf("&col06#") >= 0) { len = 20; name = "long"; }
      else if (lp.IndexOf("&col07#") >= 0) { len = 46; name = "vlong"; }
      else continue;
      SafeFileHandle h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
      if (h.IsInvalid) { o.Add("open " + name + " FAILED err=" + Marshal.GetLastWin32Error()); continue; }
      Chan c = new Chan(); c.name = name; c.buf = new byte[len];
      c.fs = new FileStream(h, FileAccess.ReadWrite, 1, true);
      chans.Add(c);
      if (name == "short") shortChan = c;
      o.Add("open " + name + " ok");
    }
    SetupDiDestroyDeviceInfoList(set);
    return o;
  }


  // Collects every report the keyboard sends for ms milliseconds, without sending anything.
  public static List<string> Listen(int ms) {
    List<string> o = new List<string>();
    DateTime start = DateTime.UtcNow, end = start.AddMilliseconds(ms);
    while (true) {
      int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
      if (left <= 0) return o;
      Task[] ts = new Task[chans.Count];
      for (int i = 0; i < chans.Count; i++) {
        if (chans[i].pending == null) chans[i].pending = chans[i].fs.ReadAsync(chans[i].buf, 0, chans[i].buf.Length);
        ts[i] = chans[i].pending;
      }
      int w = Task.WaitAny(ts, left);
      if (w < 0) return o;
      Chan c = chans[w];
      int n;
      try { n = c.pending.Result; } catch (Exception e) { c.pending = null; o.Add(c.name + " read failed: " + e.Message); return o; }
      c.pending = null;
      byte[] r = new byte[n]; Array.Copy(c.buf, r, n);
      o.Add(String.Format("{0,6:F1}s {1,-5} {2}", (DateTime.UtcNow - start).TotalSeconds, c.name, BitConverter.ToString(r)));
    }
  }

  // Writes one report without waiting for a reply.
  public static string Write(byte[] data) {
    int want = data[0] == 0x10 ? 7 : data[0] == 0x11 ? 20 : 46;
    Chan wc = null;
    foreach (Chan c0 in chans) if (c0.buf.Length == want) wc = c0;
    if (wc == null) return "no channel";
    byte[] req = new byte[want];
    Array.Copy(data, req, Math.Min(data.Length, want));
    try { wc.fs.Write(req, 0, want); wc.fs.Flush(); return "ok"; } catch (Exception e) { return "write failed: " + e.Message; }
  }

  // Sends one report (first byte = report id 0x10/0x11/0x12, padded to the channel length) and collects replies.
  public static List<string> Send(byte[] data, int timeoutMs) {
    List<string> o = new List<string>();
    int want = data[0] == 0x10 ? 7 : data[0] == 0x11 ? 20 : 46;
    Chan wc = null;
    foreach (Chan c0 in chans) if (c0.buf.Length == want) wc = c0;
    if (wc == null) { o.Add("no channel for report " + data[0]); return o; }
    byte[] req = new byte[want];
    Array.Copy(data, req, Math.Min(data.Length, want));
    try { wc.fs.Write(req, 0, want); wc.fs.Flush(); }
    catch (Exception e) { o.Add("write failed: " + e.Message); return o; }
    byte sub = req[2], reg = req[3];
    DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (true) {
      int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
      if (left <= 0) { o.Add("(timeout)"); return o; }
      Task[] ts = new Task[chans.Count];
      for (int i = 0; i < chans.Count; i++) {
        if (chans[i].pending == null) chans[i].pending = chans[i].fs.ReadAsync(chans[i].buf, 0, chans[i].buf.Length);
        ts[i] = chans[i].pending;
      }
      int w = Task.WaitAny(ts, left);
      if (w < 0) { o.Add("(timeout)"); return o; }
      Chan c = chans[w];
      int n;
      try { n = c.pending.Result; } catch (Exception e) { c.pending = null; o.Add(c.name + " read failed: " + e.Message); return o; }
      c.pending = null;
      byte[] r = new byte[n]; Array.Copy(c.buf, r, n);
      o.Add(BitConverter.ToString(r));
      if (n >= 4 && r[2] == sub && r[3] == reg) return o;
      if (n >= 5 && r[2] == 0x8F && r[3] == sub && r[4] == reg) return o;
    }
  }

  // Sends one short HID++ 1.0 request and returns every report seen until the answer (or the timeout).
  public static List<string> Query(byte dev, byte sub, byte reg, byte p0, byte p1, byte p2, int timeoutMs) {
    List<string> o = new List<string>();
    if (shortChan == null) { o.Add("no short channel"); return o; }
    byte[] req = new byte[] { 0x10, dev, sub, reg, p0, p1, p2 };
    try { shortChan.fs.Write(req, 0, 7); shortChan.fs.Flush(); }
    catch (Exception e) { o.Add("write failed: " + e.Message); return o; }
    DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (true) {
      int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
      if (left <= 0) { o.Add("(timeout)"); return o; }
      Task[] ts = new Task[chans.Count];
      for (int i = 0; i < chans.Count; i++) {
        if (chans[i].pending == null) chans[i].pending = chans[i].fs.ReadAsync(chans[i].buf, 0, chans[i].buf.Length);
        ts[i] = chans[i].pending;
      }
      int w = Task.WaitAny(ts, left);
      if (w < 0) { o.Add("(timeout)"); return o; }
      Chan c = chans[w];
      int n;
      try { n = c.pending.Result; } catch (Exception e) { c.pending = null; o.Add(c.name + " read failed: " + e.Message); return o; }
      c.pending = null;
      byte[] r = new byte[n]; Array.Copy(c.buf, r, n);
      o.Add(BitConverter.ToString(r));
      if (n >= 4 && r[2] == sub && r[3] == reg) return o;
      if (n >= 5 && r[2] == 0x8F && r[3] == sub && r[4] == reg) return o;
    }
  }
}
'@
Add-Type -TypeDefinition $src
[HidPP]::Open("pid&b30b") | ForEach-Object { $_ }

function Ask([byte]$dev, [byte]$sub, [byte]$reg, [int]$ms) {
  $r = [HidPP]::Query($dev, $sub, $reg, 0, 0, 0, $ms)
  '{0:X2} {1:X2} {2:X2} -> {3}' -f $dev, $sub, $reg, ($r -join ' | ')
}

if ($args[0] -eq 'basic') {
  foreach ($dev in 0x01, 0xFF, 0x00) {
    Ask $dev 0x81 0x0D 1500
  }
  foreach ($reg in 0x30, 0x31, 0x32, 0x33) { Ask 0x01 0x81 $reg 1500 }
}
elseif ($args[0] -eq 'scan') {
  $dev = [byte]$args[1]
  foreach ($sub in 0x81, 0x83) {
    for ($reg = 0; $reg -le 255; $reg++) {
      $line = Ask $dev $sub $reg 400
      # keep everything but the plain "no such register" answers
      if ($line -notmatch '10-..-8F-..-..-0[12]-00$') { $line }
    }
  }
}

function Raw([string]$hex, [int]$ms = 1000) {
  $b = [byte[]]($hex.Trim() -split '\s+' | ForEach-Object { [Convert]::ToByte($_, 16) })
  $r = [HidPP]::Send($b, $ms)
  "{0} -> {1}" -f $hex, ($r -join " | ")
}
if ($args[0] -eq "raw") { foreach ($h in $args[1..($args.Count-1)]) { Raw $h } }
elseif ($args[0] -eq "settime") {
  $n = Get-Date
  $wd = (([int]$n.DayOfWeek) + 6) % 7
  Raw ("10 01 80 31 {0:X2} {1:X2} {2:X2}" -f $n.Second, $n.Minute, $n.Hour)
  Raw ("10 01 80 32 {0:X2} {1:X2} {2:X2}" -f $wd, $n.Day, ($n.Month - 1))
  Raw ("10 01 80 33 {0:X2} 00 00" -f ($n.Year % 100))
  "now: " + $n.ToString("yyyy-MM-dd HH:mm:ss ddd")
  foreach ($reg in 0x31, 0x32, 0x33) { Ask 0x01 0x81 $reg 1500 }
}

# MX5000-style screen upload: begin (A1), 13 data reports (90/91/93), commit (A0).
function Send-Screen([byte[]]$text, [byte[]]$layout) {
  $data = [byte[]](0x01, 0, 0, 0, 0, 0x02, 0, 0, 0) + $text + $layout
  Raw "10 01 80 A1 01 00 00"
  for ($r = 0; $r -lt 13; $r++) {
    $sub = 0x91; if ($r -eq 0) { $sub = 0x90 } elseif ($r -eq 12) { $sub = 0x93 }
    $rep = New-Object byte[] 46
    $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = $sub; $rep[3] = $r
    for ($i = 0; $i -lt 42; $i++) { $p = $r * 42 + $i; if ($p -lt $data.Length) { $rep[4 + $i] = $data[$p] } }
    $res = [HidPP]::Send($rep, 120)
    "data {0:X2} {1:D2} -> {2}" -f $sub, $r, ($res -join " | ")
  }
  Raw ("11 01 82 A0 01 00 00 {0:X2}" -f [int]($text.Length / 2))
}
function Text-Bytes([string]$s) {
  $b = [System.Text.Encoding]::ASCII.GetBytes($s)
  return ,$b
}
if ($args[0] -eq "static") {
  # static <text> <size 16|17|18> <xpos> <ypos>
  $t = Text-Bytes $args[1]; $len = $t.Length
  if ($len % 2) { $t = $t + [byte]0x20 }
  $layout = [byte[]](0x50, 0x03, 0x00, 0x01, [byte]$args[2], [byte]$args[3], [byte]$args[4], 0, 0, $len)
  Send-Screen $t $layout
}
elseif ($args[0] -eq "rolling") {
  # rolling <text up to 48> <visible length up to 16> <xpos> <ypos>
  $t = Text-Bytes $args[1]; $len = $t.Length
  if ($len % 2) { $t = $t + [byte]0x00 }
  $layout = [byte[]](0x50, 0x03, 0x00, 0x52, 0, 0, ($len - 1), [byte]$args[2], 1, 0x21, [byte]$args[3], [byte]$args[4], 0)
  Send-Screen $t $layout
}

# Renders text to a 1-bit bitmap in the MX5000 layout: 8-row bands, one byte per column, top row = bit 7.
function Render-Bitmap([string]$s, [single]$px, [int]$w, [int]$h, [string]$fontName, [int]$dx, [int]$dy) {
  Add-Type -AssemblyName System.Drawing
  $bmp = New-Object System.Drawing.Bitmap $w, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::White)
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::SingleBitPerPixelGridFit
  $font = New-Object System.Drawing.Font($fontName, $px, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
  $g.DrawString($s, $font, [System.Drawing.Brushes]::Black, $dx, $dy, [System.Drawing.StringFormat]::GenericTypographic)
  $g.Dispose()
  $bytes = New-Object byte[] ($w * $h / 8)
  $i = 0
  for ($band = 0; $band -lt $h / 8; $band++) {
    for ($x = 0; $x -lt $w; $x++) {
      $v = 0
      for ($b = 0; $b -lt 8; $b++) { if ($bmp.GetPixel($x, $band * 8 + $b).GetBrightness() -lt 0.5) { $v = $v -bor (0x80 -shr $b) } }
      $bytes[$i++] = [byte]$v
    }
  }
  for ($y = 0; $y -lt $h; $y++) {
    $line = ""
    for ($x = 0; $x -lt $w; $x++) { if ($bmp.GetPixel($x, $y).GetBrightness() -lt 0.5) { $line += "#" } else { $line += "." } }
    Write-Host $line
  }
  Write-Host ("font used: " + $font.Name)
  $bmp.Dispose()
  return ,$bytes
}
if ($args[0] -eq "preview" -or $args[0] -eq "image") {
  # image <text> <font px> <width> <height> <xpos> <ypos> <font name> <dx> <dy>
  $w = [int]$args[3]; $h = [int]$args[4]
  $bits = Render-Bitmap $args[1] ([single]$args[2]) $w $h $args[7] ([int]$args[8]) ([int]$args[9])
  if ($args[0] -eq "image") {
    $t = [byte[]](0, $w, $h) + $bits
    if ($t.Length % 2) { $t = $t + [byte]0 }
    $layout = [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, [byte]$args[5], [byte]$args[6], 0, 0)
    Send-Screen $t $layout
  }
}

# lines <width> <height> <xpos> <ypos> then groups of: <text> <font> <px> <dx> <dy>
if ($args[0] -eq "lines" -or $args[0] -eq "lines-preview") {
  Add-Type -AssemblyName System.Drawing
  $w = [int]$args[1]; $h = [int]$args[2]
  $bmp = New-Object System.Drawing.Bitmap $w, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.Clear([System.Drawing.Color]::White)
  $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::SingleBitPerPixelGridFit
  for ($a = 5; $a + 4 -lt $args.Count; $a += 5) {
    $font = New-Object System.Drawing.Font([string]$args[$a + 1], [single]$args[$a + 2], [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $g.DrawString([string]$args[$a], $font, [System.Drawing.Brushes]::Black, [int]$args[$a + 3], [int]$args[$a + 4], [System.Drawing.StringFormat]::GenericTypographic)
  }
  $g.Dispose()
  $bits = New-Object byte[] ($w * $h / 8)
  $i = 0
  for ($band = 0; $band -lt $h / 8; $band++) {
    for ($x = 0; $x -lt $w; $x++) {
      $v = 0
      for ($b = 0; $b -lt 8; $b++) { if ($bmp.GetPixel($x, $band * 8 + $b).GetBrightness() -lt 0.5) { $v = $v -bor (0x80 -shr $b) } }
      $bits[$i++] = [byte]$v
    }
  }
  for ($y = 0; $y -lt $h; $y++) {
    $line = ""
    for ($x = 0; $x -lt $w; $x++) { if ($bmp.GetPixel($x, $y).GetBrightness() -lt 0.5) { $line += "#" } else { $line += "." } }
    $line
  }
  $bmp.Dispose()
  if ($args[0] -eq "lines") {
    $t = [byte[]](0, $w, $h) + $bits
    if ($t.Length % 2) { $t = $t + [byte]0 }
    $layout = [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, [byte]$args[3], [byte]$args[4], 0, 0)
    Send-Screen $t $layout
  }
}

if ($args[0] -eq "listen") { [HidPP]::Listen([int]$args[1] * 1000) | ForEach-Object { $_ }; "listen done" }
