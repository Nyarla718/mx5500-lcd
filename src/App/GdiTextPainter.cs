using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace Mx5500Lcd.App
{
    // Draws text into a Frame with Windows' own rasteriser, one bit per pixel.
    // Title: Microsoft JhengHei Bold 16 px (strokes two pixels wide, readable on the low-contrast panel).
    // Artist and Time: Fusion Pixel 10 px and 8 px, loaded from the fonts folder without installing them.
    public class GdiTextPainter : ITextPainter, IDisposable
    {
        class Face { public Font Font; public int Top; public TextRenderingHint Hint; }

        readonly Dictionary<TextStyle, Face> faces = new Dictionary<TextStyle, Face>();
        readonly List<PrivateFontCollection> collections = new List<PrivateFontCollection>();
        readonly Bitmap scratch = new Bitmap(8, 8);
        readonly StringFormat format;

        public GdiTextPainter(string fontFolder)
        {
            format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            // Top is the number of blank rows each font leaves above its glyphs when drawn at y = 0.
            faces[TextStyle.Title] = new Face {
                Font = new Font("Microsoft JhengHei", 16, FontStyle.Bold, GraphicsUnit.Pixel), Top = 4,
                Hint = TextRenderingHint.SingleBitPerPixelGridFit };
            faces[TextStyle.Artist] = PixelFace(Path.Combine(fontFolder, "fusion-pixel-10px-proportional-zh_tw.ttf"), 10);
            faces[TextStyle.Time] = PixelFace(Path.Combine(fontFolder, "fusion-pixel-8px-proportional-zh_tw.ttf"), 8);
        }

        Face PixelFace(string file, float size)
        {
            PrivateFontCollection collection = new PrivateFontCollection();
            collection.AddFontFile(file);
            collections.Add(collection);
            return new Face {
                Font = new Font(collection.Families[0], size, FontStyle.Regular, GraphicsUnit.Pixel), Top = 3,
                Hint = TextRenderingHint.SingleBitPerPixel };
        }

        public int Measure(string text, TextStyle style)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Face face = faces[style];
            using (Graphics g = Graphics.FromImage(scratch))
            {
                g.TextRenderingHint = face.Hint;
                return (int)Math.Ceiling(g.MeasureString(text, face.Font, new PointF(0, 0), format).Width - 0.01);
            }
        }

        public void Draw(Frame frame, string text, TextStyle style, int x, int y)
        {
            int width = Measure(text, style);
            if (width <= 0) return;
            Face face = faces[style];
            int w = width + 6, h = (int)face.Font.Size + 12;
            using (Bitmap bitmap = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = face.Hint;
                    g.DrawString(text, face.Font, Brushes.Black, 0, 0, format);
                }
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                        if (bitmap.GetPixel(i, j).GetBrightness() < 0.5f) frame.Set(x + i, y + j - face.Top, true);
            }
        }

        public void Dispose()
        {
            foreach (Face face in faces.Values) face.Font.Dispose();
            foreach (PrivateFontCollection collection in collections) collection.Dispose();
            scratch.Dispose();
            format.Dispose();
        }
    }
}
