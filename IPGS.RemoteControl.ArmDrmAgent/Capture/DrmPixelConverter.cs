using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using static IPGS.RemoteControl.ArmDrmAgent.Interop.LibDrmInterop;

namespace IPGS.RemoteControl.ArmDrmAgent.Capture;

internal enum DrmBlendMode
{
    PreMultiplied = 0,
    Coverage      = 1,
    None          = 2,
}

internal enum DrmYuvColorEncoding
{
    Bt601 = 0,
    Bt709 = 1,
}

internal enum DrmYuvColorRange
{
    Limited = 0,
    Full    = 1,
}

/// <summary>
/// Pure pixel converter chuyển các định dạng DRM FourCC (<c>AR24</c>, <c>XR24</c>, <c>AB24</c>, <c>XB24</c>, <c>RG16</c>,
/// <c>NV12</c>, <c>NV21</c>) sang <c>BGRA8888</c> (4 bytes/pixel, không stride padding) vào buffer tái sử dụng —
/// triệt tiêu rác LOH (G009) và hỗ trợ crop/scale/alpha compositing đa lớp bằng integer fixed-point.
/// </summary>
internal static unsafe class DrmPixelConverter
{
    public static bool IsSupportedFormat(uint fourcc) =>
        IsSinglePlaneRgbFormat(fourcc) || IsYuvSemiPlanarFormat(fourcc);

    public static bool IsSinglePlaneRgbFormat(uint fourcc) => fourcc is
        DRM_FORMAT_ARGB8888 or
        DRM_FORMAT_XRGB8888 or
        DRM_FORMAT_ABGR8888 or
        DRM_FORMAT_XBGR8888 or
        DRM_FORMAT_RGB565;

    public static bool IsYuvSemiPlanarFormat(uint fourcc) => fourcc is
        DRM_FORMAT_NV12 or
        DRM_FORMAT_NV21;

    public static int BytesPerPixel(uint fourcc) => fourcc == DRM_FORMAT_RGB565 ? 2 : 4;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int ScalePlaneAlpha(uint planeAlpha) =>
        (int)((Math.Min(planeAlpha, 65535u) * 255u + 32767u) / 65535u);

    internal static bool CoversScreenOpaquely(
        int crtcX, int crtcY, int crtcW, int crtcH,
        int screenW, int screenH,
        uint fourcc, DrmBlendMode blendMode, uint planeAlpha)
    {
        if (ScalePlaneAlpha(planeAlpha) != 255) return false;
        if (crtcX > 0 || crtcY > 0 || crtcW <= 0 || crtcH <= 0 || screenW <= 0 || screenH <= 0) return false;
        if ((long)crtcX + crtcW < screenW || (long)crtcY + crtcH < screenH) return false;

        return IsYuvSemiPlanarFormat(fourcc) ||
               fourcc is DRM_FORMAT_XRGB8888 or DRM_FORMAT_XBGR8888 or DRM_FORMAT_RGB565 ||
               (fourcc is DRM_FORMAT_ARGB8888 or DRM_FORMAT_ABGR8888 && blendMode == DrmBlendMode.None);
    }

    internal static bool TryComputeDestinationClipAndSourceRowRange(
        int fbWidth, int fbHeight,
        ulong srcX16, ulong srcY16, ulong srcW16, ulong srcH16,
        int crtcX, int crtcY, int crtcW, int crtcH,
        int screenW, int screenH,
        out int dstX0, out int dstY0, out int dstX1, out int dstY1,
        out int minSy, out int maxSy)
    {
        dstX0 = dstY0 = dstX1 = dstY1 = minSy = maxSy = 0;

        if (fbWidth <= 0 || fbHeight <= 0 || screenW <= 0 || screenH <= 0 ||
            crtcW <= 0 || crtcH <= 0 || srcW16 == 0 || srcH16 == 0)
            return false;

        dstX0 = Math.Max(0, crtcX);
        dstY0 = Math.Max(0, crtcY);
        dstX1 = (int)Math.Min(screenW, (long)crtcX + crtcW);
        dstY1 = (int)Math.Min(screenH, (long)crtcY + crtcH);
        if (dstX0 >= dstX1 || dstY0 >= dstY1) return false;

        var clampedSrcY16 = (long)Math.Min(srcY16, 0xFFFF_FFFFUL);
        var clampedSrcH16 = (long)Math.Min(srcH16, 0xFFFF_FFFFUL);

        var syFirst = ComputeSourceY(clampedSrcY16, clampedSrcH16, crtcY, crtcH, dstY0, fbHeight);
        var syLast = ComputeSourceY(clampedSrcY16, clampedSrcH16, crtcY, crtcH, dstY1 - 1, fbHeight);
        minSy = Math.Min(syFirst, syLast);
        maxSy = Math.Max(syFirst, syLast);
        return true;
    }

