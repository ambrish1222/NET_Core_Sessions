-- Slide 16, step 8: "Verify database state".
-- Run in SSMS / Azure Data Studio against TaskDbSession17 AFTER the Postman collection ran.
-- The collection creates tasks titled 'Postman task ...' and 'Conflict test task' and deletes them again.

-- Expected: 0 rows. Anything here means a delete step did not run (or failed).
SELECT Id, Title, Status, UserId
FROM   Tasks
WHERE  Title LIKE 'Postman task%' OR Title = 'Conflict test task';

-- Overview: how many tasks per user and status (the demo seed has 9 tasks).
SELECT u.Username, t.Status, COUNT(*) AS Tasks
FROM   Tasks t
LEFT JOIN Users u ON u.Id = t.UserId
GROUP BY u.Username, t.Status
ORDER BY u.Username, t.Status;
