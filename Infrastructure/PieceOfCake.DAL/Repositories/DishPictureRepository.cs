using Microsoft.EntityFrameworkCore;
using PieceOfCake.Core.Common.Persistence;
using PieceOfCake.Core.DishFeature.Entities;

namespace PieceOfCake.DAL.Repositories;

internal class DishPictureRepository(PocDbContext context) : GenericRepository<DishPicture>(context), IDishPictureRepository
{
    private readonly PocDbContext _context = context;

    public Task<byte[]?> GetContentAsync (Guid id, bool isSmall, CancellationToken cancellationToken)
    {
        // Two queries, so the database doesn't read the version that nobody asked for.
        var content = _context.Set<DishPictureContent>().Where(x => x.Id == id);
        return (isSmall ? content.Select(x => x.Small) : content.Select(x => x.Large)).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<long> GetUploadedBytesAsync (Guid uploaderId, CancellationToken cancellationToken) =>
        _context.Set<DishPicture>().Where(x => x.UploaderId == uploaderId).SumAsync(x => (long)x.Size, cancellationToken);

    public Task DeleteUnusedAsync (DateTimeOffset uploadedBefore, CancellationToken cancellationToken) =>
        _context.Set<DishPicture>().Where(x => x.DishId == null && x.UploadedAt < uploadedBefore).ExecuteDeleteAsync(cancellationToken);
}
