namespace MvcProject.ViewModels.Team
{
    public class TeamIndexViewModel
    {
        public List<TeamMemberViewModel> Members { get; set; } = new();
        public string CurrentUserId { get; set; } = string.Empty;
    }
}
