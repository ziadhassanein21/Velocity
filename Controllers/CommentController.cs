using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MvcProject.Hubs;
using MvcProject.Models.Domain;
using MvcProject.Models.Enums;
using MvcProject.Repositories.Interfaces;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Linq;
using System.ComponentModel.DataAnnotations;

namespace MvcProject.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    [TypeFilter(typeof(MvcProject.Filters.ApiExceptionFilterAttribute))]
    public class CommentController : ControllerBase
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IHubContext<CommentHub> _commentHub;
        private readonly IHubContext<NotificationHub> _notificationHub;
        private readonly ILogger<CommentController> _logger;

        public CommentController(IUnitOfWork unitOfWork, IHubContext<CommentHub> commentHub, IHubContext<NotificationHub> notificationHub, ILogger<CommentController> logger)
        {
            _unitOfWork = unitOfWork;
            _commentHub = commentHub;
            _notificationHub = notificationHub;
            _logger = logger;
        }

        [HttpGet("{taskId}")]
        public async Task<IActionResult> GetByTask(int taskId)
        {
            var comments = await _unitOfWork.Comments.GetCommentsByTaskIdAsync(taskId);
            
            var result = comments.Select(c => new
            {
                c.Id,
                c.Content,
                c.TaskId,
                UserId = c.UserId,
                AuthorName = c.User != null ? $"{c.User.FirstName} {c.User.LastName}" : "Unknown",
                CreatedAt = c.CreatedAt
            });
            return Ok(result);
        }

        public class CreateCommentDto
        {
            public int TaskId { get; set; }
            
            [Required]
            [MaxLength(2000)]
            public string Content { get; set; } = string.Empty;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCommentDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var task = await _unitOfWork.Tasks.GetByIdAsync(dto.TaskId);
            if (task == null) return NotFound("Task not found");

            var comment = new TaskComment
            {
                TaskId = dto.TaskId,
                UserId = userId,
                Content = dto.Content,
                CreatedAt = System.DateTime.UtcNow
            };

            await _unitOfWork.Comments.AddAsync(comment);
            
            var auditLog = new AuditLog
            {
                TaskId = task.Id,
                ActionType = AuditActionType.Update,
                UserId = userId,
                Description = "added a comment",
                CreatedAt = System.DateTime.UtcNow
            };
            await _unitOfWork.AuditLogs.AddAsync(auditLog);

            // Fetch participants before saving
            var createdComments = await _unitOfWork.Comments.GetCommentsByTaskIdAsync(dto.TaskId);
            var participantIds = createdComments.Select(c => c.UserId).Distinct().ToList();
            if (!string.IsNullOrEmpty(task.AssigneeId))
            {
                participantIds.Add(task.AssigneeId);
            }

            var usersToNotify = participantIds.Where(id => id != userId).Distinct().ToList();
            var senderUser = await _unitOfWork.Users.GetByIdAsync(userId);
            var senderName = senderUser != null ? $"{senderUser.FirstName} {senderUser.LastName}" : "Someone";
            var savedNotifications = new List<Notification>();

            if (usersToNotify.Any())
            {
                foreach (var targetUserId in usersToNotify)
                {
                    var notification = new Notification
                    {
                        UserId = targetUserId,
                        SenderUserId = userId,
                        Type = NotificationType.CommentAdded,
                        Content = $"{senderName} commented on \"{task.Title}\"",
                        RelatedEntityType = "ProjectTask",
                        RelatedEntityId = task.Id,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _unitOfWork.Notifications.AddAsync(notification);
                    savedNotifications.Add(notification);
                }
            }

            // Execute single save
            await _unitOfWork.SaveAsync();

            await _commentHub.Clients.Group(dto.TaskId.ToString()).SendAsync("ReceiveComment", new
            {
                comment.Id,
                comment.Content,
                comment.TaskId,
                AuthorName = senderName,
                CreatedAt = comment.CreatedAt
            });

            if (usersToNotify.Any())
            {
                foreach (var userNotif in savedNotifications)
                {
                    var unreadCount = await _unitOfWork.Notifications.GetUnreadCountAsync(userNotif.UserId);
                    
                    await _notificationHub.Clients.Group($"user_{userNotif.UserId}").SendAsync("ReceiveNotification", new
                    {
                        userNotif.Id,
                        userNotif.Content,
                        Type = userNotif.Type.ToString(),
                        userNotif.RelatedEntityType,
                        userNotif.RelatedEntityId,
                        ProjectId = task.ProjectId,
                        SenderName = senderName,
                        userNotif.CreatedAt,
                        UnreadCount = unreadCount
                    });
                }
            }

            return Ok(new { comment.Id, comment.Content, comment.TaskId, AuthorName = senderName, CreatedAt = comment.CreatedAt });
        }

        public class UpdateCommentDto
        {
            [Required]
            [MaxLength(2000)]
            public string Content { get; set; } = string.Empty;
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateCommentDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var comment = await _unitOfWork.Comments.GetByIdAsync(id);
            if (comment == null) return NotFound();
            if (comment.UserId != userId) return Forbid();

            comment.Content = dto.Content;

            _unitOfWork.Comments.Update(comment);
            await _unitOfWork.SaveAsync();

            await _commentHub.Clients.Group(comment.TaskId.ToString()).SendAsync("UpdateComment", new
            {
                comment.Id,
                comment.Content
            });

            return Ok(new { comment.Id, comment.Content });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var comment = await _unitOfWork.Comments.GetByIdAsync(id);
            if (comment == null) return NotFound();
            if (comment.UserId != userId) return Forbid();

            var taskId = comment.TaskId;

            _unitOfWork.Comments.Delete(comment);
            await _unitOfWork.SaveAsync();

            await _commentHub.Clients.Group(taskId.ToString()).SendAsync("DeleteComment", new
            {
                Id = id
            });

            return Ok();
        }
    }
}
