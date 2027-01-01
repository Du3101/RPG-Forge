using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Assets;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class GltfSecurityValidatorTests : IDisposable
{
    private readonly string _tempDir;
    private readonly GltfSecurityValidator _validator = new();

    public GltfSecurityValidatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge_gltf_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Validate_ValidGlbWithPngBufferView_Succeeds()
    {
        var png = MakePng(64, 64);
        var json = $$"""
        {
          "asset": { "version": "2.0" },
          "buffers": [{ "byteLength": {{png.Length}} }],
          "bufferViews": [{ "buffer": 0, "byteOffset": 0, "byteLength": {{png.Length}} }],
          "accessors": [{ "componentType": 5126, "count": 9, "type": "VEC3" }],
          "images": [{ "bufferView": 0, "mimeType": "image/png" }],
          "textures": [{ "source": 0 }],
          "meshes": [{ "primitives": [{ "mode": 4, "attributes": { "POSITION": 0 } }] }]
        }
        """;
        var path = Path.Combine(_tempDir, "valid.glb");
        File.WriteAllBytes(path, BuildGlb(json, png));

        var res = _validator.Validate(path);
        Assert.True(res.IsSuccess, res.Error?.ToString());
        Assert.Equal("glb", res.Value!.SourceFormat);
        Assert.Equal(3, res.Value.TriangleCount);
        Assert.Equal(1, res.Value.TextureCount);
    }

    [Fact]
    public void Validate_ValidGltfWithSubfolderTextureAndExternalBin_Succeeds()
    {
        var texDir = Path.Combine(_tempDir, "textures");
        Directory.CreateDirectory(texDir);
        var png = MakePng(128, 128);
        File.WriteAllBytes(Path.Combine(texDir, "albedo.png"), png);
        File.WriteAllBytes(Path.Combine(_tempDir, "mesh.bin"), png);

        var json = $$"""
        {
          "asset": { "version": "2.0" },
          "buffers": [{ "uri": "mesh.bin", "byteLength": {{png.Length}} }],
          "bufferViews": [{ "buffer": 0, "byteOffset": 0, "byteLength": {{png.Length}} }],
          "accessors": [{ "componentType": 5126, "count": 6, "type": "VEC3" }],
          "images": [{ "uri": "textures/albedo.png" }, { "bufferView": 0, "mimeType": "image/png" }],
          "textures": [{ "source": 0 }, { "source": 1 }],
          "meshes": [{ "primitives": [{ "mode": 4, "attributes": { "POSITION": 0 } }] }]
        }
        """;
        var path = Path.Combine(_tempDir, "model.gltf");
        File.WriteAllText(path, json);

        var res = _validator.Validate(path);
        Assert.True(res.IsSuccess, res.Error?.ToString());
        Assert.Equal("gltf", res.Value!.SourceFormat);
        Assert.Equal(2, res.Value.TriangleCount);
        Assert.Equal(2, res.Value.TextureCount);
        Assert.Contains("textures/albedo.png", res.Value.ExternalRelativeResources);
        Assert.Contains("mesh.bin", res.Value.ExternalRelativeResources);
    }

    [Theory]
    [InlineData("model.obj")]
    [InlineData("model.fbx")]
    [InlineData("model.txt")]
    public void Validate_UnsupportedExtension_ReturnsError(string fileName)
    {
        var path = Path.Combine(_tempDir, fileName);
        File.WriteAllText(path, "dummy");
        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportExtensionUnsupported, res.Error!.Code);
    }

    [Fact]
    public void Validate_CorruptedGlbHeader_ReturnsCorrupted()
    {
        var path = Path.Combine(_tempDir, "bad.glb");
        File.WriteAllBytes(path, Encoding.ASCII.GetBytes("NOT_A_GLB_FILE_123456"));
        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportModelCorrupted, res.Error!.Code);
    }

    [Fact]
    public void Validate_MainFileOver25Mb_ReturnsFileTooLarge()
    {
        var path = Path.Combine(_tempDir, "huge.glb");
        using (var fs = File.Create(path))
        {
            fs.SetLength(26_214_401L);
        }

        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportFileTooLarge, res.Error!.Code);
    }

    [Fact]
    public void Validate_AggregatedGltfResourcesOver25Mb_ReturnsFileTooLarge()
    {
        var binPath = Path.Combine(_tempDir, "big.bin");
        using (var fs = File.Create(binPath))
        {
            fs.SetLength(26_214_350L);
        }

        var json = """{"asset":{"version":"2.0"},"buffers":[{"uri":"big.bin","byteLength":26214350}]}""";
        var path = Path.Combine(_tempDir, "model.gltf");
        File.WriteAllText(path, json);

        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportFileTooLarge, res.Error!.Code);
    }

    [Theory]
    [InlineData(4, 150_003)] // TRIANGLES => 50,001
    [InlineData(5, 50_003)]  // TRIANGLE_STRIP => 50,001
    [InlineData(6, 50_003)]  // TRIANGLE_FAN => 50,001
    public void Validate_TriangleLimitExceeded_AllModesRejected(int mode, int count)
    {
        var json = $$"""
        {
          "asset": { "version": "2.0" },
          "accessors": [{ "componentType": 5126, "count": {{count}}, "type": "VEC3" }],
          "meshes": [{ "primitives": [{ "mode": {{mode}}, "attributes": { "POSITION": 0 } }] }]
        }
        """;
        var path = Path.Combine(_tempDir, $"tris_{mode}.glb");
        File.WriteAllBytes(path, BuildGlb(json, []));

        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportTriangleLimitExceeded, res.Error!.Code);
    }

    [Fact]
    public void Validate_MoreThan16ImagesOr16Textures_ReturnsTextureLimitExceeded()
    {
        var pngB64 = Convert.ToBase64String(MakePng(8, 8));
        var imgs = string.Join(",", Enumerable.Range(0, 17).Select(_ => $$"""{"uri":"data:image/png;base64,{{pngB64}}"}"""));
        var jsonImgs = $$"""{"asset":{"version":"2.0"},"images":[{{imgs}}]}""";
        var p1 = Path.Combine(_tempDir, "imgs17.glb");
        File.WriteAllBytes(p1, BuildGlb(jsonImgs, []));
        Assert.Equal(ErrorCode.ImportTextureLimitExceeded, _validator.Validate(p1).Error!.Code);

        var texs = string.Join(",", Enumerable.Range(0, 17).Select(_ => """{"source":0}"""));
        var jsonTexs = $$"""{"asset":{"version":"2.0"},"images":[{"uri":"data:image/png;base64,{{pngB64}}"}],"textures":[{{texs}}]}""";
        var p2 = Path.Combine(_tempDir, "texs17.glb");
        File.WriteAllBytes(p2, BuildGlb(jsonTexs, []));
        Assert.Equal(ErrorCode.ImportTextureLimitExceeded, _validator.Validate(p2).Error!.Code);
    }

    [Fact]
    public void Validate_PngJpegWebpOver2048_ReturnsResolutionExceeded()
    {
        TestImageBytes(MakePng(2049, 16), "image/png", ErrorCode.ImportTextureResolutionExceeded);
        TestImageBytes(MakeJpeg(16, 2049), "image/jpeg", ErrorCode.ImportTextureResolutionExceeded);
        TestImageBytes(MakeWebpVp8(2049, 16), "image/webp", ErrorCode.ImportTextureResolutionExceeded);
        TestImageBytes(MakeWebpVp8L(16, 2049), "image/webp", ErrorCode.ImportTextureResolutionExceeded);
        TestImageBytes(MakeWebpVp8X(2049, 2049), "image/webp", ErrorCode.ImportTextureResolutionExceeded);
    }

    [Theory]
    [InlineData("../secret.bin")]
    [InlineData("%2e%2e/secret.bin")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\Windows\\system32\\cmd.exe")]
    [InlineData("https://example.com/model.bin")]
    [InlineData("file:///C:/temp/x.bin")]
    public void Validate_UnsafeUri_ReturnsUnsafePathReference(string uri)
    {
        var escaped = JsonSerializer.Serialize(uri);
        var json = $$"""{"asset":{"version":"2.0"},"buffers":[{"uri":{{escaped}},"byteLength":4}]}""";
        var path = Path.Combine(_tempDir, $"unsafe_{Guid.NewGuid():N}.gltf");
        File.WriteAllText(path, json);

        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportUnsafePathReference, res.Error!.Code);
    }

    [Fact]
    public void Validate_MissingExternalResource_ReturnsExternalResourceMissing()
    {
        var json = """{"asset":{"version":"2.0"},"buffers":[{"uri":"missing.bin","byteLength":4}]}""";
        var path = Path.Combine(_tempDir, "missing_ref.gltf");
        File.WriteAllText(path, json);

        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.ImportExternalResourceMissing, res.Error!.Code);
    }

    private void TestImageBytes(byte[] imgBytes, string mime, ErrorCode expected)
    {
        var b64 = Convert.ToBase64String(imgBytes);
        var json = $$"""{"asset":{"version":"2.0"},"images":[{"uri":"data:{{mime}};base64,{{b64}}"}]}""";
        var path = Path.Combine(_tempDir, $"img_{Guid.NewGuid():N}.glb");
        File.WriteAllBytes(path, BuildGlb(json, []));
        var res = _validator.Validate(path);
        Assert.False(res.IsSuccess, $"Expected {expected} for {mime}");
        Assert.Equal(expected, res.Error!.Code);
    }

    private static byte[] BuildGlb(string json, byte[] bin)
    {
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var jsonPad = (4 - (jsonBytes.Length % 4)) % 4;
        var jsonChunkLen = jsonBytes.Length + jsonPad;

        var hasBin = bin.Length > 0;
        var binPad = hasBin ? (4 - (bin.Length % 4)) % 4 : 0;
        var binChunkLen = hasBin ? bin.Length + binPad : 0;

        var totalLen = 12 + 8 + jsonChunkLen + (hasBin ? 8 + binChunkLen : 0);
        var buf = new byte[totalLen];
        var span = buf.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span[0..4], 0x46546C67u);
        BinaryPrimitives.WriteUInt32LittleEndian(span[4..8], 2u);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..12], (uint)totalLen);

        var offset = 12;
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset, 4), (uint)jsonChunkLen);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset + 4, 4), 0x4E4F534Au);
        offset += 8;
        jsonBytes.CopyTo(span.Slice(offset, jsonBytes.Length));
        for (var i = 0; i < jsonPad; i++) buf[offset + jsonBytes.Length + i] = 0x20;
        offset += jsonChunkLen;

        if (hasBin)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset, 4), (uint)binChunkLen);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(offset + 4, 4), 0x004E4942u);
            offset += 8;
            bin.CopyTo(span.Slice(offset, bin.Length));
        }

        return buf;
    }

    private static byte[] MakePng(int w, int h)
    {
        var b = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(8, 4), 13u);
        b[12] = (byte)'I'; b[13] = (byte)'H'; b[14] = (byte)'D'; b[15] = (byte)'R';
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16, 4), w);
        BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(20, 4), h);
        return b;
    }

    private static byte[] MakeJpeg(int w, int h)
    {
        var b = new byte[12];
        b[0] = 0xFF; b[1] = 0xD8; // SOI
        b[2] = 0xFF; b[3] = 0xC0; // SOF0
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(4, 2), 8);
        b[6] = 8;
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(7, 2), (ushort)h);
        BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(9, 2), (ushort)w);
        return b;
    }

    private static byte[] MakeWebpVp8(int w, int h)
    {
        var b = new byte[30];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4, 4), 22u);
        Encoding.ASCII.GetBytes("WEBP").CopyTo(b, 8);
        Encoding.ASCII.GetBytes("VP8 ").CopyTo(b, 12);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(16, 4), 10u);
        b[23] = 0x9D; b[24] = 0x01; b[25] = 0x2A;
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(26, 2), (ushort)(w & 0x3FFF));
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(28, 2), (ushort)(h & 0x3FFF));
        return b;
    }

    private static byte[] MakeWebpVp8L(int w, int h)
    {
        var b = new byte[25];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4, 4), 17u);
        Encoding.ASCII.GetBytes("WEBP").CopyTo(b, 8);
        Encoding.ASCII.GetBytes("VP8L").CopyTo(b, 12);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(16, 4), 5u);
        b[20] = 0x2F;
        uint bits = (uint)(w - 1) | ((uint)(h - 1) << 14);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(21, 4), bits);
        return b;
    }

    private static byte[] MakeWebpVp8X(int w, int h)
    {
        var b = new byte[30];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(b, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4, 4), 22u);
        Encoding.ASCII.GetBytes("WEBP").CopyTo(b, 8);
        Encoding.ASCII.GetBytes("VP8X").CopyTo(b, 12);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(16, 4), 10u);
        var wm = w - 1;
        var hm = h - 1;
        b[24] = (byte)(wm & 0xFF);
        b[25] = (byte)((wm >> 8) & 0xFF);
        b[26] = (byte)((wm >> 16) & 0xFF);
        b[27] = (byte)(hm & 0xFF);
        b[28] = (byte)((hm >> 8) & 0xFF);
        b[29] = (byte)((hm >> 16) & 0xFF);
        return b;
    }
}
