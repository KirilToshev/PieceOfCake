using AutoFixture;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.Common.Resources;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.Tests.Common;

public static class Extensions
{
    public static IEnumerable<T> RandomOfList<T>(this Fixture fixture, params T[]  objects)
    {
        var random = new Random();
        var distinct = objects.Distinct().ToArray();
        var randomLength = random.Next(1, distinct.Length + 1);
        if (randomLength == distinct.Length)
            return distinct;

        var list = new HashSet<T>();
        while (list.Count() < randomLength)
        {
            var randomIndex = random.Next(0, distinct.Length);
            var item = distinct[randomIndex];
            if (!list.Contains(item)) 
            {
                list.Add(item);
            }
        }
        return list;
    }

    public static T OneOf<T> (this Fixture fixture, params T[] objects)
    {
        var random = new Random();
        var distinct = objects.Distinct().ToArray();
        var randomIndex = random.Next(0, distinct.Length);
        return distinct[randomIndex];
    }

    /// <summary>
    /// Random serving size that <c>Dish</c> accepts: from 1 to 254.
    /// </summary>
    public static byte CreateServingSize(this Fixture fixture)
        => (byte)Random.Shared.Next(1, byte.MaxValue);

    /// <summary>
    /// What a reviewer does. The fake products are public already, so nothing here waits.
    /// </summary>
    public static Dish MakePublic (this Dish dish, IResources resources, IUnitOfWork uowMock)
    {
        var result = dish.SubmitForApproval(DateTimeOffset.UtcNow);
        if (result.IsSuccess)
            result = dish.ApproveAsync(Guid.NewGuid(), DateTimeOffset.UtcNow, resources, uowMock, CancellationToken.None).GetAwaiter().GetResult();
        return result.IsSuccess ? dish : throw new InvalidOperationException(result.Error);
    }

    public static string CreateStringOfLength(this Fixture fixture, uint length, char value = '|')
    {
        if (length > int.MaxValue)
            length = int.MaxValue;

        return new string(value, (int)length);
    }
}
