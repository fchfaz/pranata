using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Drawing.Color;
using Pen = System.Drawing.Pen;

namespace Pranata;

static class AppIcons
{
    static Icon? trayIcon;
    static ImageSource? windowIcon;

    public static Icon TrayIcon => trayIcon ??= CreateTrayIcon();
    public static ImageSource WindowIcon => windowIcon ??= CreateWindowIcon();

    static Bitmap RenderLogo(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var pad = size * 0.08f;
        var w = size - 2 * pad;
        var r = size * 0.22f;

        using (var bg = RoundedRect(pad, pad, w, w, r))
        using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
            new RectangleF(pad, pad, w, w),
            Color.FromArgb(255, 79, 70, 229),
            Color.FromArgb(255, 30, 41, 59),
            45f))
        {
            g.FillPath(brush, bg);
            using var border = new Pen(Color.FromArgb(140, 255, 255, 255), Math.Max(1f, size * 0.045f));
            g.DrawPath(border, bg);
        }

        // 2x2 fence grid tiles inside
        var inner = pad + size * 0.17f;
        var gap = size * 0.08f;
        var cell = (size - 2 * inner - gap) / 2f;
        var cr = Math.Max(1.5f, size * 0.07f);
        using var tileBrush = new SolidBrush(Color.FromArgb(235, 244, 245, 250));
        using var accentBrush = new SolidBrush(Color.FromArgb(235, 165, 180, 252));

        g.FillPath(tileBrush, RoundedRect(inner, inner, cell, cell, cr));
        g.FillPath(accentBrush, RoundedRect(inner + cell + gap, inner, cell, cell, cr));
        g.FillPath(accentBrush, RoundedRect(inner, inner + cell + gap, cell, cell, cr));
        g.FillPath(tileBrush, RoundedRect(inner + cell + gap, inner + cell + gap, cell, cell, cr));
        return bmp;
    }

    static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
    {
        var d = r * 2;
        var p = new GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static Icon CreateTrayIcon()
    {
        using var bmp = RenderLogo(32);
        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            Native.DestroyIcon(hIcon);
        }
    }

    static ImageSource CreateWindowIcon()
    {
        using var bmp = RenderLogo(64);
        var hIcon = bmp.GetHicon();
        try
        {
            var img = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            img.Freeze();
            return img;
        }
        finally
        {
            Native.DestroyIcon(hIcon);
        }
    }
}
