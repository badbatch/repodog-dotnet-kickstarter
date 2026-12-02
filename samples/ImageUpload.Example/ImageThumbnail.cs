using ImageMagick;

internal static class ImageThumbnail
{
    private const uint MaxEdge = 320;
    private const long MaxInputPixels = 40_000_000;

    internal static byte[]? Create(Stream source, string contentType, CancellationToken ct)
    {
        var format = contentType switch
        {
            "image/jpeg" => MagickFormat.Jpeg,
            "image/png" => MagickFormat.Png,
            "image/webp" => MagickFormat.WebP,
            _ => MagickFormat.Unknown,
        };

        if (format == MagickFormat.Unknown)
        {
            return null;
        }

        try
        {
            var settings = new MagickReadSettings
            {
                Format = format,
                FrameIndex = 0,
                FrameCount = 1,
            };

            var info = new MagickImageInfo(source, settings);

            if ((long)info.Width * info.Height > MaxInputPixels)
            {
                return null;
            }

            ct.ThrowIfCancellationRequested();
            source.Position = 0;
            using var image = new MagickImage(source, settings);
            image.AutoOrient();

            if (image.Width > MaxEdge || image.Height > MaxEdge)
            {
                image.Thumbnail(MaxEdge, MaxEdge);
            }

            image.Strip();
            image.Quality = 75;
            return image.ToByteArray(MagickFormat.WebP);
        }
        catch (MagickException)
        {
            return null;
        }
    }
}
