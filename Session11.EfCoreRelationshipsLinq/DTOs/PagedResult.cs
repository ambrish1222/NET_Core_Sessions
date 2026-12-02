namespace TaskMaster.Api.DTOs;

/// <summary>Slide 13 / exercise sheet Exercise 3: one page of results plus what a client needs to build a pager.</summary>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages);
