/* =====================================================================
   Session 11 | Exercise 1 | Sample data AFTER "dotnet ef database update"
   Database: TaskDbSession11.  Status 1=Pending 2=InProgress 3=Completed, Priority 1=Low 2=Medium 3=High.
   Creates 3 categories, 2 users, 6 hand-made tasks and 24 generated ones (30 in total, enough to page through).
   Safe to run twice: it does nothing if the tables already have rows.
   ===================================================================== */
USE TaskDbSession11;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
    INSERT INTO dbo.Categories (Name, Description)
    VALUES (N'Development', N'Feature work'), (N'Bug Fix', N'Defects'), (N'DevOps', N'Build and deploy');

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
    INSERT INTO dbo.Users (Name) VALUES (N'Asha Verma'), (N'Rohan Mehta');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Tasks)
BEGIN
    DECLARE @dev INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Development');
    DECLARE @bug INT = (SELECT Id FROM dbo.Categories WHERE Name = N'Bug Fix');
    DECLARE @ops INT = (SELECT Id FROM dbo.Categories WHERE Name = N'DevOps');
    DECLARE @asha INT = (SELECT Id FROM dbo.Users WHERE Name = N'Asha Verma');
    DECLARE @rohan INT = (SELECT Id FROM dbo.Users WHERE Name = N'Rohan Mehta');

    INSERT INTO dbo.Tasks (Title, Status, Priority, DueDate, CreatedAt, UserId, CategoryId)
    VALUES
        (N'Learn EF Core relationships', 1, 3, DATEADD(DAY,  2, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha,  @dev),
        (N'Fix login timeout',           2, 3, DATEADD(DAY,  1, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha,  @bug),
        (N'Write pagination',            1, 2, DATEADD(DAY,  7, SYSUTCDATETIME()), SYSUTCDATETIME(), @rohan, @dev),
        (N'Set up CI pipeline',          1, 3, NULL,                               SYSUTCDATETIME(), @rohan, @ops),
        (N'Review N+1 queries',          3, 2, DATEADD(DAY, -2, SYSUTCDATETIME()), SYSUTCDATETIME(), @asha,  @dev),
        (N'Unassigned, uncategorised',   1, 1, NULL,                               SYSUTCDATETIME(), NULL,   NULL);

    ;WITH n AS (SELECT 1 AS i UNION ALL SELECT i + 1 FROM n WHERE i < 24)
    INSERT INTO dbo.Tasks (Title, Status, Priority, DueDate, CreatedAt, UserId, CategoryId)
    SELECT CONCAT(N'Generated task ', i),
           (i % 3) + 1,
           ((i / 3) % 3) + 1,
           CASE WHEN i % 4 = 0 THEN NULL ELSE DATEADD(DAY, i - 10, SYSUTCDATETIME()) END,
           SYSUTCDATETIME(),
           CASE WHEN i % 2 = 0 THEN @asha ELSE @rohan END,
           CASE i % 3 WHEN 0 THEN @dev WHEN 1 THEN @bug ELSE NULL END
    FROM n;
END
GO

SELECT t.Id, t.Title, t.Status, t.Priority, u.Name AS Owner, c.Name AS Category
FROM dbo.Tasks AS t
LEFT JOIN dbo.Users AS u ON u.Id = t.UserId
LEFT JOIN dbo.Categories AS c ON c.Id = t.CategoryId
ORDER BY t.Id;
GO
