// From the Daymark directory in PowerShell:
// & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Drawing.dll "/out:$env:TEMP\BuildIcon.exe" tests\BuildIcon.cs
// & "$env:TEMP\BuildIcon.exe" Daymark.ico
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class BuildIcon
{
    private static readonly int[] Sizes = { 16, 24, 32, 48, 64, 128, 256 };

    private static void Draw(Graphics g, int size)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(size / 64f, size / 64f);
        using (var shape = new GraphicsPath())
        using (var teal = new SolidBrush(Color.FromArgb(23, 94, 85)))
        using (var sun = new SolidBrush(Color.FromArgb(255, 203, 133)))
        using (var ridge = new Pen(Color.FromArgb(255, 249, 230), 5.2f))
        using (var wave = new Pen(Color.FromArgb(142, 224, 196), 4.6f))
        {
            shape.AddArc(2, 2, 28, 28, 180, 90);
            shape.AddArc(34, 2, 28, 28, 270, 90);
            shape.AddArc(34, 34, 28, 28, 0, 90);
            shape.AddArc(2, 34, 28, 28, 90, 90);
            shape.CloseFigure();
            g.FillPath(teal, shape);
            g.FillEllipse(sun, 26, 10, 21, 21);
            ridge.StartCap = ridge.EndCap = wave.StartCap = wave.EndCap = LineCap.Round;
            g.DrawBezier(ridge, 12, 36, 28, 23, 33, 47, 52, 32);
            g.DrawBezier(wave, 14, 47, 28, 35, 35, 57, 50, 43);
        }
    }

    private static byte[] Render(int size)
    {
        // Supersample at 4x with premultiplied alpha for clean edges on either theme.
        using (var source = new Bitmap(size * 4, size * 4, PixelFormat.Format32bppPArgb))
        using (var icon = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var png = new MemoryStream())
        {
            using (var g = Graphics.FromImage(source)) Draw(g, source.Width);
            using (var g = Graphics.FromImage(icon))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, new Rectangle(0, 0, size, size),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
            }
            icon.Save(png, ImageFormat.Png);
            return png.ToArray();
        }
    }

    private static void Main(string[] args)
    {
        var frames = Array.ConvertAll(Sizes, Render);
        using (var writer = new BinaryWriter(File.Create(args.Length == 0 ? "Daymark.ico" : args[0])))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)frames.Length);
            int offset = 6 + frames.Length * 16;
            for (int i = 0; i < frames.Length; i++)
            {
                byte side = (byte)(Sizes[i] == 256 ? 0 : Sizes[i]);
                writer.Write(side);
                writer.Write(side);
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var png in frames) writer.Write(png);
        }
    }
}
