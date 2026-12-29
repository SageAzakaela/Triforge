using Avalonia;
using Triforge.Editor.Controls;

namespace Triforge.Editor.Engine;

/// <summary>An owned PNG in its original tile layout; selection never repacks its rows.</summary>
internal sealed record StampTilesheet(int Columns, int Rows, List<uint[]> Tiles)
{
    internal const int MaxTiles = 16384;

    internal static StampTilesheet Read(string path, int? count = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidDataException("The tilesheet image is missing. Restore its PNG before using it.");
        if (new FileInfo(path).Length > 32 * 1024 * 1024)
            throw new InvalidDataException("Choose a PNG smaller than 32 MB.");
        using (var stream = File.OpenRead(path))
        {
            Span<byte> header = stackalloc byte[24];
            if (stream.Read(header) != header.Length || !header[..8].SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ||
                !header[12..16].SequenceEqual("IHDR"u8))
                throw new InvalidDataException("Choose a PNG image containing 16 × 16 pixel tiles.");
            // Check dimensions before decoding or allocating the pixels.
            int w = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
            int h = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[20..24]);
            if (w < 16 || h < 16 || w % 16 != 0 || h % 16 != 0)
                throw new InvalidDataException("Tiles must be 16 × 16 pixels, with no spacing or margins. The image width and height must be multiples of 16.");
            if (w > 4096 || h > 4096 || (long)(w / 16) * (h / 16) > MaxTiles)
                throw new InvalidDataException($"Choose a sheet with at most {MaxTiles:N0} tiles and no side longer than 4096 pixels.");
        }
        var (px, width, height) = Png.Read(path);
        int columns = width / 16, rows = height / 16;
        if (count is < 0 || count > columns * rows)
            throw new InvalidDataException("The tilesheet image is incomplete.");
        var tiles = new List<uint[]>();
        for (int i = 0; i < (count ?? columns * rows); i++)
        {
            var tile = new uint[256];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            {
                uint color = px[(i / columns * 16 + y) * width + i % columns * 16 + x];
                tile[y * 16 + x] = color >> 24 < 128 ? 0 : color;
            }
            tiles.Add(tile);
        }
        if (tiles.Count == 0) throw new InvalidDataException("The tilesheet contains no tiles.");
        return new(columns, rows, tiles);
    }

    internal PixelRect Clip(PixelRect rect) => rect.Intersect(new PixelRect(0, 0, Columns, Rows));

    internal int[,] Selection(PixelRect rect)
    {
        rect = Clip(rect);
        if (rect.Width <= 0 || rect.Height <= 0) throw new InvalidDataException("Choose a tile or drag a rectangle on the image first.");
        var result = new int[rect.Height, rect.Width];
        bool any = false;
        for (int y = 0; y < rect.Height; y++) for (int x = 0; x < rect.Width; x++)
        {
            int i = (rect.Y + y) * Columns + rect.X + x;
            result[y,x] = i < Tiles.Count ? i : -1;
            any |= i < Tiles.Count;
        }
        if (!any) throw new InvalidDataException("Choose a tile inside the image.");
        return result;
    }

    internal Picture Preview(PixelRect? selection = null)
    {
        var rect = selection ?? new PixelRect(0, 0, Columns, Rows);
        var p = new Picture(rect.Width * 16, rect.Height * 16);
        for (int y = 0; y < p.Height; y++) for (int x = 0; x < p.Width; x++)
        {
            int i = (rect.Y + y / 16) * Columns + rect.X + x / 16;
            uint color = i < Tiles.Count ? Tiles[i][y % 16 * 16 + x % 16] : 0;
            if (color >> 24 < 128) color = ((x / 8) ^ (y / 8)) % 2 == 0 ? 0xff2e1f29u : 0xff46313du;
            int at = (y * p.Width + x) * 4;
            p.Bgra[at] = (byte)(color >> 16); p.Bgra[at+1] = (byte)(color >> 8);
            p.Bgra[at+2] = (byte)color; p.Bgra[at+3] = 255;
        }
        return p;
    }
}