    /// <summary>
    /// Sao chép dải hàng nguồn <c>[minSy..maxSy]</c> từ vùng DMA-BUF Uncached/Write-Combined sang
    /// <paramref name="stagingBuffer"/> cached để đóng <c>primeFd</c>/<c>mmap</c> sớm và xử lý pixel trên RAM L1/L2.
    /// Giữ nguyên chỉ số hàng <c>y * stagedPitch</c> khi <paramref name="minSy"/> &gt; 0 để khớp kiểm tra biên của
    /// <see cref="CompositePlaneToBgra8888"/> với <c>stagedOffset = 0</c>.
    /// </summary>
    internal static bool CopyMappedRowsToStaging(
        byte* srcBase,
        int srcMappedLen,
        int srcPitch,
        int srcOffset,
        int fbHeight,
        int minRowBytes,
        int minSy,
        int maxSy,
        ref byte[] stagingBuffer,
        out int stagedPitch,
        out int stagedLen)
    {
        stagedPitch = 0;
        stagedLen = 0;

        if (srcBase is null || fbHeight <= 0 || srcPitch <= 0 || srcOffset < 0 ||
            minRowBytes <= 0 || srcPitch < minRowBytes ||
            minSy < 0 || maxSy < minSy || maxSy >= fbHeight)
            return false;

        var reqSrc = (long)srcOffset + (long)(fbHeight - 1) * srcPitch + minRowBytes;
        if (srcMappedLen < reqSrc) return false;

        // Padding nhỏ (<= 256 byte, vd RV1126B NV12 pitch=832 với width=800) giữ nguyên stride để copy 1 lần Buffer.MemoryCopy.
        stagedPitch = (srcPitch <= minRowBytes + 256) ? srcPitch : minRowBytes;
        var reqStageLong = (long)(fbHeight - 1) * stagedPitch + minRowBytes;
        if (reqStageLong <= 0 || reqStageLong > int.MaxValue)
        {
            stagedPitch = 0;
            return false;
        }

        stagedLen = (int)reqStageLong;
        if (stagingBuffer is null || stagingBuffer.Length < stagedLen)
            stagingBuffer = GC.AllocateUninitializedArray<byte>(stagedLen);

        fixed (byte* pDst = stagingBuffer)
        {
            if (stagedPitch == srcPitch)
            {
                var copyBytes = (long)(maxSy - minSy) * srcPitch + minRowBytes;
                Buffer.MemoryCopy(
                    srcBase + srcOffset + (long)minSy * srcPitch,
                    pDst + (long)minSy * stagedPitch,
                    copyBytes,
                    copyBytes);
            }
            else
            {
                for (var y = minSy; y <= maxSy; y++)
                {
                    Buffer.MemoryCopy(
                        srcBase + srcOffset + (long)y * srcPitch,
                        pDst + (long)y * stagedPitch,
                        minRowBytes,
                        minRowBytes);
                }
            }
        }

        return true;
    }

    public static bool ClearToOpaqueBlack(byte[] dst, int width, int height)
    {
        if (dst is null || width <= 0 || height <= 0) return false;
        var neededLong = (long)width * height * 4;
        if (neededLong > int.MaxValue || dst.Length < neededLong) return false;

        MemoryMarshal.Cast<byte, uint>(dst.AsSpan(0, (int)neededLong)).Fill(0xFF000000u);
        return true;
    }

    public static bool ConvertToBgra8888(
        ReadOnlySpan<byte> src,
        int width,
        int height,
        int srcPitch,
        int srcOffset,
        uint fourcc,
        byte[] dst)
    {
        if (src.IsEmpty) return false;
        fixed (byte* pSrc = src)
        {
            return ConvertToBgra8888(pSrc, src.Length, width, height, srcPitch, srcOffset, fourcc, dst);
        }
    }

    public static bool ConvertToBgra8888(
        byte* srcBase,
        int srcMappedLen,
        int width,
        int height,
        int srcPitch,
        int srcOffset,
        uint fourcc,
        byte[] dst)
    {
        if (srcBase is null || width <= 0 || height <= 0 || srcOffset < 0 || !IsSinglePlaneRgbFormat(fourcc))
            return false;

        var srcBpp = BytesPerPixel(fourcc);
        var minSrcRow = (long)width * srcBpp;
        if (srcPitch < minSrcRow) return false;

        var requiredSrc = (long)srcOffset + (long)(height - 1) * srcPitch + minSrcRow;
        if (srcMappedLen < requiredSrc) return false;

        var dstRowBytesLong = (long)width * 4;
        var requiredDst = dstRowBytesLong * height;
        if (dst is null || requiredDst > int.MaxValue || dst.Length < requiredDst) return false;
        var dstRowBytes = (int)dstRowBytesLong;

        fixed (byte* pDstBase = dst)
        {
            var srcOrigin = srcBase + srcOffset;

            switch (fourcc)
            {
                case DRM_FORMAT_ARGB8888:
                case DRM_FORMAT_XRGB8888:
                    CopyBgraRows(srcOrigin, srcPitch, pDstBase, dstRowBytes, width, height);
                    return true;

                case DRM_FORMAT_ABGR8888:
                case DRM_FORMAT_XBGR8888:
                    ConvertAbgrRows(srcOrigin, srcPitch, pDstBase, dstRowBytes, width, height);
                    return true;

                case DRM_FORMAT_RGB565:
                    ConvertRgb565Rows(srcOrigin, srcPitch, pDstBase, dstRowBytes, width, height);
                    return true;

                default:
                    return false;
            }
        }
    }

    public static bool ConvertNv12ToBgra8888(
        ReadOnlySpan<byte> src,
        int width,
        int height,
        int yPitch,
        int yOffset,
        int uvPitch,
        int uvOffset,
        uint fourcc,
        byte[] dst,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited)
    {
        if (src.IsEmpty || !IsYuvSemiPlanarFormat(fourcc)) return false;
        fixed (byte* pSrc = src)
        {
            return CompositePlaneToBgra8888(
                pSrc, src.Length, yPitch, yOffset,
                pSrc, src.Length, uvPitch, uvOffset,
                width, height, fourcc,
                0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height,
                dst, width, height,
                DrmBlendMode.None, 65535u, colorEncoding, colorRange);
        }
    }

    public static bool ConvertNv12ToBgra8888(
        ReadOnlySpan<byte> yPlane,
        int yPitch,
        int yOffset,
        ReadOnlySpan<byte> uvPlane,
        int uvPitch,
        int uvOffset,
        int width,
        int height,
        uint fourcc,
        byte[] dst,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited)
    {
        if (yPlane.IsEmpty || uvPlane.IsEmpty || !IsYuvSemiPlanarFormat(fourcc)) return false;
        fixed (byte* pY = yPlane)
        fixed (byte* pUv = uvPlane)
        {
            return CompositePlaneToBgra8888(
                pY, yPlane.Length, yPitch, yOffset,
                pUv, uvPlane.Length, uvPitch, uvOffset,
                width, height, fourcc,
                0UL, 0UL, (ulong)width << 16, (ulong)height << 16,
                0, 0, width, height,
                dst, width, height,
                DrmBlendMode.None, 65535u, colorEncoding, colorRange);
        }
    }

