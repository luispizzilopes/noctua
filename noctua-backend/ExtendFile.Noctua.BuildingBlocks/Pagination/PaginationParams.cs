namespace ExtendFile.Noctua.BuildingBlocks.Pagination;

public class PaginationParams
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = DefaultPageSize;

    public int FinalPage => Page < 1 ? 1 : Page;

    public int FinalSize => PageSize switch
    {
        < 1 => DefaultPageSize,
        > MaxPageSize => MaxPageSize,
        _ => PageSize
    };

    public int Skip => (FinalPage - 1) * FinalSize;
}
