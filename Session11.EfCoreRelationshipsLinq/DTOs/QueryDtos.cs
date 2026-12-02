namespace TaskMaster.Api.DTOs;

/// <summary>Lightweight list item that includes the category name (exercise sheet, Exercise 2).</summary>
public record TaskSummaryDto(int Id, string Title, string Status, string CategoryName);

/// <summary>Only Id + Title + Status (slide 24, Exercise 2).</summary>
public record TaskBriefDto(int Id, string Title, string Status);

/// <summary>Result of the N+1 demo (slide 19).</summary>
public record UserTaskCountDto(string UserName, int TaskCount);