    public static bool CompositePlaneToBgra8888(
        ReadOnlySpan<byte> plane0,
        int pitch0,
        int offset0,
        ReadOnlySpan<byte> plane1,
        int pitch1,
        int offset1,
        int fbWidth,
        int fbHeight,
        uint fourcc,
        ulong srcX16,
        ulong srcY16,
        ulong srcW16,
        ulong srcH16,
        int crtcX,
        int crtcY,
        int crtcW,
        int crtcH,
        byte[] dst,
        int screenW,
        int screenH,
        DrmBlendMode blendMode = DrmBlendMode.PreMultiplied,
        uint planeAlpha = 65535u,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited) =>
        CompositePlaneToBgra8888Core(
            plane0, pitch0, offset0,
            plane1, pitch1, offset1,
            fbWidth, fbHeight, fourcc,
            srcX16, srcY16, srcW16, srcH16,
            crtcX, crtcY, crtcW, crtcH,
            dst, screenW, screenH,
            blendMode, planeAlpha, colorEncoding, colorRange,
            allowFastPath: true);

    internal static bool CompositePlaneToBgra8888Core(
        ReadOnlySpan<byte> plane0,
        int pitch0,
        int offset0,
        ReadOnlySpan<byte> plane1,
        int pitch1,
        int offset1,
        int fbWidth,
        int fbHeight,
        uint fourcc,
        ulong srcX16,
        ulong srcY16,
        ulong srcW16,
        ulong srcH16,
        int crtcX,
        int crtcY,
        int crtcW,
        int crtcH,
        byte[] dst,
        int screenW,
        int screenH,
        DrmBlendMode blendMode = DrmBlendMode.PreMultiplied,
        uint planeAlpha = 65535u,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited,
        bool allowFastPath = true)
    {
        if (plane0.IsEmpty) return false;
        fixed (byte* p0 = plane0)
        fixed (byte* p1 = plane1)
        {
            return CompositePlaneToBgra8888Core(
                p0, plane0.Length, pitch0, offset0,
                plane1.IsEmpty ? null : p1, plane1.Length, pitch1, offset1,
                fbWidth, fbHeight, fourcc,
                srcX16, srcY16, srcW16, srcH16,
                crtcX, crtcY, crtcW, crtcH,
                dst, screenW, screenH,
                blendMode, planeAlpha, colorEncoding, colorRange,
                allowFastPath);
        }
    }

    public static bool CompositePlaneToBgra8888(
        byte* plane0Base,
        int plane0MappedLen,
        int pitch0,
        int offset0,
        byte* plane1Base,
        int plane1MappedLen,
        int pitch1,
        int offset1,
        int fbWidth,
        int fbHeight,
        uint fourcc,
        ulong srcX16,
        ulong srcY16,
        ulong srcW16,
        ulong srcH16,
        int crtcX,
        int crtcY,
        int crtcW,
        int crtcH,
        byte[] dst,
        int screenW,
        int screenH,
        DrmBlendMode blendMode = DrmBlendMode.PreMultiplied,
        uint planeAlpha = 65535u,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited) =>
        CompositePlaneToBgra8888Core(
            plane0Base, plane0MappedLen, pitch0, offset0,
            plane1Base, plane1MappedLen, pitch1, offset1,
            fbWidth, fbHeight, fourcc,
            srcX16, srcY16, srcW16, srcH16,
            crtcX, crtcY, crtcW, crtcH,
            dst, screenW, screenH,
            blendMode, planeAlpha, colorEncoding, colorRange,
            allowFastPath: true);

