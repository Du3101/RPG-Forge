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
}
