using System.Globalization;

namespace Learniverse.Application.Common.Constants;

public static class CourseCacheKeys
{
    public const string PublicListTag = "courses:public-list";

    public static string PublicList(
        int pageNumber,
        int pageSize,
        string? search,
        Guid? categoryId)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? string.Empty
            : Uri.EscapeDataString(search.Trim().ToLowerInvariant());
        var category = categoryId?.ToString() ?? "all";

        return string.Create(
            CultureInfo.InvariantCulture,
            $"courses:public-list:v2:page:{pageNumber}:size:{pageSize}:search:{normalizedSearch}:category:{category}");
    }
}
