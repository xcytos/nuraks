using System.Runtime.InteropServices;

namespace NurAks.Wallpaper.Utils;

/// <summary>
/// Standalone BMP (32bpp BGRA, top-down) file writer.
/// Extracted from DesktopWallpaperService for testability — can be unit-tested
/// without COM interop or a Windows desktop session.
///
/// Evidence: DesktopWallpaperService.cs:55 — original BMP writing logic
/// </summary>
public static class BmpExporter
{
    /// <summary>
    /// Write BGRA8 pixel data as a 32bpp uncompressed BMP file (top-down).
    /// Windows expects bottom-up BMPs for wallpapers, so height is written as negative.
    /// </summary>
    public static void SaveBmp(string path, byte[] pixels, int width, int height)
    {
        int stride = width * 4; // 32bpp BGRA
        int pixelDataSize = stride * height;

        const int fileHeaderSize = 14;
        const int infoHeaderSize = 40;
        int fileSize = fileHeaderSize + infoHeaderSize + pixelDataSize;

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var bw = new BinaryWriter(fs);

        // BMP File Header (14 bytes)
        bw.Write((ushort)0x4D42);         // "BM" signature
        bw.Write(fileSize);               // Total file size
        bw.Write((ushort)0);              // Reserved
        bw.Write((ushort)0);              // Reserved
        bw.Write(fileHeaderSize + infoHeaderSize); // Pixel data offset

        // DIB Header — BITMAPINFOHEADER (40 bytes)
        bw.Write(infoHeaderSize);          // Header size
        bw.Write(width);                   // Image width
        bw.Write(-height);                 // Height (negative = top-down)
        bw.Write((ushort)1);               // Color planes (must be 1)
        bw.Write((ushort)32);              // Bits per pixel (32 = BGRA)
        bw.Write(0);                       // Compression (BI_RGB = 0)
        bw.Write(pixelDataSize);           // Image size
        bw.Write(0);                       // X pixels per meter
        bw.Write(0);                       // Y pixels per meter
        bw.Write(0);                       // Colors in palette (0 = default)
        bw.Write(0);                       // Important colors (0 = all)

        // Pixel data (BGRA)
        bw.Write(pixels);
    }

    /// <summary>
    /// Validate that a BMP file was written correctly by checking the header.
    /// </summary>
    public static bool ValidateBmp(string path, int expectedWidth, int expectedHeight)
    {
        if (!File.Exists(path)) return false;

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var br = new BinaryReader(fs);

        // Check BMP signature
        ushort signature = br.ReadUInt16();
        if (signature != 0x4D42) return false;

        // Skip file size (4), reserved (4), data offset (4) = 12 bytes
        br.ReadUInt32(); // file size
        br.ReadUInt16(); // reserved
        br.ReadUInt16(); // reserved
        uint dataOffset = br.ReadUInt32();

        // Check DIB header
        uint dibHeaderSize = br.ReadUInt32();
        if (dibHeaderSize != 40) return false;

        int width = br.ReadInt32();
        int height = br.ReadInt32(); // negative for top-down

        if (width != expectedWidth) return false;
        if (height != -expectedHeight) return false; // stored as negative for top-down

        // Check bits per pixel
        br.ReadUInt16(); // planes
        ushort bpp = br.ReadUInt16();
        if (bpp != 32) return false;

        // Check file size
        long fileSize = fs.Length;
        int expectedSize = 14 + 40 + expectedWidth * expectedHeight * 4;
        return fileSize == expectedSize;
    }
}
