namespace MvcProject.ViewModels.Home
{
    public class DashboardAnalyticsViewModel
    {
        public TaskStatusDistribution TaskStatusDistribution { get; set; } = new();
        public ProjectProgressData ProjectProgress { get; set; } = new();
        public WeeklyActivityData WeeklyActivity { get; set; } = new();
    }

    public class TaskStatusDistribution
    {
        public int ToDo { get; set; }
        public int InProgress { get; set; }
        public int Review { get; set; }
        public int Done { get; set; }
    }

    public class ProjectProgressData
    {
        public List<string> Labels { get; set; } = new();
        public List<int> Values { get; set; } = new();
    }

    public class WeeklyActivityData
    {
        public List<string> Labels { get; set; } = new();
        public List<int> Values { get; set; } = new();
    }
}
