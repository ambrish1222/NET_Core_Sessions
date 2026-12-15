namespace TaskMaster.Api.Domain.Enums;

// Named TaskItemStatus because System.Threading.Tasks.TaskStatus exists (CS0104 with ImplicitUsings).
// EF Core stores the number, so these values match the SQL codes from Session 9. Never renumber a stored enum.
public enum TaskItemStatus
{
    Pending = 1,
    InProgress = 2,
    Completed = 3
}
