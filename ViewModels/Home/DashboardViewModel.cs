namespace MvcProject.ViewModels.Home
{
    public class DashboardViewModel
    {
        public double CompletionRate { get; set; }
        public int TotalPendingTasks { get; set; }
        public int TotalProjects { get; set; }
        public int OverdueTasks { get; set; }
        
        public List<DashboardTaskViewModel> RecentTasks { get; set; } = new List<DashboardTaskViewModel>();
        public List<DashboardActivityViewModel> RecentActivities { get; set; } = new List<DashboardActivityViewModel>();

    }
}
