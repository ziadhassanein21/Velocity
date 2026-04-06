using Microsoft.AspNetCore.Mvc.Rendering;
using MvcProject.Models.Domain;
using MvcProject.Models.Enums;
using ProjectTask = MvcProject.Models.Domain.ProjectTask;

namespace MvcProject.ViewModels.ProjectTask
{
    public class KanbanBoardViewModel
    {
        public List<MvcProject.Models.Domain.ProjectTask> ToDoTasks { get; set; } = new();
        public List<MvcProject.Models.Domain.ProjectTask> InProgressTasks { get; set; } = new();
        public List<MvcProject.Models.Domain.ProjectTask> ReviewTasks { get; set; } = new();
        public List<MvcProject.Models.Domain.ProjectTask> DoneTasks { get; set; } = new();
        
        public int? SelectedProjectId { get; set; }
        public List<SelectListItem> ProjectOptions { get; set; } = new();
        
        public int TotalTasks => ToDoTasks.Count + InProgressTasks.Count + ReviewTasks.Count + DoneTasks.Count;
    }

    public class KanbanUpdateRequest
    {
        public int TaskId { get; set; }
        public int ProjectId { get; set; }
        public MvcProject.Models.Enums.TaskStatus NewStatus { get; set; }
    }

    public class KanbanTaskCard
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public MvcProject.Models.Enums.TaskStatus Status { get; set; }
        public MvcProject.Models.Enums.TaskPriority Priority { get; set; }
        public DateTime? Deadline { get; set; }
        public int ProjectId { get; set; }
        public string ProjectTitle { get; set; } = string.Empty;
        public string AssignedToName { get; set; } = string.Empty;
        public string AssignedToAvatar { get; set; } = string.Empty;
        public bool IsOverdue => Deadline.HasValue && Deadline.Value.Date < DateTime.Today && Status != MvcProject.Models.Enums.TaskStatus.Done;
    }
}