    internal static bool CompositePlaneToBgra8888Core(
        byte* plane0Base,
        int plane0MappedLen,
        int pitch0,
        int offset0,
        byte* plane1Base,
        int plane1MappedLen,
        int pitch1,
        int offset1,
        int fbWidth,
        int fbHeight,
        uint fourcc,
        ulong srcX16,
        ulong srcY16,
        ulong srcW16,
        ulong srcH16,
        int crtcX,
        int crtcY,
        int crtcW,
        int crtcH,
        byte[] dst,
        int screenW,
        int screenH,
        DrmBlendMode blendMode = DrmBlendMode.PreMultiplied,
        uint planeAlpha = 65535u,
        DrmYuvColorEncoding colorEncoding = DrmYuvColorEncoding.Bt601,
        DrmYuvColorRange colorRange = DrmYuvColorRange.Limited,
        bool allowFastPath = true)
    {
        if (plane0Base is null || fbWidth <= 0 || fbHeight <= 0 || pitch0 <= 0 || offset0 < 0)
            return false;
        if (screenW <= 0 || screenH <= 0 || crtcW <= 0 || crtcH <= 0 || srcW16 == 0 || srcH16 == 0)
            return false;

        var dstNeededLong = (long)screenW * screenH * 4;
        if (dst is null || dstNeededLong > int.MaxValue || dst.Length < dstNeededLong)
            return false;

        var isRgb = IsSinglePlaneRgbFormat(fourcc);
        var isYuv = IsYuvSemiPlanarFormat(fourcc);
        if (!isRgb && !isYuv) return false;

        if (isRgb)
        {
            var minSrcRow = (long)fbWidth * BytesPerPixel(fourcc);
            if (pitch0 < minSrcRow) return false;
            var req0 = (long)offset0 + (long)(fbHeight - 1) * pitch0 + minSrcRow;
            if (plane0MappedLen < req0) return false;
        }
        else
        {
            if (plane1Base is null || pitch1 <= 0 || offset1 < 0) return false;
            if (pitch0 < fbWidth) return false;
            var req0 = (long)offset0 + (long)(fbHeight - 1) * pitch0 + fbWidth;
            if (plane0MappedLen < req0) return false;

            var chromaH = ((long)fbHeight + 1) / 2;
            var minChromaRow = (((long)fbWidth + 1) / 2) * 2;
            if (pitch1 < minChromaRow) return false;
            var req1 = (long)offset1 + (chromaH - 1) * pitch1 + minChromaRow;
            if (plane1MappedLen < req1) return false;
        }

        var plA = ScalePlaneAlpha(planeAlpha);
        if (plA == 0) return true;

        var dstX0 = Math.Max(0, crtcX);
        var dstY0 = Math.Max(0, crtcY);
        var dstX1 = (int)Math.Min(screenW, (long)crtcX + crtcW);
        var dstY1 = (int)Math.Min(screenH, (long)crtcY + crtcH);
        if (dstX0 >= dstX1 || dstY0 >= dstY1) return true;

        var dstW = dstX1 - dstX0;
        var isUnscaled1To1 = allowFastPath &&
            srcX16 == 0UL &&
            srcY16 == 0UL &&
            srcW16 == ((ulong)fbWidth << 16) &&
            srcH16 == ((ulong)fbHeight << 16) &&
            crtcW == fbWidth &&
            crtcH == fbHeight;

        fixed (byte* pDstBase = dst)
        {
            var dstRowPixels = screenW;
            var pDstU32 = (uint*)pDstBase;

            if (isUnscaled1To1 && plA == 255)
            {
                var srcStartX = dstX0 - crtcX;
                var srcStartY = dstY0 - crtcY;

                if (isYuv)
                {
                    CompositeYuvRows1To1(
                        plane0Base + offset0, pitch0,
                        plane1Base + offset1, pitch1,
                        fourcc == DRM_FORMAT_NV21,
                        srcStartX, srcStartY,
                        dstX0, dstW, dstY0, dstY1,
                        pDstU32, dstRowPixels,
                        colorEncoding, colorRange);
                    return true;
                }

                if (BitConverter.IsLittleEndian &&
                    (fourcc == DRM_FORMAT_ARGB8888 || fourcc == DRM_FORMAT_XRGB8888))
                {
                    CompositeRgbRows1To1(
                        plane0Base + offset0, pitch0,
                        fourcc,
                        srcStartX, srcStartY,
                        dstX0, dstW, dstY0, dstY1,
                        pDstU32, dstRowPixels,
                        blendMode);
                    return true;
                }
            }

            // Giới hạn 16.16 an toàn trong vùng ulong -> long để tránh tràn số khi driver trả giá trị bất thường.
            var clampedSrcX16 = (long)Math.Min(srcX16, 0xFFFF_FFFFUL);
            var clampedSrcY16 = (long)Math.Min(srcY16, 0xFFFF_FFFFUL);
            var clampedSrcW16 = (long)Math.Min(srcW16, 0xFFFF_FFFFUL);
            var clampedSrcH16 = (long)Math.Min(srcH16, 0xFFFF_FFFFUL);

            Span<int> xMap = dstW <= 2048 ? stackalloc int[dstW] : new int[dstW];
            for (var i = 0; i < dstW; i++)
            {
                var dx = dstX0 + i;
                var sx = (int)((clampedSrcX16 + (((long)dx - crtcX) * clampedSrcW16) / crtcW) >> 16);
                xMap[i] = Math.Clamp(sx, 0, fbWidth - 1);
            }

            if (isYuv)
            {
                CompositeYuvRows(
                    plane0Base + offset0, pitch0,
                    plane1Base + offset1, pitch1,
                    fbHeight, fourcc == DRM_FORMAT_NV21,
                    clampedSrcY16, clampedSrcH16, crtcY, crtcH,
                    dstX0, dstW, dstY0, dstY1,
                    xMap, pDstU32, dstRowPixels,
                    plA, colorEncoding, colorRange);
                return true;
            }

            CompositeRgbRows(
                plane0Base + offset0, pitch0,
                fbHeight, fourcc,
                clampedSrcY16, clampedSrcH16, crtcY, crtcH,
                dstX0, dstW, dstY0, dstY1,
                xMap, pDstU32, dstRowPixels,
                blendMode, plA);
            return true;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ComputeSourceY(
        long clampedSrcY16,
        long clampedSrcH16,
        int crtcY,
        int crtcH,
        int dy,
        int fbHeight)
    {
        var sy = (int)((clampedSrcY16 + (((long)dy - crtcY) * clampedSrcH16) / crtcH) >> 16);
        return Math.Clamp(sy, 0, fbHeight - 1);
    }

    private static void GetYuvCoefficients(
        DrmYuvColorEncoding colorEncoding,
        DrmYuvColorRange colorRange,
        out int yBias,
        out int yC,
        out int rV,
        out int gU,
        out int gV,
        out int bU)
    {
        var isFull = colorRange == DrmYuvColorRange.Full;
        yBias = isFull ? 0 : 16;

        if (colorEncoding == DrmYuvColorEncoding.Bt709)
        {
            if (isFull) { yC = 1024; rV = 1613; gU = 192; gV = 479; bU = 1900; }
            else        { yC = 1192; rV = 1836; gU = 218; gV = 546; bU = 2163; }
        }
        else
        {
            if (isFull) { yC = 1024; rV = 1436; gU = 352; gV = 731; bU = 1815; }
            else        { yC = 1192; rV = 1634; gU = 401; gV = 832; bU = 2066; }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint ConvertYuvSinglePixel(
        byte yByte, byte dByte, byte eByte,
        int yBias, int yC, int rV, int gU, int gV, int bU)
    {
        var d = dByte - 128;
        var e = eByte - 128;
        var yTerm = yC * (yByte - yBias) + 512;
        var r = ClampToByte((yTerm + rV * e) >> 10);
        var g = ClampToByte((yTerm - gU * d - gV * e) >> 10);
        var b = ClampToByte((yTerm + bU * d) >> 10);
        return PackOpaqueBgra(b, g, r);
    }

    private static void CompositeYuvRows1To1(
        byte* yOrigin,
        int yPitch,
        byte* uvOrigin,
        int uvPitch,
        bool isNv21,
        int srcStartX,
        int srcStartY,
        int dstX0,
        int dstW,
        int dstY0,
        int dstY1,
        uint* pDstU32,
        int dstRowPixels,
        DrmYuvColorEncoding colorEncoding,
        DrmYuvColorRange colorRange)
    {
        GetYuvCoefficients(colorEncoding, colorRange,
            out var yBias, out var yC, out var rV, out var gU, out var gV, out var bU);

        var uOff = isNv21 ? 1 : 0;
        var vOff = 1 - uOff;

        var useNeon = AdvSimd.Arm64.IsSupported && BitConverter.IsLittleEndian;
        var v128 = Vector64.Create((short)128);
        var vyBias128 = Vector128.Create((short)yBias);
        var vyC128 = Vector128.Create((short)yC);
        var vyC64 = vyC128.GetLower();
        var vrV = Vector64.Create((short)rV);
        var vgU = Vector64.Create((short)gU);
        var vgV = Vector64.Create((short)gV);
        var vbU = Vector64.Create((short)bU);
        var v512 = Vector128.Create(512);
        var vAlpha255 = Vector64.Create((byte)255);

        for (var dy = dstY0; dy < dstY1; dy++)
        {
            var sy = srcStartY + (dy - dstY0);
            var yRow = yOrigin + (long)sy * yPitch;
            var uvRow = uvOrigin + (long)(sy >> 1) * uvPitch;
            var dRow = pDstU32 + (long)dy * dstRowPixels + dstX0;

            var i = 0;
            var sx = srcStartX;

            if ((sx & 1) != 0 && i < dstW)
            {
                var uvIdx = (sx >> 1) * 2;
                dRow[i] = ConvertYuvSinglePixel(
                    yRow[sx], uvRow[uvIdx + uOff], uvRow[uvIdx + vOff],
                    yBias, yC, rV, gU, gV, bU);
                i++;
                sx++;
            }

            if (useNeon)
            {
                for (; i + 7 < dstW; i += 8, sx += 8)
                {
                    var yBytes = AdvSimd.LoadVector64(yRow + sx);
                    var ySub = AdvSimd.Subtract(
                        AdvSimd.ZeroExtendWideningLower(yBytes).AsInt16(),
                        vyBias128);
                    var yTermLo = AdvSimd.Add(AdvSimd.MultiplyWideningLower(ySub.GetLower(), vyC64), v512);
                    var yTermHi = AdvSimd.Add(AdvSimd.MultiplyWideningUpper(ySub, vyC128), v512);

                    // Sau khi căn lề lẻ đầu hàng, sx luôn chẵn nên (sx >> 1) * 2 == sx.
                    var uvBytes = AdvSimd.LoadVector64(uvRow + sx);
                    var evenBytes = AdvSimd.Arm64.UnzipEven(uvBytes, uvBytes);
                    var oddBytes = AdvSimd.Arm64.UnzipOdd(uvBytes, uvBytes);
                    var dBytes = isNv21 ? oddBytes : evenBytes;
                    var eBytes = isNv21 ? evenBytes : oddBytes;

                    var d4 = AdvSimd.Subtract(AdvSimd.ZeroExtendWideningLower(dBytes).AsInt16().GetLower(), v128);
                    var e4 = AdvSimd.Subtract(AdvSimd.ZeroExtendWideningLower(eBytes).AsInt16().GetLower(), v128);

                    var rOff4 = AdvSimd.MultiplyWideningLower(e4, vrV);
                    var bOff4 = AdvSimd.MultiplyWideningLower(d4, vbU);
                    var gOff4 = AdvSimd.Negate(AdvSimd.Add(
                        AdvSimd.MultiplyWideningLower(d4, vgU),
                        AdvSimd.MultiplyWideningLower(e4, vgV)));

                    var rLo = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermLo, AdvSimd.Arm64.ZipLow(rOff4, rOff4)), 10);
                    var rHi = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermHi, AdvSimd.Arm64.ZipHigh(rOff4, rOff4)), 10);
                    var gLo = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermLo, AdvSimd.Arm64.ZipLow(gOff4, gOff4)), 10);
                    var gHi = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermHi, AdvSimd.Arm64.ZipHigh(gOff4, gOff4)), 10);
                    var bLo = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermLo, AdvSimd.Arm64.ZipLow(bOff4, bOff4)), 10);
                    var bHi = AdvSimd.ShiftRightArithmetic(AdvSimd.Add(yTermHi, AdvSimd.Arm64.ZipHigh(bOff4, bOff4)), 10);

                    var r8 = AdvSimd.ExtractNarrowingSaturateUnsignedLower(
                        AdvSimd.ExtractNarrowingSaturateUpper(AdvSimd.ExtractNarrowingSaturateLower(rLo), rHi));
                    var g8 = AdvSimd.ExtractNarrowingSaturateUnsignedLower(
                        AdvSimd.ExtractNarrowingSaturateUpper(AdvSimd.ExtractNarrowingSaturateLower(gLo), gHi));
                    var b8 = AdvSimd.ExtractNarrowingSaturateUnsignedLower(
                        AdvSimd.ExtractNarrowingSaturateUpper(AdvSimd.ExtractNarrowingSaturateLower(bLo), bHi));

                    var bgLo = AdvSimd.Arm64.ZipLow(b8, g8);
                    var bgHi = AdvSimd.Arm64.ZipHigh(b8, g8);
                    var raLo = AdvSimd.Arm64.ZipLow(r8, vAlpha255);
                    var raHi = AdvSimd.Arm64.ZipHigh(r8, vAlpha255);

                    var px01 = AdvSimd.Arm64.ZipLow(bgLo.AsUInt16(), raLo.AsUInt16()).AsByte();
                    var px23 = AdvSimd.Arm64.ZipHigh(bgLo.AsUInt16(), raLo.AsUInt16()).AsByte();
                    var px45 = AdvSimd.Arm64.ZipLow(bgHi.AsUInt16(), raHi.AsUInt16()).AsByte();
                    var px67 = AdvSimd.Arm64.ZipHigh(bgHi.AsUInt16(), raHi.AsUInt16()).AsByte();

                    AdvSimd.Store((byte*)(dRow + i), Vector128.Create(px01, px23));
                    AdvSimd.Store((byte*)(dRow + i + 4), Vector128.Create(px45, px67));
                }
            }

            for (; i + 1 < dstW; i += 2, sx += 2)
            {
                // Sau khi căn lề lẻ đầu hàng, sx luôn chẵn nên (sx >> 1) * 2 == sx.
                var d = uvRow[sx + uOff] - 128;
                var e = uvRow[sx + vOff] - 128;
                var rOff = rV * e;
                var gOff = -gU * d - gV * e;
                var bOff = bU * d;

                var yTerm0 = yC * (yRow[sx] - yBias) + 512;
                dRow[i] = PackOpaqueBgra(
                    ClampToByte((yTerm0 + bOff) >> 10),
                    ClampToByte((yTerm0 + gOff) >> 10),
                    ClampToByte((yTerm0 + rOff) >> 10));

                var yTerm1 = yC * (yRow[sx + 1] - yBias) + 512;
                dRow[i + 1] = PackOpaqueBgra(
                    ClampToByte((yTerm1 + bOff) >> 10),
                    ClampToByte((yTerm1 + gOff) >> 10),
                    ClampToByte((yTerm1 + rOff) >> 10));
            }

            if (i < dstW)
            {
                var uvIdx = (sx >> 1) * 2;
                dRow[i] = ConvertYuvSinglePixel(
                    yRow[sx], uvRow[uvIdx + uOff], uvRow[uvIdx + vOff],
                    yBias, yC, rV, gU, gV, bU);
            }
        }
    }

    private static void CompositeRgbRows1To1(
        byte* srcOrigin,
        int srcPitch,
        uint fourcc,
        int srcStartX,
        int srcStartY,
        int dstX0,
        int dstW,
        int dstY0,
        int dstY1,
        uint* pDstU32,
        int dstRowPixels,
        DrmBlendMode blendMode)
    {
        const ulong AlphaMask2 = 0xFF000000_FF000000UL;
        var forceOpaque = fourcc == DRM_FORMAT_XRGB8888 || blendMode == DrmBlendMode.None;

        for (var dy = dstY0; dy < dstY1; dy++)
        {
            var sy = srcStartY + (dy - dstY0);
            var sU32 = (uint*)(srcOrigin + (long)sy * srcPitch) + srcStartX;
            var dRow = pDstU32 + (long)dy * dstRowPixels + dstX0;

            var i = 0;
            if (forceOpaque)
            {
                for (; i + 7 < dstW; i += 8)
                {
                    Unsafe.WriteUnaligned(dRow + i,     Unsafe.ReadUnaligned<ulong>(sU32 + i)     | AlphaMask2);
                    Unsafe.WriteUnaligned(dRow + i + 2, Unsafe.ReadUnaligned<ulong>(sU32 + i + 2) | AlphaMask2);
                    Unsafe.WriteUnaligned(dRow + i + 4, Unsafe.ReadUnaligned<ulong>(sU32 + i + 4) | AlphaMask2);
                    Unsafe.WriteUnaligned(dRow + i + 6, Unsafe.ReadUnaligned<ulong>(sU32 + i + 6) | AlphaMask2);
                }

                for (; i + 1 < dstW; i += 2)
                {
                    var pair = Unsafe.ReadUnaligned<ulong>(sU32 + i) | AlphaMask2;
                    Unsafe.WriteUnaligned(dRow + i, pair);
                }

                if (i < dstW)
                    dRow[i] = sU32[i] | 0xFF000000u;

                continue;
            }

            // 4x ulong (8 pixel / 1 nhành) nhảy nhanh vùng alpha == 0 (92.97% diện tích overlay camera).
            for (; i + 7 < dstW; i += 8)
            {
                var p0 = Unsafe.ReadUnaligned<ulong>(sU32 + i);
                var p1 = Unsafe.ReadUnaligned<ulong>(sU32 + i + 2);
                var p2 = Unsafe.ReadUnaligned<ulong>(sU32 + i + 4);
                var p3 = Unsafe.ReadUnaligned<ulong>(sU32 + i + 6);

                if (((p0 | p1 | p2 | p3) & AlphaMask2) == 0)
                    continue;

                if (((p0 & p1 & p2 & p3) & AlphaMask2) == AlphaMask2)
                {
                    Unsafe.WriteUnaligned(dRow + i,     p0);
                    Unsafe.WriteUnaligned(dRow + i + 2, p1);
                    Unsafe.WriteUnaligned(dRow + i + 4, p2);
                    Unsafe.WriteUnaligned(dRow + i + 6, p3);
                    continue;
                }

                BlendUlongPair(dRow, i,     p0, blendMode);
                BlendUlongPair(dRow, i + 2, p1, blendMode);
                BlendUlongPair(dRow, i + 4, p2, blendMode);
                BlendUlongPair(dRow, i + 6, p3, blendMode);
            }

            for (; i + 1 < dstW; i += 2)
            {
                BlendUlongPair(dRow, i, Unsafe.ReadUnaligned<ulong>(sU32 + i), blendMode);
            }

            if (i < dstW)
            {
                var px = sU32[i];
                BlendAlphaPixel(dRow, i, (byte)px, (byte)(px >> 8), (byte)(px >> 16), (byte)(px >> 24), blendMode, 255);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void BlendUlongPair(uint* dRow, int i, ulong pair, DrmBlendMode blendMode)
    {
        const ulong AlphaMask2 = 0xFF000000_FF000000UL;
        var alphaBits = pair & AlphaMask2;
        if (alphaBits == 0) return;

        if (alphaBits == AlphaMask2)
        {
            Unsafe.WriteUnaligned(dRow + i, pair);
            return;
        }

        var px0 = (uint)pair;
        BlendAlphaPixel(dRow, i, (byte)px0, (byte)(px0 >> 8), (byte)(px0 >> 16), (byte)(px0 >> 24), blendMode, 255);

        var px1 = (uint)(pair >> 32);
        BlendAlphaPixel(dRow, i + 1, (byte)px1, (byte)(px1 >> 8), (byte)(px1 >> 16), (byte)(px1 >> 24), blendMode, 255);
    }

    private static void CompositeYuvRows(
        byte* yOrigin,
        int yPitch,
        byte* uvOrigin,
        int uvPitch,
        int fbHeight,
        bool isNv21,
        long srcY16,
        long srcH16,
        int crtcY,
        int crtcH,
        int dstX0,
        int dstW,
        int dstY0,
        int dstY1,
        ReadOnlySpan<int> xMap,
        uint* pDstU32,
        int dstRowPixels,
        int plA,
        DrmYuvColorEncoding colorEncoding,
        DrmYuvColorRange colorRange)
    {
        GetYuvCoefficients(colorEncoding, colorRange,
            out var yBias, out var yC, out var rV, out var gU, out var gV, out var bU);

        for (var dy = dstY0; dy < dstY1; dy++)
        {
            var sy = ComputeSourceY(srcY16, srcH16, crtcY, crtcH, dy, fbHeight);

            var yRow = yOrigin + (long)sy * yPitch;
            var uvRow = uvOrigin + (long)(sy >> 1) * uvPitch;
            var dRow = pDstU32 + (long)dy * dstRowPixels + dstX0;

            var lastUvX = -1;
            int rOff = 0, gOff = 0, bOff = 0;

            for (var i = 0; i < dstW; i++)
            {
                var sx = xMap[i];
                var uvX = sx >> 1;
                if (uvX != lastUvX)
                {
                    lastUvX = uvX;
                    var uvIdx = uvX * 2;
                    var d = (isNv21 ? uvRow[uvIdx + 1] : uvRow[uvIdx]) - 128;
                    var e = (isNv21 ? uvRow[uvIdx] : uvRow[uvIdx + 1]) - 128;
                    rOff = rV * e;
                    gOff = -gU * d - gV * e;
                    bOff = bU * d;
                }

                var yTerm = yC * (yRow[sx] - yBias) + 512;
                var r = ClampToByte((yTerm + rOff) >> 10);
                var g = ClampToByte((yTerm + gOff) >> 10);
                var b = ClampToByte((yTerm + bOff) >> 10);

                BlendOpaquePixel(dRow, i, b, g, r, plA);
            }
        }
    }

    private static void CompositeRgbRows(
        byte* srcOrigin,
        int srcPitch,
        int fbHeight,
        uint fourcc,
        long srcY16,
        long srcH16,
        int crtcY,
        int crtcH,
        int dstX0,
        int dstW,
        int dstY0,
        int dstY1,
        ReadOnlySpan<int> xMap,
        uint* pDstU32,
        int dstRowPixels,
        DrmBlendMode blendMode,
        int plA)
    {
        for (var dy = dstY0; dy < dstY1; dy++)
        {
            var sy = ComputeSourceY(srcY16, srcH16, crtcY, crtcH, dy, fbHeight);

            var sRow = srcOrigin + (long)sy * srcPitch;
            var dRow = pDstU32 + (long)dy * dstRowPixels + dstX0;

            switch (fourcc)
            {
                case DRM_FORMAT_ARGB8888:
                {
                    var sU32 = (uint*)sRow;
                    for (var i = 0; i < dstW; i++)
                    {
                        var px = sU32[xMap[i]];
                        var a = (byte)(px >> 24);
                        BlendAlphaPixel(dRow, i, (byte)px, (byte)(px >> 8), (byte)(px >> 16), a, blendMode, plA);
                    }
                    break;
                }
                case DRM_FORMAT_XRGB8888:
                {
                    var sU32 = (uint*)sRow;
                    for (var i = 0; i < dstW; i++)
                    {
                        var px = sU32[xMap[i]];
                        BlendOpaquePixel(dRow, i, (byte)px, (byte)(px >> 8), (byte)(px >> 16), plA);
                    }
                    break;
                }
                case DRM_FORMAT_ABGR8888:
                {
                    var sU32 = (uint*)sRow;
                    for (var i = 0; i < dstW; i++)
                    {
                        var px = sU32[xMap[i]];
                        var a = (byte)(px >> 24);
                        BlendAlphaPixel(dRow, i, (byte)(px >> 16), (byte)(px >> 8), (byte)px, a, blendMode, plA);
                    }
                    break;
                }
                case DRM_FORMAT_XBGR8888:
                {
                    var sU32 = (uint*)sRow;
                    for (var i = 0; i < dstW; i++)
                    {
                        var px = sU32[xMap[i]];
                        BlendOpaquePixel(dRow, i, (byte)(px >> 16), (byte)(px >> 8), (byte)px, plA);
                    }
                    break;
                }
                case DRM_FORMAT_RGB565:
                {
                    var sU16 = (ushort*)sRow;
                    for (var i = 0; i < dstW; i++)
                    {
                        var px = sU16[xMap[i]];
                        var r5 = (px >> 11) & 0x1F;
                        var g6 = (px >> 5) & 0x3F;
                        var b5 = px & 0x1F;
                        var b = (byte)((b5 << 3) | (b5 >> 2));
                        var g = (byte)((g6 << 2) | (g6 >> 4));
                        var r = (byte)((r5 << 3) | (r5 >> 2));
                        BlendOpaquePixel(dRow, i, b, g, r, plA);
                    }
                    break;
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void BlendOpaquePixel(uint* dRow, int i, byte b, byte g, byte r, int plA)
    {
        if (plA == 255)
        {
            dRow[i] = PackOpaqueBgra(b, g, r);
            return;
        }

        var bg = dRow[i];
        var invA = 255 - plA;
        var outB = (byte)Div255(b * plA + (int)(bg & 0xFF) * invA);
        var outG = (byte)Div255(g * plA + (int)((bg >> 8) & 0xFF) * invA);
        var outR = (byte)Div255(r * plA + (int)((bg >> 16) & 0xFF) * invA);
        dRow[i] = PackOpaqueBgra(outB, outG, outR);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void BlendAlphaPixel(
        uint* dRow,
        int i,
        byte b,
        byte g,
        byte r,
        byte fgA,
        DrmBlendMode blendMode,
        int plA)
    {
        if (blendMode == DrmBlendMode.PreMultiplied)
        {
            if (fgA == 0) return;
            if (plA == 255)
            {
                if (fgA == 255)
                {
                    dRow[i] = PackOpaqueBgra(b, g, r);
                    return;
                }

                var bg = dRow[i];
                var invA = 255 - fgA;
                var outB = Math.Min(255, b + Div255((int)(bg & 0xFF) * invA));
                var outG = Math.Min(255, g + Div255((int)((bg >> 8) & 0xFF) * invA));
                var outR = Math.Min(255, r + Div255((int)((bg >> 16) & 0xFF) * invA));
                dRow[i] = PackOpaqueBgra((byte)outB, (byte)outG, (byte)outR);
                return;
            }

            var effA = Div255(fgA * plA);
            var bgP = dRow[i];
            var invEffA = 255 - effA;
            var oB = Math.Min(255, Div255(b * plA) + Div255((int)(bgP & 0xFF) * invEffA));
            var oG = Math.Min(255, Div255(g * plA) + Div255((int)((bgP >> 8) & 0xFF) * invEffA));
            var oR = Math.Min(255, Div255(r * plA) + Div255((int)((bgP >> 16) & 0xFF) * invEffA));
            dRow[i] = PackOpaqueBgra((byte)oB, (byte)oG, (byte)oR);
            return;
        }

        if (blendMode == DrmBlendMode.Coverage)
        {
            var effA = plA == 255 ? fgA : Div255(fgA * plA);
            if (effA == 0) return;
            if (effA == 255)
            {
                dRow[i] = PackOpaqueBgra(b, g, r);
                return;
            }

            var bg = dRow[i];
            var invA = 255 - effA;
            var outB = (byte)Div255(b * effA + (int)(bg & 0xFF) * invA);
            var outG = (byte)Div255(g * effA + (int)((bg >> 8) & 0xFF) * invA);
            var outR = (byte)Div255(r * effA + (int)((bg >> 16) & 0xFF) * invA);
            dRow[i] = PackOpaqueBgra(outB, outG, outR);
            return;
        }

        // DrmBlendMode.None: bỏ qua kênh alpha của từng pixel, chỉ dùng planeAlpha.
        BlendOpaquePixel(dRow, i, b, g, r, plA);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint PackOpaqueBgra(byte b, byte g, byte r) =>
        0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | b;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Div255(int x) => (x + 128 + ((x + 128) >> 8)) >> 8;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte ClampToByte(int v) =>
        (uint)v <= 255u ? (byte)v : (v < 0 ? (byte)0 : (byte)255);

    private static void CopyBgraRows(byte* src, int srcPitch, byte* dst, int dstRowBytes, int width, int height)
    {
        if (srcPitch == dstRowBytes)
        {
            var total = (long)dstRowBytes * height;
            Buffer.MemoryCopy(src, dst, total, total);
            return;
        }

        for (var y = 0; y < height; y++)
        {
            Buffer.MemoryCopy(src + (long)y * srcPitch, dst + (long)y * dstRowBytes, dstRowBytes, dstRowBytes);
        }
    }

    private static void ConvertAbgrRows(byte* src, int srcPitch, byte* dst, int dstRowBytes, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            var s = src + (long)y * srcPitch;
            var d = dst + (long)y * dstRowBytes;
            for (var x = 0; x < width; x++)
            {
                var si = x * 4;
                // Little-endian ABGR8888 [R, G, B, A] -> BGRA8888 [B, G, R, A]
                d[si]     = s[si + 2];
                d[si + 1] = s[si + 1];
                d[si + 2] = s[si];
                d[si + 3] = s[si + 3];
            }
        }
    }

    private static void ConvertRgb565Rows(byte* src, int srcPitch, byte* dst, int dstRowBytes, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            var s = (ushort*)(src + (long)y * srcPitch);
            var d = dst + (long)y * dstRowBytes;
            for (var x = 0; x < width; x++)
            {
                var px = s[x];
                var r5 = (px >> 11) & 0x1F;
                var g6 = (px >> 5) & 0x3F;
                var b5 = px & 0x1F;

                var di = x * 4;
                d[di]     = (byte)((b5 << 3) | (b5 >> 2));
                d[di + 1] = (byte)((g6 << 2) | (g6 >> 4));
                d[di + 2] = (byte)((r5 << 3) | (r5 >> 2));
                d[di + 3] = 0xFF;
            }
        }
    }
}
