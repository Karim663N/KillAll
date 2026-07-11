using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

if (args.Length < 1)
{
    Console.WriteLine("Usage: IconGen <output.ico>");
    return;
}

var outPath = args[0];
int size = 256;
using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.Clear(Color.Transparent);

    // Draw a white rounded 'X' by drawing two rounded rectangles rotated ±45 degrees
    // Adjusted for the provided X image: thicker arms and longer length to fill the icon
    float armWidth = size * 0.34f; // thickness of the arms
    float armLength = size * 0.92f;
    float corner = armWidth / 2f;
    var center = new PointF(size / 2f, size / 2f);

    // target color: #D3D3D3
    var targetColor = Color.FromArgb(0xD3, 0xD3, 0xD3);

    // create the rounded-rect path centered at origin that will be used for each arm
    System.Drawing.Drawing2D.GraphicsPath CreateArmPath()
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var rect = new RectangleF(-armLength / 2f, -armWidth / 2f, armLength, armWidth);
        float d = corner * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.X + rect.Width - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.X + rect.Width - d, rect.Y + rect.Height - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Y + rect.Height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    using var armPath = CreateArmPath();

    // draw smooth, subtle shadow around the arm by stamping many faint copies radially
    void DrawShadow(float angle)
    {
        int layers = 10;             // number of radial layers
        int steps = 18;              // samples around the circle per layer
        float maxOffset = size * 0.06f; // how far shadow spreads

        for (int r = 1; r <= layers; r++)
        {
            float frac = r / (float)layers;
            int alpha = (int)(60 * (1f - frac)); // subtle alpha, not too dark
            using var shadowBrush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));

            float radius = maxOffset * frac;
            for (int s = 0; s < steps; s++)
            {
                double theta = 2.0 * Math.PI * s / steps;
                float ox = (float)(Math.Cos(theta) * radius);
                float oy = (float)(Math.Sin(theta) * radius);

                var state = g.Save();
                g.TranslateTransform(center.X + ox, center.Y + oy);
                g.RotateTransform(angle);
                g.FillPath(shadowBrush, armPath);
                g.Restore(state);
            }
        }
    }

    void DrawArm(float angle)
    {
        // create a subtle radial gradient for smooth appearance
        var light = ControlPaint.Light(targetColor, 0.1f);
        var dark = ControlPaint.Dark(targetColor, 0.12f);

        using var pgb = new PathGradientBrush(armPath)
        {
            CenterColor = light
        };
        pgb.SurroundColors = new[] { dark };

        var state = g.Save();
        g.TranslateTransform(center.X, center.Y);
        g.RotateTransform(angle);
        g.FillPath(pgb, armPath);
        g.Restore(state);
    }

    // shadows for both arms
    DrawShadow(45f);
    DrawShadow(-45f);

    // draw white X on top
    DrawArm(45f);
    DrawArm(-45f);
}

// Save as PNG then convert to ICO using simple single-image ICO
var pngPath = Path.ChangeExtension(outPath, ".png");
bmp.Save(pngPath, System.Drawing.Imaging.ImageFormat.Png);

// Create ICO (simple, single 256 PNG inside)
using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
// ICONDIR
fs.Write(new byte[] {0,0,1,0,1,0}, 0, 6);
// ICONDIRENTRY
int imageBytes = (int)new FileInfo(pngPath).Length;
int offset = 6 + 16;
fs.WriteByte((byte)32); // width (0 means 256)
fs.WriteByte((byte)32); // height
fs.WriteByte(0); // colors
fs.WriteByte(0); // reserved
fs.Write(BitConverter.GetBytes((short)1),0,2); // color planes
fs.Write(BitConverter.GetBytes((short)32),0,2); // bits per pixel
fs.Write(BitConverter.GetBytes(imageBytes),0,4);
fs.Write(BitConverter.GetBytes(offset),0,4);
// write PNG bytes
using var pngFs = new FileStream(pngPath, FileMode.Open, FileAccess.Read);
pngFs.CopyTo(fs);

Console.WriteLine($"Written {outPath}");

static GraphicsPath RoundedRectPath(RectangleF rect, float radius)
{
    var path = new GraphicsPath();
    float d = radius * 2f;
    path.AddArc(rect.X, rect.Y, d, d, 180, 90);
    path.AddArc(rect.X + rect.Width - d, rect.Y, d, d, 270, 90);
    path.AddArc(rect.X + rect.Width - d, rect.Y + rect.Height - d, d, d, 0, 90);
    path.AddArc(rect.X, rect.Y + rect.Height - d, d, d, 90, 90);
    path.CloseFigure();
    return path;
}
