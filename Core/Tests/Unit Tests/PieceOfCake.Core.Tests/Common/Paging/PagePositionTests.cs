using System.Buffers.Text;
using System.Text;
using PieceOfCake.Core.Common.Paging;

namespace PieceOfCake.Core.Tests.Common.Paging;

public class PagePositionTests : TestsBase
{
    [Theory]
    [InlineData(0, "Rice")]
    [InlineData(5, "Таратор с копър")]
    [InlineData(2, "Salt | pepper")]
    public void Token_Should_Lead_Back_To_The_Same_Position (int rank, string name)
    {
        var position = new PagePosition(rank, name, Guid.NewGuid());

        var token = position.ToToken();

        Assert.Equal(position, PagePosition.FromToken(token, Resources).Value);
        // It goes into an address.
        Assert.Equal(token, Uri.EscapeDataString(token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("0|not-an-id|Rice")]
    [InlineData("-1|0123456789abcdef0123456789abcdef|Rice")]
    [InlineData("first|0123456789abcdef0123456789abcdef|Rice")]
    [InlineData("0|0123456789abcdef0123456789abcdef")]
    public void Token_With_Something_Else_Should_Be_Refused (string content)
    {
        AssertRefused(Base64Url.EncodeToString(Encoding.UTF8.GetBytes(content)));
    }

    [Theory]
    [InlineData("?")]
    [InlineData("a")]
    [InlineData("не е код")]
    public void Token_That_Is_No_Code_Should_Be_Refused (string token) => AssertRefused(token);

    private void AssertRefused (string token)
    {
        var result = PagePosition.FromToken(token, Resources);

        Assert.True(result.IsFailure);
        Assert.Equal("The list can't continue from here. Load it again from the start.", result.Error);
    }
}
