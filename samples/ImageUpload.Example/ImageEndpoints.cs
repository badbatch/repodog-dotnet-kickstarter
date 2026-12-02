using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

internal static class ImageEndpoints
{
    internal const long MaxFileSize = 5 * 1024 * 1024;
    private const string WebpContentType = "image/webp";

    internal static async Task<IResult> UploadAsync(IFormFile file, BlobContainerClient container, CancellationToken ct)
    {
        if (file.Length is <= 0 or > MaxFileSize)
        {
            return TypedResults.BadRequest("Upload a file between 1 byte and 5 MiB.");
        }

        await using var original = file.OpenReadStream();
        var preview = ImageThumbnail.Create(original, file.ContentType, ct);

        if (preview is null)
        {
            return TypedResults.BadRequest("Upload a valid JPEG, PNG, or WebP image of at most 40 megapixels.");
        }

        original.Position = 0;
        var id = Guid.NewGuid();
        var originalBlob = container.GetBlobClient(id.ToString("N"));
        var thumbnailBlob = container.GetBlobClient(ThumbnailName(id));

        await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
        await UploadBlobAsync(originalBlob, original, file.ContentType, ct);

        try
        {
            await using var thumbnail = new MemoryStream(preview, writable: false);
            await UploadBlobAsync(thumbnailBlob, thumbnail, WebpContentType, ct);
        }
        catch
        {
            await originalBlob.DeleteIfExistsAsync(cancellationToken: CancellationToken.None);
            throw;
        }

        var imageUrl = $"/images/{id}";
        return TypedResults.Created(imageUrl, new { imageUrl, thumbnailUrl = $"{imageUrl}/thumbnail" });
    }

    internal static Task<IResult> GetOriginalAsync(Guid id, BlobContainerClient container, CancellationToken ct) =>
        DownloadAsync(container.GetBlobClient(id.ToString("N")), ct);

    internal static Task<IResult> GetThumbnailAsync(Guid id, BlobContainerClient container, CancellationToken ct) =>
        DownloadAsync(container.GetBlobClient(ThumbnailName(id)), ct);

    private static string ThumbnailName(Guid id) => $"{id:N}/thumbnail-v1.webp";

    private static Task UploadBlobAsync(BlobClient blob, Stream content, string contentType, CancellationToken ct) =>
        blob.UploadAsync(
            content,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } },
            ct
        );

    private static async Task<IResult> DownloadAsync(BlobClient blob, CancellationToken ct)
    {
        try
        {
            var response = await blob.DownloadStreamingAsync(cancellationToken: ct);
            return TypedResults.Stream(response.Value.Content, response.Value.Details.ContentType);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return TypedResults.NotFound();
        }
    }
}
