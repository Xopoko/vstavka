using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Vstavka.Core;

namespace Vstavka.Platform.Windows;

[SupportedOSPlatform("windows")]
internal sealed class WindowsClipboardImages : IWindowsClipboardImages
{
    private const int DibV5HeaderSize = 124;
    private const uint Srgb = 0x73524742;

    internal static byte[] RestoreLegacyWpfPng(byte[] png)
    {
        if (!ClipboardImageLimits.FitsPngDimensions(png) || png[24] != 8 || png[25] != 6)
            return png;

        // The WPF bitmap capture encoded 8-bit RGBA and wrote these chunks before the image data.
        ReadOnlySpan<byte> chunks = png.AsSpan(33);
        if (!SkipPngChunk(ref chunks, "sRGB"u8, 1) || !SkipPngChunk(ref chunks, "gAMA"u8, 4) ||
            !SkipPngChunk(ref chunks, "pHYs"u8, 9) || chunks.Length < 8 || !chunks[4..8].SequenceEqual("IDAT"u8))
            return png;

        try
        {
            using var stream = new MemoryStream(png, writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return image is Bitmap bitmap && MakeOpaqueIfAlphaIsMissing(bitmap) ? SavePng(bitmap) ?? png : png;
        }
        catch (Exception error) when (error is ArgumentException or ExternalException or IOException or OutOfMemoryException)
        {
            return png;
        }
    }

    private static bool SkipPngChunk(ref ReadOnlySpan<byte> png, ReadOnlySpan<byte> type, int dataLength)
    {
        var chunkLength = dataLength + 12;
        if (png.Length < chunkLength || BinaryPrimitives.ReadInt32BigEndian(png) != dataLength || !png[4..8].SequenceEqual(type))
            return false;
        png = png[chunkLength..];
        return true;
    }

    private static bool MakeOpaqueIfAlphaIsMissing(Bitmap bitmap)
    {
        var bounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(bounds, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        try
        {
            var row = new int[bitmap.Width];
            var hasColor = false;
            for (var y = 0; y < bitmap.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                foreach (var pixel in row)
                {
                    if ((uint)pixel >> 24 != 0)
                        return false;
                    hasColor |= pixel != 0;
                }
            }
            if (!hasColor)
                return false;

            for (var y = 0; y < bitmap.Height; y++)
            {
                var address = data.Scan0 + y * data.Stride;
                Marshal.Copy(address, row, 0, row.Length);
                for (var x = 0; x < row.Length; x++)
                    row[x] |= unchecked((int)0xFF000000);
                Marshal.Copy(row, 0, address, row.Length);
            }
            return true;
        }
        finally { bitmap.UnlockBits(data); }
    }

    public byte[]? CapturePng(ClipboardFormat format, byte[] bytes)
    {
        if (format == ClipboardFormat.Png)
        {
            if (!ClipboardImageLimits.FitsPngDimensions(bytes))
                return null;
            using var stream = new MemoryStream(bytes, writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return SavePng(image);
        }

        if (DibLayout.Parse(bytes) is not { } layout)
            return null;
        if (layout.HasBgraAlpha)
        {
            // Keep the straight alpha in the packed DIB. The generic BMP decoder can discard it.
            var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                var stride = layout.Width * 4;
                var firstRow = layout.TopDown ? layout.PixelOffset : layout.PixelOffset + stride * (layout.Height - 1);
                using var bitmap = new Bitmap(layout.Width, layout.Height, layout.TopDown ? stride : -stride,
                    PixelFormat.Format32bppArgb, pin.AddrOfPinnedObject() + firstRow);
                return SavePng(bitmap);
            }
            finally { pin.Free(); }
        }

        const int fileHeaderSize = 14;
        var bmpBytes = new byte[fileHeaderSize + bytes.Length];
        "BM"u8.CopyTo(bmpBytes);
        BinaryPrimitives.WriteInt32LittleEndian(bmpBytes.AsSpan(2), bmpBytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmpBytes.AsSpan(10), fileHeaderSize + layout.PixelOffset);
        bytes.CopyTo(bmpBytes, fileHeaderSize);
        if (layout.HeaderSize >= 108)
        {
            // A DIB can reference an external color profile. Clipboard conversion must stay in memory.
            var colorSpace = bmpBytes.AsSpan(fileHeaderSize + 56);
            var profileType = BinaryPrimitives.ReadUInt32LittleEndian(colorSpace);
            if (profileType is 0x4C494E4B or 0x4D424544) // PROFILE_LINKED, PROFILE_EMBEDDED
            {
                BinaryPrimitives.WriteUInt32LittleEndian(colorSpace, Srgb);
                if (layout.HeaderSize == DibV5HeaderSize)
                    bmpBytes.AsSpan(fileHeaderSize + 112, 8).Clear();
            }
        }
        using var bmpStream = new MemoryStream(bmpBytes, writable: false);
        using var decoded = Image.FromStream(bmpStream, useEmbeddedColorManagement: false, validateImageData: true);
        return SavePng(decoded);
    }

    public byte[] CreateDibV5(byte[] png)
    {
        if (!ClipboardImageLimits.FitsPngDimensions(png))
            throw new ArgumentException("The clipboard image has invalid or unsupported dimensions.", nameof(png));
        using var stream = new MemoryStream(png, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
        if (image is not Bitmap bitmap)
            throw new ArgumentException("The clipboard image is not a bitmap.", nameof(png));
        var width = image.Width;
        var height = image.Height;
        if (!DibLayout.ValidDimensions(width, height))
            throw new ArgumentException("The clipboard image has invalid or unsupported dimensions.", nameof(png));
        var bounds = new Rectangle(0, 0, width, height);

        var stride = width * 4;
        var dib = new byte[DibV5HeaderSize + stride * height];
        BinaryPrimitives.WriteInt32LittleEndian(dib, DibV5HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), -height);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(dib.AsSpan(14), 32);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(16), 3); // BI_BITFIELDS
        BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(20), stride * height);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(40), 0x00FF0000);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(44), 0x0000FF00);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(48), 0x000000FF);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(52), 0xFF000000);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(56), Srgb);
        BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(108), 4); // LCS_GM_IMAGES

        var data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (var row = 0; row < height; row++)
                Marshal.Copy(data.Scan0 + row * data.Stride, dib, DibV5HeaderSize + row * stride, stride);
        }
        finally { bitmap.UnlockBits(data); }
        return dib;
    }

    private static byte[]? SavePng(Image image)
    {
        if (!DibLayout.ValidDimensions(image.Width, image.Height))
            return null;
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        return stream.Length <= HistoryStore.MaxImageBytes ? stream.ToArray() : null;
    }
}

