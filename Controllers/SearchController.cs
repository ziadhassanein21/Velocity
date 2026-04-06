using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MvcProject.Repositories.Interfaces;
using System.Security.Claims;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace MvcProject.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    [TypeFilter(typeof(MvcProject.Filters.ApiExceptionFilterAttribute))]
    public class SearchController : ControllerBase
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<SearchController> _logger;

        public SearchController(IUnitOfWork unitOfWork, ILogger<SearchController> logger)
        {
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Query([FromQuery] string q)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            if (string.IsNullOrWhiteSpace(q))
            {
                return Ok(new List<object>());
            }

            q = q.ToLowerInvariant();

            var results = new List<object>();

            // Search Projects
            var projects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);
            var matchedProjects = projects
                .Where(p => (p.Title != null && p.Title.ToLowerInvariant().Contains(q)) || 
                            (p.Description != null && p.Description.ToLowerInvariant().Contains(q)))
                .Take(5);
            
            foreach (var p in matchedProjects)
            {
                results.Add(new { 
                    label = $"Project: {p.Title}", 
                    icon = "folder_open", 
                    url = $"/Projects/Details?projectId={p.Id}" 
                });
            }

            // Search Tasks
            var tasks = await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
            var matchedTasks = tasks
                .Where(t => (t.Title != null && t.Title.ToLowerInvariant().Contains(q)) || 
                            (t.Description != null && t.Description.ToLowerInvariant().Contains(q)))
                .Take(7);

            foreach (var t in matchedTasks)
            {
                results.Add(new { 
                    label = $"Task: {t.Title}", 
                    icon = "task_alt", 
                    url = $"/ProjectTask/Detail/{t.Id}?projectId={t.ProjectId}" 
                });
            }

            return Ok(results);
        }
    }
}
