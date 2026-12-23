namespace Api.Modules
{
    // Optional range paging on list endpoints, compatible with the
    // react-admin convention already sent by the admin panel:
    //   GET /tools?_start=0&_end=25   (end exclusive)
    // When the range is absent the endpoint returns the full list as before.
    public static class Pagination
    {
        public const int MaxPageSize = 500;

        public static bool IsRequested(int? start, int? end)
            => start.HasValue && end.HasValue && end.Value > start.Value;

        public static (int Skip, int Take) ToRange(int start, int end)
        {
            var skip = Math.Max(start, 0);
            var take = Math.Clamp(end - skip, 1, MaxPageSize);
            return (skip, take);
        }

        /// <summary>
        /// Порція, яку може вирізати сама база: просять лише «з, скільки» у звичному порядку списку
        /// (<paramref name="sort"/>), без пошуку й фільтрів, крім <paramref name="handled"/>. Інші
        /// порції, як і раніше, ріже <see cref="ListChunkFilter"/> по всьому списку.
        /// </summary>
        public static bool TryDatabaseChunk(
            HttpContext context, string sort, bool descending, out int skip, out int take, params string[] handled)
        {
            var query = context.Request.Query;
            _ = int.TryParse(query["_from"], out skip);
            skip = Math.Max(skip, 0);
            if (!int.TryParse(query["_take"], out take) || take <= 0
                || query["_sort"] != sort
                || query["_order"].ToString().Equals("DESC", StringComparison.OrdinalIgnoreCase) != descending
                || query.Keys.Any(k => k is not ("_from" or "_take" or "_sort" or "_order") && !handled.Contains(k)))
                return false;

            take = Math.Min(take, 5000);
            context.Items[ListChunkFilter.AlreadyChunked] = true;
            return true;
        }

        public static void SetContentRange(HttpResponse response, int from, int count, int total)
        {
            var to = count == 0 ? from : from + count - 1;
            response.Headers.ContentRange = $"items {from}-{to}/{total}";
        }
    }
}
