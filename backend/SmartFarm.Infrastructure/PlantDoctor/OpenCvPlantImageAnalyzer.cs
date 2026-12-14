using OpenCvSharp;
using SmartFarm.Application.PlantDoctor;

namespace SmartFarm.Infrastructure.PlantDoctor;

public sealed class OpenCvPlantImageAnalyzer : IPlantImageAnalyzer
{
    private const int MaxPixels = 16_000_000;
    private const int Edge = 64;
    private static readonly SemaphoreSlim DecodeGate = new(1, 1);

    public PlantImageQuality Analyze(ReadOnlySpan<byte> imageBytes)
    {
        var bytes = ValidateBytes(imageBytes);
        EnsureBoundedJpeg(bytes);
        using var gate = EnterDecodeGate();
        try
        {
            using var image = Cv2.ImDecode(bytes, ImreadModes.Color);
            ValidateDecoded(image);
            using var gray = new Mat();
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);
            using var resized = new Mat();
            Cv2.Resize(gray, resized, new Size(256, 256), 0, 0, InterpolationFlags.Area);
            Cv2.MeanStdDev(resized, out var mean, out _);
            using var laplacian = new Mat();
            Cv2.Laplacian(resized, laplacian, MatType.CV_64F);
            Cv2.MeanStdDev(laplacian, out _, out var deviation);
            var variance = Math.Round(deviation.Val0 * deviation.Val0, 3);
            var brightness = Math.Round(mean.Val0, 3);
            // These are image usability heuristics only; they do not identify disease or plant health.
            var quality = variance < 12 ? "LowSharpness" : brightness < 18 ? "TooDark" : brightness > 242 ? "TooBright" : "Usable";
            return new PlantImageQuality(image.Width, image.Height, variance, brightness, quality);
        }
        catch (OpenCvSharpException ex) { throw new InvalidDataException("Snapshot could not be decoded safely.", ex); }
    }

    public double Compare(ReadOnlySpan<byte> previousImage, ReadOnlySpan<byte> currentImage)
    {
        EnsureBoundedJpeg(previousImage); EnsureBoundedJpeg(currentImage); using var gate = EnterDecodeGate();
        try
        {
            using var left = DecodeSmall(previousImage);
            using var right = DecodeSmall(currentImage);
            using var diff = new Mat();
            Cv2.Absdiff(left, right, diff);
            Cv2.MeanStdDev(diff, out var mean, out _);
            return Math.Clamp(mean.Val0 / 255d, 0, 1);
        }
        catch (OpenCvSharpException ex) { throw new InvalidDataException("Snapshot comparison failed safely.", ex); }
    }

    private static Mat DecodeSmall(ReadOnlySpan<byte> imageBytes)
    {
        using var decoded = Cv2.ImDecode(ValidateBytes(imageBytes), ImreadModes.Grayscale);
        ValidateDecoded(decoded);
        var small = new Mat();
        Cv2.Resize(decoded, small, new Size(Edge, Edge), 0, 0, InterpolationFlags.Area);
        return small;
    }

    private static byte[] ValidateBytes(ReadOnlySpan<byte> imageBytes)
    {
        if (imageBytes.Length is < 4 or > 5_242_880) throw new ArgumentOutOfRangeException(nameof(imageBytes), "Snapshot must be between 4 bytes and 5 MiB.");
        return imageBytes.ToArray();
    }

    private static IDisposable EnterDecodeGate()
    {
        if (!DecodeGate.Wait(TimeSpan.FromSeconds(3))) throw new InvalidDataException("Image analysis is busy; retry later.");
        return new DecodeGateLease();
    }

    private sealed class DecodeGateLease : IDisposable { public void Dispose() => DecodeGate.Release(); }

    private static void EnsureBoundedJpeg(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8) throw new InvalidDataException("Only JPEG snapshots are supported.");
        var offset = 2;
        while (offset < bytes.Length - 4)
        {
            while (offset < bytes.Length && bytes[offset] != 0xFF) offset++;
            while (offset < bytes.Length && bytes[offset] == 0xFF) offset++;
            if (offset >= bytes.Length) break;
            var marker = bytes[offset++];
            if (marker is 0xD8 or 0xD9 || marker is >= 0xD0 and <= 0xD7 or 0x01) continue;
            if (offset + 2 > bytes.Length) break;
            var segmentLength = (bytes[offset] << 8) | bytes[offset + 1];
            if (segmentLength < 2 || offset + segmentLength > bytes.Length) throw new InvalidDataException("JPEG segment is invalid.");
            if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
            {
                if (segmentLength < 7) throw new InvalidDataException("JPEG frame header is invalid.");
                var height = (bytes[offset + 3] << 8) | bytes[offset + 4];
                var width = (bytes[offset + 5] << 8) | bytes[offset + 6];
                if (width < 32 || height < 32 || (long)width * height > MaxPixels) throw new InvalidDataException("JPEG dimensions exceed the analysis limit.");
                return;
            }
            offset += segmentLength;
        }
        throw new InvalidDataException("JPEG frame dimensions could not be verified.");
    }

    private static void ValidateDecoded(Mat image)
    {
        if (image.Empty() || image.Width < 32 || image.Height < 32 || (long)image.Width * image.Height > MaxPixels)
            throw new InvalidDataException("Image dimensions or encoding are not supported.");
    }
}
