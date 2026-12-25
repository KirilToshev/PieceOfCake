using PieceOfCake.Core.Common.Specifications;
using System.Linq.Expressions;

namespace PieceOfCake.Core.Tests.Common.Specifications;

public class SpecificationTests
{
    private class LongerThan(int length) : Specification<string>
    {
        public override Expression<Func<string, bool>> ToExpression () => text => text.Length > length;
    }

    // The nested lambda has a parameter of the same type as the outer one.
    private class ContainedInAny(params string[] others) : Specification<string>
    {
        public override Expression<Func<string, bool>> ToExpression () => text => others.Any(other => other.Contains(text));
    }

    [Theory]
    [InlineData("cake", true)]
    [InlineData("pie", false)]
    [InlineData("bread", false)]
    public void And_Should_Require_Both (string text, bool expected)
    {
        var sut = new LongerThan(3).And(new ContainedInAny("pancake"));

        Assert.Equal(expected, sut.IsSatisfiedBy(text));
    }

    [Theory]
    [InlineData("pan", true)]
    [InlineData("bread", true)]
    [InlineData("pie", false)]
    public void Or_Should_Require_At_Least_One (string text, bool expected)
    {
        var sut = new LongerThan(3).Or(new ContainedInAny("pancake"));

        Assert.Equal(expected, sut.IsSatisfiedBy(text));
    }
}
