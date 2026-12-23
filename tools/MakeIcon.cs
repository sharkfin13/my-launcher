// HIRe launcher のアイコン(app.ico)を作る。H の横棒が「プレイ」の矢印になっている
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class MakeIcon
{
    static PointF[] Pts(float dx, float dy, params int[] v)
    {
        var p = new PointF[v.Length / 2];
        for (int i = 0; i < p.Length; i++) p[i] = new PointF(v[i * 2] + dx, v[i * 2 + 1] + dy);
        return p;
    }

    static void H(Graphics g, Color c, float dx, float dy)
    {
        using (var b = new SolidBrush(c))
        {
            foreach (var x in new[] { 210, 664 })
                g.FillPolygon(b, Pts(dx, dy, x + 40, 200, x + 150, 200, x + 150, 784, x + 110, 824, x, 824, x, 240));
            g.FillRectangle(b, 340 + dx, 452 + dy, 130, 120);
            g.FillPolygon(b, Pts(dx, dy, 450, 340, 690, 512, 450, 684));
        }
    }

    static GraphicsPath Round(int m, int r)
    {
        var p = new GraphicsPath();
        int d = r * 2, w = 1024 - m * 2 - d;
        p.AddArc(m, m, d, d, 180, 90); p.AddArc(m + w, m, d, d, 270, 90);
        p.AddArc(m + w, m + w, d, d, 0, 90); p.AddArc(m, m + w, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    static Bitmap Draw(int n)
    {
        var bmp = new Bitmap(n, n, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(n / 1024f, n / 1024f);
            using (var path = Round(20, 210))
            using (var back = new LinearGradientBrush(new Rectangle(0, 0, 1024, 1024), Color.FromArgb(48, 40, 100), Color.FromArgb(16, 16, 38), 90f))
                g.FillPath(back, path);
            using (var path = Round(51, 181))
            using (var pen = new Pen(Color.FromArgb(255, 200, 60), 34f)) g.DrawPath(pen, path);
            H(g, Color.FromArgb(130, 0, 0, 0), 18, 22);
            H(g, Color.FromArgb(255, 200, 60), 0, 0);
        }
        return bmp;
    }

    static void Main(string[] args)
    {
        var sizes = new[] { 16, 32, 48, 256 };
        var data = new List<byte[]>();
        foreach (var n in sizes)
            using (var bmp = Draw(n))
            using (var m = new MemoryStream())
            {
                if (n == 256) bmp.Save(m, ImageFormat.Png);
                else
                {
                    var w = new BinaryWriter(m);
                    w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
                    for (int i = 0; i < 6; i++) w.Write(0);
                    for (int y = n - 1; y >= 0; y--)
                        for (int x = 0; x < n; x++) w.Write(bmp.GetPixel(x, y).ToArgb());
                    w.Write(new byte[(n + 31) / 32 * 4 * n]);
                    w.Flush();
                }
                data.Add(m.ToArray());
            }
        using (var f = new BinaryWriter(File.Create(args[0])))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
            int off = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                f.Write((byte)(sizes[i] % 256)); f.Write((byte)(sizes[i] % 256)); f.Write((short)0);
                f.Write((short)1); f.Write((short)32); f.Write(data[i].Length); f.Write(off);
                off += data[i].Length;
            }
            foreach (var d in data) f.Write(d);
        }
    }
}
