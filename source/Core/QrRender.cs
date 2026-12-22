using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

namespace QrCodeGenerator.Core
{
    /// <summary>Turns a symbol into an image. Every module is an exact square of whole pixels; nothing is smoothed.</summary>
    public static class QrRender
    {
        public const int QuietZone = 4;
        public const int MaxPixels = 8192;

        public static int ModulesAcross(QrCode qr) => qr.Size + 2 * QuietZone;

        /// <summary>The largest pixels-per-module that keeps the picture within MaxPixels.</summary>
        public static int MaxScale(QrCode qr) => Math.Max(1, MaxPixels / ModulesAcross(qr));

        public static Bitmap ToBitmap(QrCode qr, int scale)
        {
            if (scale < 1 || scale * ModulesAcross(qr) > MaxPixels) throw new ArgumentOutOfRangeException(nameof(scale));
            var px = ModulesAcross(qr) * scale;
            var bmp = new Bitmap(px, px, PixelFormat.Format24bppRgb);
            var data = bmp.LockBits(new Rectangle(0, 0, px, px), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                var row = new byte[Math.Abs(data.Stride)];
                for (var y = 0; y < px; y++)
                {
                    var my = y / scale - QuietZone;
                    for (var x = 0; x < px; x++)
                    {
                        var mx = x / scale - QuietZone;
                        var dark = mx >= 0 && my >= 0 && mx < qr.Size && my < qr.Size && qr[mx, my];
                        var v = (byte)(dark ? 0 : 255);
                        row[x * 3] = v; row[x * 3 + 1] = v; row[x * 3 + 2] = v;
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, px * 3);
                }
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }

        /// <summary>A scalable SVG: black modules on white, with the quiet zone. The size attributes use the given pixels per module.</summary>
        public static string ToSvg(QrCode qr, int scale)
        {
            var n = ModulesAcross(qr);
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" version=\"1.1\" viewBox=\"0 0 ").Append(n.ToString(inv)).Append(' ').Append(n.ToString(inv))
              .Append("\" width=\"").Append((n * scale).ToString(inv)).Append("\" height=\"").Append((n * scale).ToString(inv))
              .Append("\" shape-rendering=\"crispEdges\">\n");
            sb.Append("<rect width=\"").Append(n.ToString(inv)).Append("\" height=\"").Append(n.ToString(inv)).Append("\" fill=\"#FFFFFF\"/>\n");
            sb.Append("<path fill=\"#000000\" d=\"");
            for (var y = 0; y < qr.Size; y++)
            {
                var x = 0;
                while (x < qr.Size)
                {
                    if (!qr[x, y]) { x++; continue; }
                    var start = x;
                    while (x < qr.Size && qr[x, y]) x++;
                    sb.Append('M').Append(start + QuietZone).Append(' ').Append(y + QuietZone).Append('h').Append(x - start).Append("v1h-").Append(x - start).Append('z');
                }
            }
            sb.Append("\"/>\n</svg>\n");
            return sb.ToString();
        }
    }
}
