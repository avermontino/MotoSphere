# Processes the original MotoSphere logo (strict edge-connected background removal + largest-component cleanup
# + smooth antialiased alpha edge + multi-resolution transparent PNG & Windows ICO generation).
param(
    [Parameter(Mandatory=$true)][string]$InputPath,
    [string]$OutputDir = "assets\branding",
    [string]$VerifySheetPath = ""
)

$ErrorActionPreference = "Stop"

$code = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class LogoProcessor
{
    public static void Process(string inputPath, string outputDir, string verifySheetPath)
    {
        Directory.CreateDirectory(outputDir);

        using var srcRaw = new Bitmap(inputPath);
        int w = srcRaw.Width;
        int h = srcRaw.Height;
        using var src = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(src))
        {
            g.DrawImage(srcRaw, new Rectangle(0, 0, w, h));
        }

        var rect = new Rectangle(0, 0, w, h);
        var data = src.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        byte[] pixels = new byte[stride * h];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

        // Helper: pixel brightness (max channel)
        int MaxC(int x, int y)
        {
            int idx = y * stride + x * 4;
            int b = pixels[idx], g = pixels[idx + 1], r = pixels[idx + 2];
            return Math.Max(r, Math.Max(g, b));
        }

        // 1. Edge-connected flood fill ONLY from outer canvas edges.
        // The inner black Motorola M is completely enclosed by the silver sphere and white card,
        // so it can NEVER be reached by this flood fill.
        const int bgThreshold = 28; // Safely clears outer black JPEG compression noise without touching white/silver card
        bool[] isBg = new bool[w * h];
        var q = new Queue<int>(w * 4);

        void TrySeed(int x, int y)
        {
            int pos = y * w + x;
            if (!isBg[pos] && MaxC(x, y) <= bgThreshold)
            {
                isBg[pos] = true;
                q.Enqueue(pos);
            }
        }

        for (int x = 0; x < w; x++) { TrySeed(x, 0); TrySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { TrySeed(0, y); TrySeed(w - 1, y); }

        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };
        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            int cx = cur % w;
            int cy = cur / w;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dx[d], ny = cy + dy[d];
                if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                {
                    int np = ny * w + nx;
                    if (!isBg[np] && MaxC(nx, ny) <= bgThreshold)
                    {
                        isBg[np] = true;
                        q.Enqueue(np);
                    }
                }
            }
        }

        // 2. Keep ONLY the largest connected foreground component (removes any detached sparkle/speck outside the icon).
        int[] compId = new int[w * h];
        int nextId = 1;
        int bestId = 0;
        int bestSize = 0;
        int totalComps = 0;
        var bfs = new Queue<int>(w * 4);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int start = y * w + x;
                if (isBg[start] || compId[start] != 0) continue;
                int id = nextId++;
                totalComps++;
                int count = 0;
                compId[start] = id;
                bfs.Enqueue(start);
                while (bfs.Count > 0)
                {
                    int cur = bfs.Dequeue();
                    count++;
                    int cx = cur % w, cy = cur / w;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + dx[d], ny = cy + dy[d];
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                        {
                            int np = ny * w + nx;
                            if (!isBg[np] && compId[np] == 0)
                            {
                                compId[np] = id;
                                bfs.Enqueue(np);
                            }
                        }
                    }
                }
                if (count > bestSize)
                {
                    bestSize = count;
                    bestId = id;
                }
            }
        }

        int removedDetachedPixels = 0;
        for (int i = 0; i < w * h; i++)
        {
            if (!isBg[i] && compId[i] != bestId)
            {
                isBg[i] = true;
                removedDetachedPixels++;
            }
        }
        Console.WriteLine($"Components found: {totalComps}, kept largest={bestSize} px, removed detached={removedDetachedPixels} px");

        // 3. Apply transparency + smooth antialiased edge feathering ONLY along the 3-px outer boundary.
        // Computes distance from transparent bg so internal dark pixels are NEVER altered.
        int[] distToBg = new int[w * h];
        for (int i = 0; i < w * h; i++) distToBg[i] = isBg[i] ? 0 : 99;
        var dq = new Queue<int>();
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int pos = y * w + x;
                if (!isBg[pos]) continue;
                bool border = false;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dx[d], ny = y + dy[d];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h && !isBg[ny * w + nx])
                    {
                        border = true;
                        break;
                    }
                }
                if (border) dq.Enqueue(pos);
            }
        }

        while (dq.Count > 0)
        {
            int cur = dq.Dequeue();
            int cd = distToBg[cur];
            if (cd >= 4) continue;
            int cx = cur % w, cy = cur / w;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dx[d], ny = cy + dy[d];
                if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                {
                    int np = ny * w + nx;
                    if (distToBg[np] > cd + 1)
                    {
                        distToBg[np] = cd + 1;
                        dq.Enqueue(np);
                    }
                }
            }
        }

        int minX = w, minY = h, maxX = 0, maxY = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int pos = y * w + x;
                int idx = y * stride + x * 4;
                if (isBg[pos])
                {
                    pixels[idx] = 0;
                    pixels[idx + 1] = 0;
                    pixels[idx + 2] = 0;
                    pixels[idx + 3] = 0;
                }
                else
                {
                    int dist = distToBg[pos];
                    byte alpha = 255;
                    if (dist <= 3)
                    {
                        // Smooth edge un-premultiply / soft alpha ramp for JPEG antialiased halo against black.
                        int maxC = MaxC(x, y);
                        if (dist == 1)
                        {
                            double a = Math.Clamp((maxC - 16.0) / 215.0, 0.0, 1.0);
                            alpha = (byte)Math.Round(a * 255.0);
                            if (a > 0.05)
                            {
                                pixels[idx] = (byte)Math.Clamp(Math.Round(pixels[idx] / a), 0, 255);
                                pixels[idx + 1] = (byte)Math.Clamp(Math.Round(pixels[idx + 1] / a), 0, 255);
                                pixels[idx + 2] = (byte)Math.Clamp(Math.Round(pixels[idx + 2] / a), 0, 255);
                            }
                        }
                        else if (dist == 2 && maxC < 200)
                        {
                            double a = Math.Clamp((maxC - 8.0) / 200.0, 0.25, 1.0);
                            alpha = (byte)Math.Round(a * 255.0);
                            pixels[idx] = (byte)Math.Clamp(Math.Round(pixels[idx] / a), 0, 255);
                            pixels[idx + 1] = (byte)Math.Clamp(Math.Round(pixels[idx + 1] / a), 0, 255);
                            pixels[idx + 2] = (byte)Math.Clamp(Math.Round(pixels[idx + 2] / a), 0, 255);
                        }
                    }
                    pixels[idx + 3] = alpha;
                    if (alpha > 10)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
        }

        // Verify center (inner black M region) is STILL opaque!
        int centerAlpha = pixels[(h / 2) * stride + (w / 2) * 4 + 3];
        int mLeftLegAlpha = pixels[(int)(h * 0.56) * stride + (int)(w * 0.39) * 4 + 3];
        Console.WriteLine($"Bounding box: ({minX},{minY}) -> ({maxX},{maxY}) [{maxX - minX + 1}x{maxY - minY + 1}]");
        Console.WriteLine($"Inner M preservation check: centerAlpha={centerAlpha}, leftLegAlpha={mLeftLegAlpha}");

        Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        src.UnlockBits(data);

        // 4. Tight crop + balanced padding into a crisp 1024x1024 square transparent master PNG.
        int bw = maxX - minX + 1;
        int bh = maxY - minY + 1;
        int maxDim = Math.Max(bw, bh);
        int pad = (int)Math.Round(maxDim * 0.04); // subtle 4% margin so orbital rings never touch canvas edge
        int canvasDim = maxDim + pad * 2;
        using var square = new Bitmap(canvasDim, canvasDim, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(square))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            int dxOff = (canvasDim - bw) / 2;
            int dyOff = (canvasDim - bh) / 2;
            g.DrawImage(src, new Rectangle(dxOff, dyOff, bw, bh), new Rectangle(minX, minY, bw, bh), GraphicsUnit.Pixel);
        }

        Bitmap RenderSize(int size)
        {
            var outBmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(outBmp);
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(square, new Rectangle(0, 0, size, size), new Rectangle(0, 0, canvasDim, canvasDim), GraphicsUnit.Pixel);
            return outBmp;
        }

        using var master1024 = RenderSize(1024);
        master1024.Save(Path.Combine(outputDir, "motosphere-logo-1024.png"), ImageFormat.Png);

        int[] icoSizes = { 16, 24, 32, 48, 64, 128, 256 };
        var pngBlobs = new List<(int size, byte[] bytes)>();
        foreach (int sz in icoSizes)
        {
            using var bmp = RenderSize(sz);
            if (sz == 16 || sz == 24 || sz == 32 || sz == 48 || sz == 64 || sz == 256)
            {
                bmp.Save(Path.Combine(outputDir, $"motosphere-logo-{sz}.png"), ImageFormat.Png);
            }
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            pngBlobs.Add((sz, ms.ToArray()));
        }

        // 5. Write true multi-resolution PNG-encoded Windows ICO file (supports full 32-bit alpha).
        string icoPath = Path.Combine(outputDir, "motosphere.ico");
        using (var fs = File.Create(icoPath))
        using (var bwOut = new BinaryWriter(fs))
        {
            bwOut.Write((ushort)0); // reserved
            bwOut.Write((ushort)1); // type = icon
            bwOut.Write((ushort)pngBlobs.Count);
            int offset = 6 + 16 * pngBlobs.Count;
            foreach (var (sz, bytes) in pngBlobs)
            {
                bwOut.Write((byte)(sz >= 256 ? 0 : sz));
                bwOut.Write((byte)(sz >= 256 ? 0 : sz));
                bwOut.Write((byte)0); // colors
                bwOut.Write((byte)0); // reserved
                bwOut.Write((ushort)1); // color planes
                bwOut.Write((ushort)32); // bits per pixel
                bwOut.Write((uint)bytes.Length);
                bwOut.Write((uint)offset);
                offset += bytes.Length;
            }
            foreach (var (_, bytes) in pngBlobs)
            {
                bwOut.Write(bytes);
            }
        }
        Console.WriteLine($"Generated multi-res ICO ({pngBlobs.Count} sizes: 16..256) at {icoPath}");

        // 6. Optional visual verification sheet across light, dark, and checkerboard backgrounds + small sizes.
        if (!string.IsNullOrWhiteSpace(verifySheetPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(verifySheetPath)!);
            using var sheet = new Bitmap(1280, 620, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(sheet);
            g.Clear(Color.FromArgb(40, 44, 52));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;

            // Top row: 256x256 on checkerboard, light gray, dark charcoal
            void DrawChecker(Rectangle r)
            {
                int cell = 16;
                for (int y = r.Top; y < r.Bottom; y += cell)
                {
                    for (int x = r.Left; x < r.Right; x += cell)
                    {
                        bool light = (((x - r.Left) / cell) + ((y - r.Top) / cell)) % 2 == 0;
                        using var br = new SolidBrush(light ? Color.FromArgb(225, 225, 225) : Color.FromArgb(180, 180, 180));
                        g.FillRectangle(br, x, y, Math.Min(cell, r.Right - x), Math.Min(cell, r.Bottom - y));
                    }
                }
            }

            using var bmp256 = RenderSize(256);
            var rCheck = new Rectangle(40, 40, 300, 300);
            DrawChecker(rCheck);
            g.DrawImage(bmp256, 62, 62, 256, 256);

            using (var br = new SolidBrush(Color.FromArgb(243, 244, 246)))
                g.FillRectangle(br, 380, 40, 300, 300);
            g.DrawImage(bmp256, 402, 62, 256, 256);

            using (var br = new SolidBrush(Color.FromArgb(20, 21, 24)))
                g.FillRectangle(br, 720, 40, 300, 300);
            g.DrawImage(bmp256, 742, 62, 256, 256);

            using var labelFont = new Font("Segoe UI", 13, FontStyle.Bold);
            using var labelBrush = new SolidBrush(Color.White);
            g.DrawString("Checkerboard (Transparency)", labelFont, labelBrush, 40, 14);
            g.DrawString("Light Theme (#F3F4F6)", labelFont, labelBrush, 380, 14);
            g.DrawString("Dark Theme (#141518)", labelFont, labelBrush, 720, 14);

            // Bottom row: actual small sizes (64, 48, 32, 24, 16) on BOTH dark and light strips
            int[] previewSizes = { 64, 48, 32, 24, 16 };
            using (var br = new SolidBrush(Color.FromArgb(20, 21, 24)))
                g.FillRectangle(br, 40, 390, 560, 170);
            using (var br = new SolidBrush(Color.FromArgb(243, 244, 246)))
                g.FillRectangle(br, 640, 390, 560, 170);

            g.DrawString("Small Icon Preview (Dark Taskbar / Tray)", labelFont, labelBrush, 40, 364);
            g.DrawString("Small Icon Preview (Light Taskbar / Tray)", labelFont, labelBrush, 640, 364);

            using var smallFont = new Font("Segoe UI", 10);
            using var darkBrush = new SolidBrush(Color.Black);
            int curX = 70;
            foreach (int sz in previewSizes)
            {
                using var sb = RenderSize(sz);
                int yDark = 460 - sz / 2;
                g.DrawImage(sb, curX, yDark, sz, sz);
                g.DrawString($"{sz}px", smallFont, labelBrush, curX, 520);

                g.DrawImage(sb, curX + 600, yDark, sz, sz);
                g.DrawString($"{sz}px", smallFont, darkBrush, curX + 600, 520);
                curX += sz + 52;
            }

            sheet.Save(verifySheetPath, ImageFormat.Png);
            Console.WriteLine($"Saved verification sheet at {verifySheetPath}");
        }
    }
}
'@

# Compile with .NET 9 (supports C# 12 + System.Drawing.Common cleanly in a temp console runner)
$tmpProj = Join-Path $env:TEMP "motosphere-logoproc"
if (Test-Path $tmpProj) { Remove-Item $tmpProj -Recurse -Force }
New-Item -ItemType Directory -Force -Path $tmpProj | Out-Null

@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net9.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@ | Set-Content (Join-Path $tmpProj "LogoProc.csproj")

($code + "`npublic static class Program { public static void Main(string[] args) { LogoProcessor.Process(args[0], args[1], args.Length > 2 ? args[2] : `"`"); } }") |
    Set-Content (Join-Path $tmpProj "Program.cs")

$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }
& $dotnet run --project (Join-Path $tmpProj "LogoProc.csproj") -c Release -- "$InputPath" "$OutputDir" "$VerifySheetPath"
if ($LASTEXITCODE -ne 0) { throw "Logo processing failed." }
Remove-Item $tmpProj -Recurse -Force -ErrorAction SilentlyContinue
