using Microsoft.AspNetCore.Mvc;
using Patika.Application.Common;
using Patika.Application.Photos;

namespace Patika.Api.Endpoints;

public static class PhotoEndpoints
{
    /// <summary>Telefon fotoğrafı yüklemeden önce küçültüyor; bu sınır sadece ham fotoğraf gönderilirse devreye girer.</summary>
    public const long MaxPhotoBytes = 15 * 1024 * 1024;

    public static IEndpointRouteBuilder MapPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        var trails = app.MapGroup("/api/trails/{id:guid}/photos").WithTags("Photos");
        var photos = app.MapGroup("/api/photos").WithTags("Photos");

        // Görebildiğin bir rotaya (herkese açık ya da kendi rotan) fotoğraf ekle. Gövde: multipart/form-data, dosya "photo" alanında.
        // Konum ve çekilme anı (fotoğrafın EXIF'inden) isteğe bağlı: ?lat=37.21&lon=28.36&takenAt=2026-07-20T08:15:00%2B03:00
        trails.MapPost("/", async (Guid id, IFormFile? photo, double? lat, double? lon, DateTimeOffset? takenAt,
            ITrailPhotoService service, CancellationToken ct) =>
        {
            if (photo is null || photo.Length == 0)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["photo"] = [Lang.Pick("Fotoğraf dosyası gönderilmedi (form alanı: photo).", "No photo file was sent (form field: photo).")]
                });
            if (photo.Length > MaxPhotoBytes)
                return Results.Problem(Lang.Pick($"Fotoğraf en fazla {MaxPhotoBytes / 1024 / 1024} MB olabilir.", $"A photo can be at most {MaxPhotoBytes / 1024 / 1024} MB."),
                    statusCode: StatusCodes.Status413PayloadTooLarge);

            await using var stream = photo.OpenReadStream();
            var result = await service.UploadAsync(id, stream, new PhotoUploadInfo(lat, lon, takenAt), ct);

            if (result.TrailNotFound) return Results.NotFound(); // yok ya da başkasının gizli rotası: aynı cevap
            return result.Photo is { } created
                ? Results.Created(created.ImageUrl, created)
                : Results.ValidationProblem(result.Errors);
        })
        .RequireAuthorization()
        .DisableAntiforgery() // tarayıcı formu değil, token'lı mobil istek: CSRF riski yok
        .WithMetadata(new RequestSizeLimitAttribute(MaxPhotoBytes + 64 * 1024)) // Kestrel daha büyüğünü okumadan keser
        .Accepts<IFormFile>("multipart/form-data")
        .WithName("UploadTrailPhoto")
        .Produces<TrailPhotoResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status413PayloadTooLarge)
        .Produces(StatusCodes.Status401Unauthorized);

        // Rotanın fotoğrafları (çekilme sırasıyla). Erişim rotanınkiyle aynı: gizli rotanınkini sadece sahibi görür.
        trails.MapGet("/", async (Guid id, ITrailPhotoService service, CancellationToken ct) =>
            await service.ListAsync(id, ct) is { } list ? Results.Ok(list) : Results.NotFound())
        .WithName("ListTrailPhotos")
        .Produces<IReadOnlyList<TrailPhotoResponse>>()
        .Produces(StatusCodes.Status404NotFound);

        photos.MapGet("/{photoId:guid}", (Guid photoId, ITrailPhotoService service, HttpContext http, CancellationToken ct) =>
            ImageAsync(photoId, thumbnail: false, service, http, ct))
        .WithName("GetPhoto")
        .Produces(StatusCodes.Status200OK, contentType: PhotoImage.ContentType)
        .Produces(StatusCodes.Status404NotFound);

        photos.MapGet("/{photoId:guid}/thumb", (Guid photoId, ITrailPhotoService service, HttpContext http, CancellationToken ct) =>
            ImageAsync(photoId, thumbnail: true, service, http, ct))
        .WithName("GetPhotoThumbnail")
        .Produces(StatusCodes.Status200OK, contentType: PhotoImage.ContentType)
        .Produces(StatusCodes.Status404NotFound);

        // Fotoğrafı ekleyen ya da rotanın sahibi silebilir; başkası için 404.
        photos.MapDelete("/{photoId:guid}", async (Guid photoId, ITrailPhotoService service, CancellationToken ct) =>
            await service.DeleteAsync(photoId, ct) ? Results.NoContent() : Results.NotFound())
        .RequireAuthorization()
        .WithName("DeletePhoto")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> ImageAsync(Guid photoId, bool thumbnail, ITrailPhotoService service,
        HttpContext http, CancellationToken ct)
    {
        if (await service.GetImageAsync(photoId, thumbnail, ct) is not { } image)
            return Results.NotFound();

        // Bir fotoğraf hiç değişmez (yenisi yeni id alır): telefon bir kez indirip bir hafta saklasın.
        // "private": sadece telefon saklar, aradaki sunucular değil; rota sonradan gizlenebilir.
        http.Response.Headers.CacheControl = "private, max-age=604800";
        return Results.File(image.Bytes, PhotoImage.ContentType);
    }
}
