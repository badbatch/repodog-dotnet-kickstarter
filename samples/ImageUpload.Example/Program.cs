using System.Net;
using Azure.Storage.Blobs;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = ImageEndpoints.MaxFileSize + 65_536);

builder.Services.AddSingleton(
    new BlobContainerClient(
        builder.Configuration.GetConnectionString("Images") ?? "UseDevelopmentStorage=true",
        "image-upload-example"
    )
);

var app = builder.Build();

app.Use(
    async (context, next) =>
    {
        if (context.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
    }
);

app.MapPost("/images", ImageEndpoints.UploadAsync).DisableAntiforgery();
app.MapGet("/images/{id:guid}", ImageEndpoints.GetOriginalAsync);
app.MapGet("/images/{id:guid}/thumbnail", ImageEndpoints.GetThumbnailAsync);
await app.RunAsync();
