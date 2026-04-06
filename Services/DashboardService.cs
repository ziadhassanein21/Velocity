using MvcProject.Models.Enums;
using MvcProject.Repositories.Interfaces;
using MvcProject.Services.Interfaces;
using MvcProject.ViewModels.Home;
using TaskStatus = MvcProject.Models.Enums.TaskStatus;

namespace MvcProject.Services
{
    public class DashboardService : IDashboardService
    {
        private IUnitOfWork _unitOfWork;
        public DashboardService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<DashboardViewModel> GetDashboardViewModelAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("Value cannot be null or whitespace.", nameof(userId));
            }

            var projects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);
            var completionRates = new List<double>(projects.Count);
            foreach (var project in projects)
            {
                var rate = await _unitOfWork.Tasks.GetUserWeeklyCompletionRateAsync(project.Id, userId);
                completionRates.Add(rate);
            }
            var totalPendingTasks = await _unitOfWork.Tasks.GetTotalPendingTasksCountAsync(userId);
            var recentTasks = await _unitOfWork.Tasks.GetRecentTasksAsync(userId, 3);
            var overdueTasks = await _unitOfWork.Tasks.GetOverdueTasksCountAsync(userId);

            var recentActivities = await _unitOfWork.AuditLogs.GetRecentProjectActivitiesAsync(userId, 10);

            return new DashboardViewModel()
            {
                CompletionRate = completionRates.Count == 0 ? 0 : Math.Round(completionRates.Average(), 2),
                TotalPendingTasks = totalPendingTasks,
                TotalProjects = projects.Count,
                OverdueTasks = overdueTasks,
                RecentTasks = recentTasks
                    .Select(task => new DashboardTaskViewModel
                    {
                        Id = task.Id,
                        ProjectId = task.ProjectId,
                        Title = task.Title,
                        ProjectName = task.Project.Title,
                        Status = task.Status,
                        DueDate = DateOnly.FromDateTime(task.Deadline ?? task.CreatedAt)
                    })
                    .ToList(),
                RecentActivities = recentActivities
                    .Select(a => new DashboardActivityViewModel
                    {
                        Id = a.Id,
                        ActionType = a.ActionType.ToString(),
                        Description = a.Description,
                        UserName = a.User != null ? $"{a.User.FirstName} {a.User.LastName}" : "System",
                        UserInitials = a.User != null ? a.User.FirstName.Substring(0, 1).ToUpper() : "S",
                        UserAvatarUrl = a.User?.ProfilePictureUrl,
                        TaskTitle = a.Task?.Title ?? "Unknown Task",
                        TaskId = a.TaskId,
                        ProjectId = a.Task?.ProjectId ?? 0,
                        ProjectTitle = a.Task?.Project?.Title ?? "Unknown Project",
                        OldValue = a.OldValue,
                        NewValue = a.NewValue,
                        CreatedAt = a.CreatedAt
                    })
                    .ToList()
            };
        }

        public async Task<DashboardAnalyticsViewModel> GetDashboardAnalyticsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException("Value cannot be null or whitespace.", nameof(userId));
            }

            var tasks = await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
            var projects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);

            // Task Status Distribution
            var statusDistribution = new TaskStatusDistribution
            {
                ToDo = tasks.Count(t => t.Status == TaskStatus.ToDo),
                InProgress = tasks.Count(t => t.Status == TaskStatus.InProgress),
                Review = tasks.Count(t => t.Status == TaskStatus.Review),
                Done = tasks.Count(t => t.Status == TaskStatus.Done)
            };

            // Project Progress
            var projectProgress = new ProjectProgressData
            {
                Labels = projects.Take(5).Select(p => p.Title).ToList(),
                Values = projects.Take(5).Select(p => 
                {
                    var projectTasks = tasks.Where(t => t.ProjectId == p.Id).ToList();
                    if (projectTasks.Count == 0) return 0;
                    return (int)Math.Round((double)projectTasks.Count(t => t.Status == TaskStatus.Done) / projectTasks.Count * 100);
                }).ToList()
            };

            // Weekly Activity (last 7 days)
            var weeklyActivity = new WeeklyActivityData
            {
                Labels = Enumerable.Range(0, 7)
                    .Select(i => DateTime.Today.AddDays(-6 + i).ToString("ddd"))
                    .ToList(),
                Values = Enumerable.Range(0, 7)
                    .Select(i => tasks.Count(t => 
                        t.CreatedAt.Date == DateTime.Today.AddDays(-6 + i).Date && 
                        t.Status == TaskStatus.Done))
                    .ToList()
            };

            return new DashboardAnalyticsViewModel
            {
                TaskStatusDistribution = statusDistribution,
                ProjectProgress = projectProgress,
                WeeklyActivity = weeklyActivity
            };
        }
    }
}
