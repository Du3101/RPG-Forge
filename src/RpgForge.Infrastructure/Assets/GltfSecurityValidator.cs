using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Infrastructure.Persistence;

namespace RpgForge.Infrastructure.Assets;

public sealed class GltfSecurityValidator : IGltfSecurityValidator
{
    private const uint GlbMagic = 0x46546C67u;
    private const uint GlbJsonChunkType = 0x4E4F534Au;
    private const uint GlbBinChunkType = 0x004E4942u;
    private const int MaxTextureDimension = 2048;

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    public Result<GltfValidationReport> Validate(string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "file_missing");
        }

        var fullPath = Path.GetFullPath(sourceFilePath);
        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        if (ext is not (".glb" or ".gltf"))
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportExtensionUnsupported);
        }

        var format = ext[1..];
        long mainFileSize;
        try
        {
            mainFileSize = new FileInfo(fullPath).Length;
        }
        catch (Exception)
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "file_unreadable");
        }

        if (mainFileSize <= 0)
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "file_empty");
        }

        if (mainFileSize > ImportedAssetDefinition.MaxFileSizeBytes)
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportFileTooLarge);
        }

        byte[] mainBytes;
        try
        {
            mainBytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception)
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "file_read_error");
        }

        string jsonText;
        ReadOnlyMemory<byte> glbBin = ReadOnlyMemory<byte>.Empty;

        if (format == "glb")
        {
            var glbRes = ExtractGlbChunks(mainBytes);
            if (!glbRes.IsSuccess)
            {
                return Result<GltfValidationReport>.Failure(glbRes.Error!);
            }

            jsonText = glbRes.Value.JsonText;
            glbBin = glbRes.Value.BinChunk;
        }
        else
        {
            try
            {
                jsonText = Encoding.UTF8.GetString(mainBytes);
            }
            catch
            {
                return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "utf8");
            }
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(jsonText, JsonOptions);
        }
        catch (JsonException)
        {
            return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "json_parse");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "root_object");
            }

            // Step 4: Verify glTF 2.x
            if (!root.TryGetProperty("asset", out var assetEl) ||
                assetEl.ValueKind != JsonValueKind.Object ||
                !assetEl.TryGetProperty("version", out var versionEl) ||
                versionEl.ValueKind != JsonValueKind.String ||
                !(versionEl.GetString() ?? string.Empty).StartsWith("2.", StringComparison.Ordinal))
            {
                return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "asset_version");
            }

            var sourceDir = Path.GetDirectoryName(fullPath) ?? string.Empty;
            var totalBytes = mainFileSize;
            var externalResources = new HashSet<string>(StringComparer.Ordinal);
            var externalBufferBytes = new Dictionary<int, byte[]>();

            // Step 5: Validate buffers[].uri
            if (root.TryGetProperty("buffers", out var buffersEl))
            {
                if (buffersEl.ValueKind != JsonValueKind.Array)
                    return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "buffers");

                for (var i = 0; i < buffersEl.GetArrayLength(); i++)
                {
                    var bufEl = buffersEl[i];
                    if (bufEl.ValueKind != JsonValueKind.Object)
                        return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "buffer_entry");

                    if (bufEl.TryGetProperty("uri", out var uriEl) && uriEl.ValueKind == JsonValueKind.String)
                    {
                        var uri = uriEl.GetString() ?? string.Empty;
                        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                        {
                            var dataRes = DecodeDataUri(uri);
                            if (!dataRes.IsSuccess) return Result<GltfValidationReport>.Failure(dataRes.Error!);
                            totalBytes += dataRes.Value.Bytes.Length;
                            if (totalBytes > ImportedAssetDefinition.MaxFileSizeBytes)
                                return Result<GltfValidationReport>.Failure(ErrorCode.ImportFileTooLarge);
                            externalBufferBytes[i] = dataRes.Value.Bytes;
                        }
                        else
                        {
                            var resFile = ResolveExternalRelativeFile(sourceDir, uri);
                            if (!resFile.IsSuccess) return Result<GltfValidationReport>.Failure(resFile.Error!);
                            var (normRel, diskPath, len) = resFile.Value;
                            totalBytes += len;
                            if (totalBytes > ImportedAssetDefinition.MaxFileSizeBytes)
                                return Result<GltfValidationReport>.Failure(ErrorCode.ImportFileTooLarge);
                            externalResources.Add(normRel);
                            externalBufferBytes[i] = File.ReadAllBytes(diskPath);
                        }
                    }
                    else if (i == 0 && format == "glb")
                    {
                        externalBufferBytes[i] = glbBin.ToArray();
                    }
                }
            }
            else if (format == "glb" && !glbBin.IsEmpty)
            {
                externalBufferBytes[0] = glbBin.ToArray();
            }

            // Step 6: Validate meshes[].primitives[] triangle count
            var trisRes = CountTriangles(root);
            if (!trisRes.IsSuccess)
            {
                return Result<GltfValidationReport>.Failure(trisRes.Error!);
            }

            if (trisRes.Value > ImportedAssetDefinition.MaxTriangles)
            {
                return Result<GltfValidationReport>.Failure(ErrorCode.ImportTriangleLimitExceeded);
            }

            // Step 7: Validate images[] and textures[] counts and real image header dimensions
            var imageCount = 0;
            var textureCount = 0;

            if (root.TryGetProperty("textures", out var texturesEl))
            {
                if (texturesEl.ValueKind != JsonValueKind.Array)
                    return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "textures");
                textureCount = texturesEl.GetArrayLength();
                if (textureCount > ImportedAssetDefinition.MaxTextures)
                    return Result<GltfValidationReport>.Failure(ErrorCode.ImportTextureLimitExceeded);
            }

            if (root.TryGetProperty("images", out var imagesEl))
            {
                if (imagesEl.ValueKind != JsonValueKind.Array)
                    return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "images");
                imageCount = imagesEl.GetArrayLength();
                if (imageCount > ImportedAssetDefinition.MaxTextures)
                    return Result<GltfValidationReport>.Failure(ErrorCode.ImportTextureLimitExceeded);

                JsonElement bufferViewsEl = default;
                var hasBufferViews = root.TryGetProperty("bufferViews", out bufferViewsEl) &&
                                     bufferViewsEl.ValueKind == JsonValueKind.Array;

                for (var i = 0; i < imageCount; i++)
                {
                    var imgEl = imagesEl[i];
                    if (imgEl.ValueKind != JsonValueKind.Object)
                        return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "image_entry");

                    byte[] imgBytes;
                    if (imgEl.TryGetProperty("uri", out var uriEl) && uriEl.ValueKind == JsonValueKind.String)
                    {
                        var uri = uriEl.GetString() ?? string.Empty;
                        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                        {
                            var dataRes = DecodeDataUri(uri);
                            if (!dataRes.IsSuccess) return Result<GltfValidationReport>.Failure(dataRes.Error!);
                            totalBytes += dataRes.Value.Bytes.Length;
                            if (totalBytes > ImportedAssetDefinition.MaxFileSizeBytes)
                                return Result<GltfValidationReport>.Failure(ErrorCode.ImportFileTooLarge);
                            imgBytes = dataRes.Value.Bytes;
                        }
                        else
                        {
                            var resFile = ResolveExternalRelativeFile(sourceDir, uri);
                            if (!resFile.IsSuccess) return Result<GltfValidationReport>.Failure(resFile.Error!);
                            var (normRel, diskPath, len) = resFile.Value;
                            totalBytes += len;
                            if (totalBytes > ImportedAssetDefinition.MaxFileSizeBytes)
                                return Result<GltfValidationReport>.Failure(ErrorCode.ImportFileTooLarge);
                            externalResources.Add(normRel);
                            imgBytes = File.ReadAllBytes(diskPath);
                        }
                    }
                    else if (imgEl.TryGetProperty("bufferView", out var bvIdxEl) &&
                             bvIdxEl.ValueKind == JsonValueKind.Number &&
                             bvIdxEl.TryGetInt32(out var bvIdx) &&
                             hasBufferViews &&
                             bvIdx >= 0 && bvIdx < bufferViewsEl.GetArrayLength())
                    {
                        var bvRes = ExtractBufferViewBytes(bufferViewsEl[bvIdx], externalBufferBytes);
                        if (!bvRes.IsSuccess) return Result<GltfValidationReport>.Failure(bvRes.Error!);
                        imgBytes = bvRes.Value!;
                    }
                    else
                    {
                        return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "image_source");
                    }

                    var dimRes = ReadImageDimensions(imgBytes);
                    if (!dimRes.IsSuccess)
                    {
                        return Result<GltfValidationReport>.Failure(dimRes.Error!);
                    }

                    var (w, h) = dimRes.Value;
                    if (w <= 0 || h <= 0)
                    {
                        return Result<GltfValidationReport>.Failure(ErrorCode.ImportModelCorrupted, "image_dimensions");
                    }

                    if (w > MaxTextureDimension || h > MaxTextureDimension)
                    {
                        return Result<GltfValidationReport>.Failure(ErrorCode.ImportTextureResolutionExceeded);
                    }
                }
            }

            var effectiveTexCount = Math.Max(imageCount, textureCount);
            return Result<GltfValidationReport>.Success(new GltfValidationReport(
                fullPath,
                format,
                totalBytes,
                trisRes.Value,
                effectiveTexCount,
                externalResources.OrderBy(r => r, StringComparer.Ordinal).ToArray()));
        }
    }

    private static Result<(string JsonText, ReadOnlyMemory<byte> BinChunk)> ExtractGlbChunks(byte[] bytes)
    {
        if (bytes.Length < 20)
            return Result<(string, ReadOnlyMemory<byte>)>.Failure(ErrorCode.ImportModelCorrupted, "glb_too_short");

        var magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0, 4));
        var version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4));
        var totalLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4));

        if (magic != GlbMagic || version != 2 || totalLength != (uint)bytes.Length)
            return Result<(string, ReadOnlyMemory<byte>)>.Failure(ErrorCode.ImportModelCorrupted, "glb_header");

        var offset = 12;
        var jsonChunkLen = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
        var jsonChunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
        offset += 8;

        if (jsonChunkType != GlbJsonChunkType || offset + (long)jsonChunkLen > bytes.Length)
            return Result<(string, ReadOnlyMemory<byte>)>.Failure(ErrorCode.ImportModelCorrupted, "glb_json_chunk");

        var jsonText = Encoding.UTF8.GetString(bytes, offset, (int)jsonChunkLen).TrimEnd('\0', ' ');
        offset += (int)jsonChunkLen;

        var binChunk = ReadOnlyMemory<byte>.Empty;
        while (offset < bytes.Length)
        {
            if (offset + 8 > bytes.Length)
                return Result<(string, ReadOnlyMemory<byte>)>.Failure(ErrorCode.ImportModelCorrupted, "glb_chunk_header");

            var chunkLen = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
            var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            offset += 8;

            if (offset + (long)chunkLen > bytes.Length)
                return Result<(string, ReadOnlyMemory<byte>)>.Failure(ErrorCode.ImportModelCorrupted, "glb_chunk_bounds");

            if (chunkType == GlbBinChunkType && binChunk.IsEmpty)
            {
                binChunk = bytes.AsMemory(offset, (int)chunkLen);
            }

            offset += (int)chunkLen;
        }

        return Result<(string, ReadOnlyMemory<byte>)>.Success((jsonText, binChunk));
    }

    private static Result<(string NormalizedRel, string DiskPath, long FileSize)> ResolveExternalRelativeFile(string sourceDir, string uri)
    {
        if (!SafePathValidator.TryDecodeAndCheckNoTraversal(uri, out var normalizedRel))
            return Result<(string, string, long)>.Failure(ErrorCode.ImportUnsafePathReference);

        if (!SafePathValidator.IsSafeRelativeGltfResourcePath(normalizedRel))
            return Result<(string, string, long)>.Failure(ErrorCode.ImportUnsafePathReference);

        var diskPath = SafePathValidator.CombineAllowedResourceUnderRoot(sourceDir, normalizedRel);
        if (string.IsNullOrWhiteSpace(diskPath))
            return Result<(string, string, long)>.Failure(ErrorCode.ImportUnsafePathReference);

        if (!File.Exists(diskPath))
            return Result<(string, string, long)>.Failure(ErrorCode.ImportExternalResourceMissing);

        return Result<(string, string, long)>.Success((normalizedRel, diskPath, new FileInfo(diskPath).Length));
    }

    private static Result<(string Mime, byte[] Bytes)> DecodeDataUri(string uri)
    {
        var comma = uri.IndexOf(',');
        if (comma < 5)
            return Result<(string, byte[])>.Failure(ErrorCode.ImportModelCorrupted, "data_uri");

        var header = uri[5..comma];
        var payload = uri[(comma + 1)..];
        var isBase64 = header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
        var mime = isBase64 ? header[..^7] : header;
        if (mime is not ("application/octet-stream" or "image/png" or "image/jpeg" or "image/webp" or "application/gltf-buffer"))
            return Result<(string, byte[])>.Failure(ErrorCode.ImportUnsafePathReference, "data_uri_mime");

        try
        {
            var bytes = isBase64 ? Convert.FromBase64String(payload) : Encoding.UTF8.GetBytes(Uri.UnescapeDataString(payload));
            return Result<(string, byte[])>.Success((mime, bytes));
        }
        catch
        {
            return Result<(string, byte[])>.Failure(ErrorCode.ImportModelCorrupted, "data_uri_decode");
        }
    }

    private static Result<byte[]> ExtractBufferViewBytes(JsonElement bv, Dictionary<int, byte[]> buffers)
    {
        if (bv.ValueKind != JsonValueKind.Object ||
            !bv.TryGetProperty("buffer", out var bufIdxEl) || !bufIdxEl.TryGetInt32(out var bufIdx) ||
            !bv.TryGetProperty("byteLength", out var lenEl) || !lenEl.TryGetInt32(out var len) || len < 0)
        {
            return Result<byte[]>.Failure(ErrorCode.ImportModelCorrupted, "buffer_view");
        }

        var offset = 0;
        if (bv.TryGetProperty("byteOffset", out var offEl) && (!offEl.TryGetInt32(out offset) || offset < 0))
            return Result<byte[]>.Failure(ErrorCode.ImportModelCorrupted, "buffer_view_offset");

        if (!buffers.TryGetValue(bufIdx, out var bufBytes) || (long)offset + len > bufBytes.Length)
            return Result<byte[]>.Failure(ErrorCode.ImportModelCorrupted, "buffer_view_bounds");

        var slice = new byte[len];
        Array.Copy(bufBytes, offset, slice, 0, len);
        return Result<byte[]>.Success(slice);
    }

    private static Result<int> CountTriangles(JsonElement root)
    {
        if (!root.TryGetProperty("meshes", out var meshesEl))
            return Result<int>.Success(0);

        if (meshesEl.ValueKind != JsonValueKind.Array)
            return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "meshes");

        JsonElement accessorsEl = default;
        var hasAccessors = root.TryGetProperty("accessors", out accessorsEl) && accessorsEl.ValueKind == JsonValueKind.Array;
        long totalTriangles = 0;

        foreach (var mesh in meshesEl.EnumerateArray())
        {
            if (mesh.ValueKind != JsonValueKind.Object ||
                !mesh.TryGetProperty("primitives", out var primsEl) ||
                primsEl.ValueKind != JsonValueKind.Array)
            {
                return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "mesh_primitives");
            }

            foreach (var prim in primsEl.EnumerateArray())
            {
                if (prim.ValueKind != JsonValueKind.Object)
                    return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "primitive");

                var mode = 4; // TRIANGLES default
                if (prim.TryGetProperty("mode", out var modeEl) && (!modeEl.TryGetInt32(out mode)))
                    return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "primitive_mode");

                if (mode is not (4 or 5 or 6))
                {
                    continue; // points/lines contribute 0 triangles
                }

                int accessorIdx = -1;
                if (prim.TryGetProperty("indices", out var indEl))
                {
                    if (!indEl.TryGetInt32(out accessorIdx))
                        return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "indices_accessor");
                }
                else if (prim.TryGetProperty("attributes", out var attrsEl) &&
                         attrsEl.ValueKind == JsonValueKind.Object &&
                         attrsEl.TryGetProperty("POSITION", out var posEl))
                {
                    if (!posEl.TryGetInt32(out accessorIdx))
                        return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "position_accessor");
                }
                else
                {
                    return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "primitive_count");
                }

                if (!hasAccessors || accessorIdx < 0 || accessorIdx >= accessorsEl.GetArrayLength())
                    return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "accessor_bounds");

                var acc = accessorsEl[accessorIdx];
                if (!acc.TryGetProperty("count", out var countEl) || !countEl.TryGetInt32(out var count) || count < 0)
                    return Result<int>.Failure(ErrorCode.ImportModelCorrupted, "accessor_count");

                totalTriangles += mode switch
                {
                    4 => count / 3,
                    5 or 6 => count >= 3 ? count - 2 : 0,
                    _ => 0
                };

                if (totalTriangles > ImportedAssetDefinition.MaxTriangles)
                    return Result<int>.Failure(ErrorCode.ImportTriangleLimitExceeded);
            }
        }

        return Result<int>.Success((int)totalTriangles);
    }

    private static Result<(int Width, int Height)> ReadImageDimensions(byte[] data)
    {
        if (TryReadPng(data, out var pw, out var ph)) return Result<(int, int)>.Success((pw, ph));
        if (TryReadJpeg(data, out var jw, out var jh)) return Result<(int, int)>.Success((jw, jh));
        if (TryReadWebp(data, out var ww, out var wh)) return Result<(int, int)>.Success((ww, wh));
        return Result<(int, int)>.Failure(ErrorCode.ImportModelCorrupted, "unsupported_image_header");
    }

    private static bool TryReadPng(byte[] data, out int width, out int height)
    {
        width = height = 0;
        if (data.Length < 24) return false;
        if (data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47 ||
            data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A)
        {
            return false;
        }

        if (data[12] != (byte)'I' || data[13] != (byte)'H' || data[14] != (byte)'D' || data[15] != (byte)'R')
            return false;

        width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4));
        height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4));
        return true;
    }

    private static bool TryReadJpeg(byte[] data, out int width, out int height)
    {
        width = height = 0;
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8) return false;

        var i = 2;
        while (i + 3 < data.Length)
        {
            if (data[i] != 0xFF)
            {
                i++;
                continue;
            }

            while (i < data.Length && data[i] == 0xFF) i++;
            if (i >= data.Length) return false;
            var marker = data[i++];

            if (marker is 0xD8 or 0xD9 or 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                continue;

            if (i + 1 >= data.Length) return false;
            var segLen = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i, 2));
            if (segLen < 2 || i + segLen > data.Length) return false;

            if (marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF)
            {
                if (segLen < 7 || i + 6 >= data.Length) return false;
                height = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 3, 2));
                width = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 5, 2));
                return true;
            }

            i += segLen;
        }

        return false;
    }

    private static bool TryReadWebp(byte[] data, out int width, out int height)
    {
        width = height = 0;
        if (data.Length < 25) return false;
        if (data[0] != (byte)'R' || data[1] != (byte)'I' || data[2] != (byte)'F' || data[3] != (byte)'F') return false;
        if (data[8] != (byte)'W' || data[9] != (byte)'E' || data[10] != (byte)'B' || data[11] != (byte)'P') return false;

        var chunk = Encoding.ASCII.GetString(data, 12, 4);
        if (chunk == "VP8 " && data.Length >= 30 && data[23] == 0x9D && data[24] == 0x01 && data[25] == 0x2A)
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(26, 2)) & 0x3FFF;
            height = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(28, 2)) & 0x3FFF;
            return true;
        }

        if (chunk == "VP8L" && data.Length >= 25 && data[20] == 0x2F)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(21, 4));
            width = (int)(bits & 0x3FFF) + 1;
            height = (int)((bits >> 14) & 0x3FFF) + 1;
            return true;
        }

        if (chunk == "VP8X" && data.Length >= 30)
        {
            width = (data[24] | (data[25] << 8) | (data[26] << 16)) + 1;
            height = (data[27] | (data[28] << 8) | (data[29] << 16)) + 1;
            return true;
        }

        return false;
    }
}
