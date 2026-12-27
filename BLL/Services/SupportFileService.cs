using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace BLL.Services
{
    public class SupportFileService
    {
        public const string ContainerName = "support-files";
        public const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

        private static readonly Dictionary<string, string> AllowedExtensionMimeTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
            [".heic"] = "image/heic",
            [".heif"] = "image/heif",
            [".pdf"] = "application/pdf",
            [".txt"] = "text/plain",
            [".log"] = "text/plain",
            [".csv"] = "text/csv",
            [".json"] = "application/json",
            [".html"] = "text/html",
            [".htm"] = "text/html",
            [".mp3"] = "audio/mp3",
            [".wav"] = "audio/wav",
            [".ogg"] = "audio/ogg",
            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm"
        };

        private readonly BlobContainerClient _containerClient;
        private readonly ILogger<SupportFileService>? _logger;

        public SupportFileService(BlobServiceClient blobServiceClient, ILogger<SupportFileService>? logger = null)
        {
            _containerClient = blobServiceClient.GetBlobContainerClient(ContainerName);
            _logger = logger;
        }

        public static string? GetMimeType(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            var ext = Path.GetExtension(fileName);
            return AllowedExtensionMimeTypes.TryGetValue(ext, out var mimeType)
                ? mimeType
                : null;
        }

        public static (bool isValid, string? error, string contentType) ValidateFile(IFormFile file)
        {
            if (file == null || file.Length <= 0)
                return (false, "File is empty", string.Empty);

            if (file.Length > MaxFileSizeBytes)
                return (false, $"File exceeds the maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB", string.Empty);

            var safeName = Path.GetFileName(file.FileName);
            var mimeType = GetMimeType(safeName);
            if (mimeType == null)
                return (false, "Unsupported file type", string.Empty);

            return (true, null, mimeType);
        }

        public async Task<(string blobPath, string safeFileName, string contentType)> UploadAsync(
            string ticketId,
            Stream stream,
            string fileName,
            string? contentType = null)
        {
            await _containerClient.CreateIfNotExistsAsync(PublicAccessType.None);

            var safeFileName = SanitizeFileName(fileName);
            var ext = Path.GetExtension(safeFileName);
            var resolvedContentType = !string.IsNullOrWhiteSpace(contentType)
                ? contentType
                : GetMimeType(safeFileName) ?? "application/octet-stream";

            var blobPath = $"tickets/{ticketId}/{Guid.NewGuid():N}{ext}";
            var blobClient = _containerClient.GetBlobClient(blobPath);

            var options = new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = resolvedContentType
                }
            };

            await blobClient.UploadAsync(stream, options);
            _logger?.LogInformation("Uploaded support attachment {FileName} to {BlobPath}", safeFileName, blobPath);

            return (blobPath, safeFileName, resolvedContentType);
        }

        public async Task<(byte[] bytes, string contentType)?> DownloadBytesAsync(string? blobPath)
        {
            if (string.IsNullOrWhiteSpace(blobPath))
                return null;

            try
            {
                var blobClient = _containerClient.GetBlobClient(blobPath);
                var response = await blobClient.DownloadContentAsync();
                var contentType = response.Value.Details.ContentType
                    ?? GetMimeType(blobPath)
                    ?? "application/octet-stream";
                return (response.Value.Content.ToArray(), contentType);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                _logger?.LogWarning("Support attachment blob not found: {BlobPath}", blobPath);
                return null;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Failed to download support attachment blob: {BlobPath}", blobPath);
                return null;
            }
        }

        public async Task<(Stream stream, string contentType)?> OpenReadAsync(string? blobPath)
        {
            if (string.IsNullOrWhiteSpace(blobPath))
                return null;

            try
            {
                var blobClient = _containerClient.GetBlobClient(blobPath);
                if (!await blobClient.ExistsAsync())
                    return null;

                var props = await blobClient.GetPropertiesAsync();
                var contentType = props.Value.ContentType
                    ?? GetMimeType(blobPath)
                    ?? "application/octet-stream";
                var stream = await blobClient.OpenReadAsync();
                return (stream, contentType);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                _logger?.LogWarning("Support attachment blob not found: {BlobPath}", blobPath);
                return null;
            }
        }

        public string? GetDownloadUrl(string? blobPath, int expiryMinutes = 15)
        {
            if (string.IsNullOrWhiteSpace(blobPath))
                return null;

            var blobClient = _containerClient.GetBlobClient(blobPath);
            if (!blobClient.CanGenerateSasUri)
            {
                _logger?.LogWarning("Cannot generate SAS URI for support attachment: {BlobPath}", blobPath);
                return null;
            }

            var uri = blobClient.GenerateSasUri(
                BlobSasPermissions.Read,
                DateTimeOffset.UtcNow.AddMinutes(expiryMinutes));

            return uri.AbsoluteUri;
        }

        private static string SanitizeFileName(string fileName)
        {
            var baseName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "attachment" : fileName);
            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(invalidChar, '_');
            }
            return string.IsNullOrWhiteSpace(baseName) ? "attachment" : baseName;
        }
    }
}

