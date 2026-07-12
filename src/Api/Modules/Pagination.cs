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

        public static void SetContentRange(HttpResponse response, int from, int count, int total)
        {
            var to = count == 0 ? from : from + count - 1;
            response.Headers.ContentRange = $"items {from}-{to}/{total}";
        }
    }
}
