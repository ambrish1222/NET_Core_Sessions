using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskMaster.Api.Domain.Exceptions;
using TaskMaster.Api.Errors;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// Slide 19: business errors versus system errors. The mapping from exception to status code is a pure function,
/// so it is the cheapest and most valuable thing to test: no HTTP, no database, no mocks.
/// </summary>
[Trait("Category", "Unit")]
public class ApiErrorMapperTests
{
    public static IEnumerable<object[]> Cases() => new[]
    {
        new object[] { new ForbiddenException("no"), 403, LogLevel.Warning },
        new object[] { new ConcurrencyConflictException("stale"), 409, LogLevel.Warning },
        new object[] { new ArgumentException("bad input"), 400, LogLevel.Warning },
        new object[] { new BadHttpRequestException("too big", 413), 413, LogLevel.Warning },
        new object[] { new BadHttpRequestException("broken", 400), 400, LogLevel.Warning },
        new object[] { new InvalidOperationException("boom"), 500, LogLevel.Error },
        new object[] { new NullReferenceException(), 500, LogLevel.Error },
        new object[] { new TimeoutException("db"), 500, LogLevel.Error },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Map_ReturnsTheExpectedStatusAndLogLevel(Exception exception, int expectedStatus, LogLevel expectedLevel)
    {
        var error = ApiErrorMapper.Map(exception);

        Assert.Equal(expectedStatus, error.Status);
        Assert.Equal(expectedLevel, error.LogLevel);
    }

    [Fact]
    public void Map_TreatsAnArgumentExceptionSubclassAsAnUnexpectedFailure()
    {
        // ArgumentNullException messages come from framework code ("Value cannot be null (Parameter 'x')"): not for clients.
        var error = ApiErrorMapper.Map(new ArgumentNullException("secretParameterName"));

        Assert.Equal(500, error.Status);
        Assert.DoesNotContain("secretParameterName", error.Detail);
    }

    [Fact]
    public void Map_ReturnsOurMessage_ForExpectedErrors()
    {
        Assert.Equal("Due date cannot be in the past.", ApiErrorMapper.Map(new ArgumentException("Due date cannot be in the past.")).Detail);
        Assert.Equal("You may not.", ApiErrorMapper.Map(new ForbiddenException("You may not.")).Detail);
    }

    [Fact]
    public void Map_NeverReturnsTheExceptionMessage_ForUnexpectedFailures()
    {
        var error = ApiErrorMapper.Map(new InvalidOperationException("Server=prod-sql;Password=hunter2;"));

        Assert.Equal(ApiErrorMapper.InternalDetail, error.Detail);
        Assert.DoesNotContain("hunter2", error.Detail);
        Assert.DoesNotContain("hunter2", error.Title);
    }

    [Fact]
    public void Map_DoesNotTurnADatabaseFailureIntoAConflict_WhenItIsNotAConstraintViolation()
    {
        // A timeout or deadlock can also arrive as DbUpdateException. That is a system error (500), not "the caller can fix it".
        var error = ApiErrorMapper.Map(new DbUpdateException("save failed", new TimeoutException()));

        Assert.Equal(500, error.Status);
    }
}
