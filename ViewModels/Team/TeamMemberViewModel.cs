using MvcProject.Models.Enums;

namespace MvcProject.ViewModels.Team
{
    public class TeamMemberViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? AvatarUrl { get; set; }
        public ProjectRole Role { get; set; }
        public List<string> ProjectNames { get; set; } = new();
    }
}
