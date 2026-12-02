/* =====================================================================
   Session 11 | Slide 20 and homework: "Identify one index that would support your endpoint"
   Endpoint: GET /api/tasks?status=Pending&sortBy=DueDate  ->  WHERE Status = 1 ORDER BY DueDate, Id
   Run scripts/bulk-data.sql first, then run the steps one at a time with "Include Actual Execution Plan" on.
   ===================================================================== */
USE TaskDbSession11;
GO
SET STATISTICS IO ON;
GO

-- 1. WITHOUT the index (EF Core's migration creates IX_Tasks_Status_DueDate; drop it to compare)
DROP INDEX IF EXISTS IX_Tasks_Status_DueDate ON dbo.Tasks;
GO
SELECT Id, Title FROM dbo.Tasks WHERE Status = 1 ORDER BY DueDate, Id
OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY;
-- Look at the plan: a Clustered Index Scan plus a Sort. Note "logical reads" in the Messages tab.
GO

-- 2. WITH the composite index: equality column first (Status), then the sort column (DueDate)
CREATE INDEX IX_Tasks_Status_DueDate ON dbo.Tasks (Status, DueDate);
GO
SELECT Id, Title FROM dbo.Tasks WHERE Status = 1 ORDER BY DueDate, Id
OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY;
-- Now: an Index Seek that reads rows already in DueDate order, and no Sort. Compare the logical reads.
GO

-- 3. The cost (slide 20): every INSERT/UPDATE/DELETE must also maintain the index. Index only what you query.
SET STATISTICS IO OFF;
GO
