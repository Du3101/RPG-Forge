using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class ProjectNameTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WhenEmptyOrWhitespace_ReturnsProjectNameEmpty(string? raw)
    {
        var result = ProjectName.Create(raw);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ProjectNameEmpty, result.Error?.Code);
    }

    [Fact]
    public void Create_WhenLongerThan80Chars_ReturnsProjectNameTooLong()
    {
        var result = ProjectName.Create(new string('A', 81));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ProjectNameTooLong, result.Error?.Code);
    }

    [Theory]
    [InlineData("Mesa<1>")]
    [InlineData("Mesa:Teste")]
    [InlineData("Mesa/Teste")]
    [InlineData("Mesa\\Teste")]
    [InlineData("Mesa?")]
    [InlineData("Mesa.")]
    [InlineData("CON")]
    [InlineData("prn")]
    [InlineData("AUX.txt")]
    [InlineData("COM1")]
    [InlineData("LPT9")]
    public void Create_WhenInvalidCharsOrReserved_ReturnsProjectNameInvalidChars(string raw)
    {
        var result = ProjectName.Create(raw);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ProjectNameInvalidChars, result.Error?.Code);
    }

    [Fact]
    public void Create_WhenValidWithOuterSpaces_TrimsAndBuildsSafeFolderName()
    {
        var result = ProjectName.Create("  Investigação Urbana 01  ");

        Assert.True(result.IsSuccess);
        Assert.Equal("Investigação Urbana 01", result.Value!.Value);
        Assert.Equal("investigacao-urbana-01", result.Value.ToFolderName());
    }
}
