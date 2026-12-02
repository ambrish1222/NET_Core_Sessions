/* =====================================================================
   Session 12 | Exercise 1 | Sample data AFTER "dotnet ef database update"
   Database: TaskDbSession12.  Status 1=Pending 2=InProgress 3=Completed, Priority 1=Low 2=Medium 3=High.
   30 tasks (enough to see pagination), 2 users. Safe to run twice. RowVersion is filled in by SQL Server.
   ===================================================================== */
USE TaskDbSession12;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
    INSERT INTO dbo.Users (Name) VALUES (N'Asha Verma'), (N'Rohan Mehta');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Tasks)
BEGIN
    DECLARE @asha  INT = (SELECT Id FROM dbo.Users WHERE Name = N'Asha Verma');
    DECLARE @rohan INT = (SELECT Id FROM dbo.Users WHERE Name = N'Rohan Mehta');

    INSERT INTO dbo.Tasks (Title, Status, Priority, DueDate, CreatedAt, UserId)
    VALUES
        (N'Finish the Task API',      2, 3, DATEADD(DAY,  2, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha),
        (N'Review all CRUD endpoints', 1, 2, DATEADD(DAY,  3, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha),
        (N'Verify migrations',         1, 2, NULL,                               SYSUTCDATETIME(), @rohan),
        (N'Prepare the 5-minute demo', 1, 3, DATEADD(DAY,  6, SYSUTCDATETIME()), SYSUTCDATETIME(), @rohan),
        (N'Week 3 recap',              3, 1, DATEADD(DAY, -1, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha),
        (N'Unassigned task',           1, 1, NULL,                               SYSUTCDATETIME(), NULL);

    ;WITH n AS (SELECT 1 AS i UNION ALL SELECT i + 1 FROM n WHERE i < 24)
    INSERT INTO dbo.Tasks (Title, Status, Priority, DueDate, CreatedAt, UserId)
    SELECT CONCAT(N'Generated task ', i),
           (i % 3) + 1,
           ((i / 3) % 3) + 1,
           CASE WHEN i % 4 = 0 THEN NULL ELSE DATEADD(DAY, i - 10, SYSUTCDATETIME()) END,
           SYSUTCDATETIME(),
           CASE WHEN i % 2 = 0 THEN @asha ELSE @rohan END
    FROM n;
END
GO

SELECT t.Id, t.Title, t.Status, t.Priority, t.DueDate, u.Name AS Owner, t.RowVersion
FROM dbo.Tasks AS t LEFT JOIN dbo.Users AS u ON u.Id = t.UserId
ORDER BY t.Id;
GO
