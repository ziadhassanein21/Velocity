using Microsoft.AspNetCore.Mvc.Rendering;
using MvcProject.Models.Domain;
using MvcProject.Models.Enums;
using ProjectTask = MvcProject.Models.Domain.ProjectTask;

namespace MvcProject.ViewModels.ProjectTask
{
    public class AllTasksViewModel
    {
        public List<MvcProject.Models.Domain.ProjectTask> PresentTasks { get; set; } = new();
        public List<MvcProject.Models.Domain.ProjectTask> PastTasks { get; set; } = new();
        public string? SearchTerm { get; set; }
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalPresentTasks { get; set; }
        public int TotalPastTasks { get; set; }

        // Filter properties
        public MvcProject.Models.Enums.TaskStatus? StatusFilter { get; set; }
        public MvcProject.Models.Enums.TaskPriority? PriorityFilter { get; set; }
        public int? ProjectFilter { get; set; }
        public string? AssignedToFilter { get; set; }
        public DateTime? DueDateFilter { get; set; }
        public bool? OverdueOnly { get; set; }

        // Filter options
        public List<SelectListItem> StatusOptions { get; set; } = new();
        public List<SelectListItem> PriorityOptions { get; set; } = new();
        public List<SelectListItem> ProjectOptions { get; set; } = new();
        public List<SelectListItem> AssignedToOptions { get; set; } = new();

        // Helper property
        public bool HasActiveFilters => !string.IsNullOrWhiteSpace(SearchTerm) || 
                                     StatusFilter.HasValue || 
                                     PriorityFilter.HasValue || 
                                     ProjectFilter.HasValue || 
                                     !string.IsNullOrWhiteSpace(AssignedToFilter) || 
                                     DueDateFilter.HasValue || 
                                     OverdueOnly == true;
    }
}
