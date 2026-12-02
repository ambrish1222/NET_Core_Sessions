/* =====================================================================
   Session 11 | Optional | 100,000 extra tasks, to FEEL why pagination and indexes matter (slides 13, 20)
   Run scripts/sample-data.sql first. Takes a few seconds. To remove them again:
       DELETE FROM dbo.Tasks WHERE Title LIKE N'Bulk task %';
   ===================================================================== */
USE TaskDbSession11;
GO

INSERT INTO dbo.Tasks (Title, Status, Priority, DueDate, CreatedAt, UserId, CategoryId)
SELECT TOP (100000)
       CONCAT(N'Bulk task ', x.n),
       (x.n % 3) + 1,
       ((x.n / 3) % 3) + 1,
       DATEADD(DAY, x.n % 365, SYSUTCDATETIME()),
       SYSUTCDATETIME(),
       (SELECT TOP (1) Id FROM dbo.Users ORDER BY Id),
       (SELECT TOP (1) Id FROM dbo.Categories ORDER BY Id)
FROM (SELECT ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
      FROM sys.all_objects AS a CROSS JOIN sys.all_objects AS b) AS x;
GO

SELECT COUNT(*) AS TotalTasks FROM dbo.Tasks;
GO
