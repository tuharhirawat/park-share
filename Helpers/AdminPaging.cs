namespace ParkMitra_BE.Helpers;

public static class AdminPaging
{
    public const int PageSize = 20;
    private const int MaxPage = 100_000;

    public static int NormalizePage(int page) => Math.Clamp(page, 1, MaxPage);
    public static int Skip(int page) => (page - 1) * PageSize;
    public static int TotalPages(int total) => Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
}