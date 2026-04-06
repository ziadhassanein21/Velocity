using System.ComponentModel.DataAnnotations;

namespace MvcProject.ViewModels.Account
{
    public class ForgetPasswordViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
    }
}