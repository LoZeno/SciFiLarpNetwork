using Marten.Pagination;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

internal static class PagedQueryExtensions
{
    extension<T>(IQueryable<T> orderedRows) where T : notnull
    {
        /// <summary>
        /// One page of the rows, which must be in order already. A page past the end, as one becomes when its last row goes or
        /// a reload keeps an old page number, answers with the last page there is, under its own number.
        /// </summary>
        public async Task<IPagedList<T>> ToExistingPageAsync(int pageNumber, int pageSize, CancellationToken cancellationToken)
        {
            var page = await orderedRows.ToPagedListAsync(Math.Max(1, pageNumber), pageSize, cancellationToken);
            if (page.Count > 0 || page.PageNumber == 1)
            {
                return page;
            }

            // Marten counts the total from the rows of the page, so an empty page counts none and the first one counts all.
            var first = await orderedRows.ToPagedListAsync(1, pageSize, cancellationToken);
            return first.PageCount > 1
                ? await orderedRows.ToPagedListAsync((int)first.PageCount, pageSize, cancellationToken)
                : first;
        }
    }
}