internal readonly record struct DibLayout(int HeaderSize, int Width, int Height, int PixelOffset, bool TopDown, bool HasBgraAlpha)
{
    internal static bool ValidDimensions(int width, int height) =>
        ClipboardImageLimits.FitsPixelLimit(width, Math.Abs((long)height));

    internal static DibLayout? Parse(ReadOnlySpan<byte> dib)
    {
        if (dib.Length < 12)
            return null;
        var headerSize = BinaryPrimitives.ReadInt32LittleEndian(dib);
        if (headerSize is not (12 or 40 or 52 or 56 or 108 or 124) || dib.Length < headerSize)
            return null;
        var core = headerSize == 12;
        var width = core ? BinaryPrimitives.ReadUInt16LittleEndian(dib[4..]) : BinaryPrimitives.ReadInt32LittleEndian(dib[4..]);
        var signedHeight = core ? BinaryPrimitives.ReadUInt16LittleEndian(dib[6..]) : BinaryPrimitives.ReadInt32LittleEndian(dib[8..]);
        var planes = BinaryPrimitives.ReadUInt16LittleEndian(dib[(core ? 8 : 12)..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(dib[(core ? 10 : 14)..]);
        if (!ValidDimensions(width, signedHeight) || planes != 1 || bits is not (1 or 4 or 8 or 16 or 24 or 32))
            return null;

        var compression = core ? 0u : BinaryPrimitives.ReadUInt32LittleEndian(dib[16..]);
        var height = Math.Abs(signedHeight);
        if (compression is not (0 or 1 or 2 or 3 or 6))
            return null;
        var maskBytes = headerSize == 40 ? compression switch { 3 => 12, 6 => 16, _ => 0 } : 0;
        var colors = core ? 0u : BinaryPrimitives.ReadUInt32LittleEndian(dib[32..]);
        if (colors == 0 && bits <= 8)
            colors = 1u << bits;
        var pixelOffset = headerSize + maskBytes + (long)colors * (core ? 3 : 4);
        if (pixelOffset >= dib.Length)
            return null;
        if (compression is 0 or 3 or 6)
        {
            var stride = ((long)width * bits + 31) / 32 * 4;
            if (stride * height > dib.Length - pixelOffset)
                return null;
        }
        var hasAlpha = bits == 32 && compression is 3 or 6 && (headerSize >= 56 || maskBytes == 16) &&
            BinaryPrimitives.ReadUInt32LittleEndian(dib[40..]) == 0x00FF0000 &&
            BinaryPrimitives.ReadUInt32LittleEndian(dib[44..]) == 0x0000FF00 &&
            BinaryPrimitives.ReadUInt32LittleEndian(dib[48..]) == 0x000000FF &&
            BinaryPrimitives.ReadUInt32LittleEndian(dib[52..]) == 0xFF000000;
        return new DibLayout(headerSize, width, height, (int)pixelOffset, signedHeight < 0, hasAlpha);
    }
}
