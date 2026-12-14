using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using SoundDock.Core.Models;

namespace SoundDock.App.Services;

public static class TrayIconGenerator
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateIcon(AudioDeviceType deviceType, bool isLightTaskbar)
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var color = isLightTaskbar ? Color.FromArgb(30, 30, 30) : Color.White;
        using var pen = new Pen(color, 2.5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        using var brush = new SolidBrush(color);

        switch (deviceType)
        {
            case AudioDeviceType.Headphones:
                DrawHeadphones(g, pen, brush);
                break;
            case AudioDeviceType.Bluetooth:
                DrawBluetooth(g, pen);
                break;
            case AudioDeviceType.Microphone:
                DrawMicrophone(g, pen);
                break;
            default:
                DrawSpeakers(g, pen, brush);
                break;
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var handleIcon = Icon.FromHandle(hIcon);
            return (Icon)handleIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static void DrawSpeakers(Graphics g, Pen pen, Brush brush)
    {
        var speaker = new[]
        {
            new PointF(5, 12),
            new PointF(10, 12),
            new PointF(16, 6),
            new PointF(16, 26),
            new PointF(10, 20),
            new PointF(5, 20)
        };
        g.FillPolygon(brush, speaker);
        g.DrawArc(pen, 15, 10, 8, 12, -55, 110);
        g.DrawArc(pen, 17, 6, 11, 20, -55, 110);
    }

    private static void DrawHeadphones(Graphics g, Pen pen, Brush brush)
    {
        g.DrawArc(pen, 5, 5, 22, 20, 180, 180);
        g.FillRectangle(brush, 4, 15, 5, 11);
        g.FillRectangle(brush, 23, 15, 5, 11);
    }

    private static void DrawBluetooth(Graphics g, Pen pen)
    {
        g.DrawLine(pen, 16, 4, 16, 28);
        g.DrawLine(pen, 16, 4, 23, 10);
        g.DrawLine(pen, 23, 10, 9, 22);
        g.DrawLine(pen, 16, 28, 23, 22);
        g.DrawLine(pen, 23, 22, 9, 10);
    }

    private static void DrawMicrophone(Graphics g, Pen pen)
    {
        g.DrawRectangle(pen, 12, 5, 8, 13);
        g.DrawArc(pen, 8, 10, 16, 13, 0, 180);
        g.DrawLine(pen, 16, 23, 16, 28);
        g.DrawLine(pen, 11, 28, 21, 28);
    }
}
