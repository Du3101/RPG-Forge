using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class SafePathValidatorTests
{
    [Theory]
    [InlineData("textures/face/eyes_determined.png")]
    [InlineData("textures/upper_jacket.png")]
    public void IsSafeRelativeTexturePath_AllowsValidPngPaths(string path)
    {
        Assert.True(SafePathValidator.IsSafeRelativeTexturePath(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../evil.png")]
    [InlineData("textures/../../evil.png")]
    [InlineData("/abs/face.png")]
    [InlineData("\\abs\\face.png")]
    [InlineData("C:evil.png")]
    [InlineData("C:/evil.png")]
    [InlineData("models/body_a_base.glb")]
    [InlineData("textures/face.jpg")]
    public void IsSafeRelativeTexturePath_RejectsTraversalAndWrongExtension(string path)
    {
        Assert.False(SafePathValidator.IsSafeRelativeTexturePath(path));
        Assert.Null(SafePathValidator.CombineTextureUnderRoot(Path.GetTempPath(), path));
    }

    [Fact]
    public void IsSafeRelativeModelPath_RejectsPngExtension()
    {
        Assert.False(SafePathValidator.IsSafeRelativeModelPath("textures/face/eyes_determined.png"));
        Assert.Null(SafePathValidator.CombineUnderRoot(Path.GetTempPath(), "textures/face/eyes_determined.png"));
    }

    [Theory]
    [InlineData("buffer.bin")]
    [InlineData("textures/albedo.png")]
    [InlineData("textures/diffuse.jpg")]
    [InlineData("textures/norm.jpeg")]
    [InlineData("textures/atlas.webp")]
    public void IsSafeRelativeGltfResourcePath_AllowsExpectedExtensions(string path)
    {
        Assert.True(SafePathValidator.IsSafeRelativeGltfResourcePath(path));
        Assert.NotNull(SafePathValidator.CombineAllowedResourceUnderRoot(Path.GetTempPath(), path));
    }

    [Theory]
    [InlineData("../escape.bin")]
    [InlineData("%2e%2e/escape.png")]
    [InlineData("textures/%2e%2e%2fsecret.png")]
    [InlineData("https://evil.example/a.png")]
    [InlineData("http://evil.example/a.bin")]
    [InlineData("file:///c:/windows/system32/x.png")]
    [InlineData("ftp://host/x.bin")]
    [InlineData("/abs/a.bin")]
    [InlineData("C:\\abs\\a.png")]
    [InlineData("script.exe")]
    [InlineData("payload.glb")]
    public void TryDecodeAndCheckNoTraversal_AndResourceValidator_RejectUnsafeUris(string uri)
    {
        Assert.False(SafePathValidator.TryDecodeAndCheckNoTraversal(uri, out _) && SafePathValidator.IsSafeRelativeGltfResourcePath(uri));
    }
}
