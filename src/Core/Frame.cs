namespace Mx5500Lcd
{
    // A one-bit picture for the LCD. Pixels outside the picture are ignored when set and dark when read.
    public class Frame
    {
        public readonly int Width, Height;
        readonly bool[,] lit;

        public Frame(int width, int height) { Width = width; Height = height; lit = new bool[width, height]; }

        public void Set(int x, int y, bool on)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height) lit[x, y] = on;
        }

        public bool Get(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Width && y < Height && lit[x, y];
        }

        public void Fill(int x, int y, int width, int height)
        {
            for (int j = 0; j < height; j++) for (int i = 0; i < width; i++) Set(x + i, y + j, true);
        }

        // The keyboard's layout: bands of eight rows, one byte per column, the band's top row in bit 7.
        public byte[] Pack()
        {
            byte[] packed = new byte[Width * Height / 8];
            int n = 0;
            for (int band = 0; band < Height / 8; band++)
                for (int x = 0; x < Width; x++)
                {
                    int column = 0;
                    for (int bit = 0; bit < 8; bit++) if (lit[x, band * 8 + bit]) column |= 0x80 >> bit;
                    packed[n++] = (byte)column;
                }
            return packed;
        }
    }
}
