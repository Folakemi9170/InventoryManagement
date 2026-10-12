namespace InventoryManagement.Helpers
{
    public class PaginatedList<T>
    {
        public List<T> Items { get; private set; }
        public int PageIndex { get; private set; }
        public int TotalPages { get; private set; }
        public int TotalCount { get; private set; }
        public int PageSize { get; private set; }

        public bool HasPreviousPage => PageIndex > 1;
        public bool HasNextPage => PageIndex < TotalPages;

        public int FirstItem => Math.Min((PageIndex - 1) * PageSize + 1, TotalCount);
        public int LastItem => Math.Min(PageIndex * PageSize, TotalCount);

        private PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
        {
            Items = items;
            TotalCount = count;
            PageIndex = pageIndex;
            PageSize = pageSize;
            TotalPages = (int)Math.Ceiling(count / (double)pageSize);
        }

        public static PaginatedList<T> Create(IEnumerable<T> source, int pageIndex, int pageSize)
        {
            var list = source.ToList();
            var count = list.Count;
            var items = list
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .ToList();
            return new PaginatedList<T>(items, count, pageIndex, pageSize);
        }


        public List<int?> PageNumbers()
        {
            var pages = new List<int?>();
            if (TotalPages <= 7)
            {
                for (int i = 1; i <= TotalPages; i++) pages.Add(i);
                return pages;
            }

            pages.Add(1);
            if (PageIndex > 3) pages.Add(null);

            for (int i = Math.Max(2, PageIndex - 1);
                     i <= Math.Min(TotalPages - 1, PageIndex + 1); i++)
                pages.Add(i);

            if (PageIndex < TotalPages - 2) pages.Add(null);
            pages.Add(TotalPages);
            return pages;
        }
    }
}
