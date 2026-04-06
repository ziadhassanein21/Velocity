using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using MvcProject.Hubs;
using MvcProject.Models.Domain;
using MvcProject.Models.Enums;
using MvcProject.Repositories.Interfaces;
using MvcProject.Services.Interfaces;
using MvcProject.ViewModels.ProjectTask;
using TaskStatus = MvcProject.Models.Enums.TaskStatus;

namespace MvcProject.Services
{
    public class ProjectTaskService : IProjectTaskService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IAuditLogRepository _auditLogRepository;
        private readonly IHubContext<NotificationHub> _notificationHub;

        public ProjectTaskService(IUnitOfWork unitOfWork, IAuditLogRepository auditLogRepository, IHubContext<NotificationHub> notificationHub)
        {
            _unitOfWork = unitOfWork;
            _auditLogRepository = auditLogRepository;
            _notificationHub = notificationHub;
        }

        public async Task<UserTasksViewModel> GetMyTasksViewModelAsync(string userId, int? projectId, TaskStatus? status)
        {
            var tasks = await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
            var userProjects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);

            if (projectId.HasValue)
                tasks = tasks.Where(t => t.ProjectId == projectId.Value).ToList();

            if (status.HasValue)
                tasks = tasks.Where(t => t.Status == status.Value).ToList();

            return new UserTasksViewModel
            {
                ToDoTasks = tasks.Where(t => t.Status == TaskStatus.ToDo).ToList(),
                InProgressTasks = tasks.Where(t => t.Status == TaskStatus.InProgress).ToList(),
                ReviewTasks = tasks.Where(t => t.Status == TaskStatus.Review).ToList(),
                DoneTasks = tasks.Where(t => t.Status == TaskStatus.Done).ToList(),

                SelectedProjectId = projectId,
                SelectedStatus = status,
                ProjectList = userProjects.Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = p.Title,
                    Selected = projectId == p.Id
                }).ToList(),
                StatusList = Enum.GetValues(typeof(TaskStatus))
                    .Cast<TaskStatus>()
                    .Select(s => new SelectListItem
                    {
                        Value = s.ToString(),
                        Text = s.ToString(),
                        Selected = status == s
                    }).ToList()
            };
        }

        public async Task<ProjectTaskDetailViewModel?> GetTaskDetailViewModelAsync(int taskId, int projectId, string userId)
        {
            var task = await _unitOfWork.Tasks.GetByIdWithAttachmentsAsync(taskId);
            if (task == null || task.ProjectId != projectId) return null;

            var project = await _unitOfWork.Projects.GetByIdAsync(projectId);
            var assignee = task.AssigneeId != null ? await _unitOfWork.Users.GetByIdAsync(task.AssigneeId) : null;
            var projectUser = await _unitOfWork.ProjectUsers.GetByProjectAndUserAsync(projectId, userId);

            var canEditDelete = projectUser != null &&
                               (projectUser.Role == ProjectRole.Admin || projectUser.Role == ProjectRole.Manager);

            var canChangeStatus = canEditDelete || (task.AssigneeId == userId);

            return new ProjectTaskDetailViewModel
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                Status = task.Status,
                Priority = task.Priority,
                Deadline = task.Deadline,
                ProjectId = task.ProjectId,
                ProjectTitle = project?.Title ?? "Unknown",
                AssigneeId = task.AssigneeId,
                AssigneeName = assignee != null ? $"{assignee.FirstName} {assignee.LastName}" : "Unassigned",
                AssigneePhotoUrl = assignee?.ProfilePictureUrl,
                CanEditDelete = canEditDelete,
                CanChangeStatus = canChangeStatus,
                Attachments = task.Attachments.Select(a => new AttachmentViewModel
                {
                    Id = a.Id,
                    FileName = a.OriginalFileName,
                    Size = a.Size,
                    ContentType = a.ContentType,
                    UploadedAt = a.UploadedAt
                }).ToList()
            };
        }

        public async Task<ProjectTaskCreateViewModel?> GetCreateTaskViewModelAsync(int projectId)
        {
            var project = await _unitOfWork.Projects.GetByIdAsync(projectId);
            if (project == null) return null;

            var members = await _unitOfWork.ProjectUsers.GetProjectMembersWithUsersAsync(projectId);

            return new ProjectTaskCreateViewModel
            {
                ProjectId = projectId,
                UsersList = members.Select(m => new SelectListItem
                {
                    Value = m.UserId,
                    Text = $"{m.User.FirstName} {m.User.LastName}"
                })
            };
        }

        public async Task<ProjectTask> CreateTaskAsync(ProjectTaskCreateViewModel model, string actorId)
        {
            var task = new ProjectTask
            {
                Title = model.Title,
                Description = model.Description,
                Status = model.Status,
                Priority = model.Priority,
                Deadline = model.Deadline,
                ProjectId = model.ProjectId,
                AssigneeId = model.AssigneeId
            };

            await _unitOfWork.Tasks.AddAsync(task);
            await _unitOfWork.SaveAsync();

            await LogActivityAsync(task.Id, AuditActionType.Create, "created this task", actorId);

            if (!string.IsNullOrEmpty(task.AssigneeId) && task.AssigneeId != actorId)
            {
                await NotifyAssignmentAsync(task, actorId);
            }

            return task;
        }

        public async Task<ProjectTaskEditViewModel?> GetEditTaskViewModelAsync(int taskId, int projectId)
        {
            var task = await _unitOfWork.Tasks.GetByIdWithAttachmentsAsync(taskId);
            if (task == null || task.ProjectId != projectId) return null;

            var members = await _unitOfWork.ProjectUsers.GetProjectMembersWithUsersAsync(projectId);

            return new ProjectTaskEditViewModel
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                Status = task.Status,
                Priority = task.Priority,
                Deadline = task.Deadline,
                ProjectId = task.ProjectId,
                AssigneeId = task.AssigneeId,
                UsersList = members.Select(m => new SelectListItem
                {
                    Value = m.UserId,
                    Text = $"{m.User.FirstName} {m.User.LastName}"
                }),
                ExistingAttachments = task.Attachments.Select(a => new AttachmentViewModel
                {
                    Id = a.Id,
                    FileName = a.OriginalFileName,
                    Size = a.Size,
                    ContentType = a.ContentType,
                    UploadedAt = a.UploadedAt
                }).ToList()
            };
        }

        public async Task<bool> UpdateTaskAsync(ProjectTaskEditViewModel model, string actorId)
        {
            var task = await _unitOfWork.Tasks.GetByIdAsync(model.Id);
            if (task == null || task.ProjectId != model.ProjectId) return false;

            var oldAssigneeId = task.AssigneeId;
            var oldStatus = task.Status;

            task.Title = model.Title;
            task.Description = model.Description;
            task.Status = model.Status;
            task.Priority = model.Priority;
            task.Deadline = model.Deadline;
            task.AssigneeId = model.AssigneeId;

            _unitOfWork.Tasks.Update(task);
            await _unitOfWork.SaveAsync();

            if (oldStatus != task.Status)
            {
                await LogActivityAsync(task.Id, AuditActionType.StatusChange, "changed status", actorId, oldStatus.ToString(), task.Status.ToString());
            }
            else if (oldAssigneeId != task.AssigneeId)
            {
                await LogActivityAsync(task.Id, AuditActionType.Assignment, "reassigned this task", actorId);
            }
            else
            {
                await LogActivityAsync(task.Id, AuditActionType.Update, "updated task details", actorId);
            }

            if (!string.IsNullOrEmpty(task.AssigneeId) && task.AssigneeId != oldAssigneeId && task.AssigneeId != actorId)
            {
                await NotifyAssignmentAsync(task, actorId, isUpdate: true);
            }

            return true;
        }

        public async Task<bool> UpdateTaskStatusAsync(int taskId, int projectId, TaskStatus newStatus, string actorId)
        {
            var task = await _unitOfWork.Tasks.GetByIdAsync(taskId);
            if (task == null || task.ProjectId != projectId) return false;

            var projectUser = await _unitOfWork.ProjectUsers.GetByProjectAndUserAsync(projectId, actorId);
            var canChangeStatus = projectUser != null && 
                (projectUser.Role == ProjectRole.Admin || projectUser.Role == ProjectRole.Manager || task.AssigneeId == actorId);

            if (!canChangeStatus) return false;

            var oldStatus = task.Status;
            task.Status = newStatus;
            
            _unitOfWork.Tasks.Update(task);
            await _unitOfWork.SaveAsync();

            if (oldStatus != newStatus)
            {
                await LogActivityAsync(task.Id, AuditActionType.StatusChange, "changed status", actorId, oldStatus.ToString(), newStatus.ToString());
            }

            return true;
        }

        public async Task<bool> DeleteTaskAsync(int taskId, int projectId)
        {
            var task = await _unitOfWork.Tasks.GetByIdWithAttachmentsAsync(taskId);
            if (task == null || task.ProjectId != projectId) return false;

            _unitOfWork.Tasks.Delete(task);
            await _unitOfWork.SaveAsync();

            return true;
        }

        public async Task<AllTasksViewModel> GetAllTasksViewModelAsync(string userId, string searchTerm, int page = 1, int pageSize = 15)
        {
            return await GetAllTasksViewModelAsync(userId, searchTerm, page, pageSize, null, null, null, null, null, null);
        }

        public async Task<AllTasksViewModel> GetAllTasksViewModelAsync(
            string userId, 
            string? searchTerm = null, 
            int page = 1, 
            int pageSize = 15,
            TaskStatus? statusFilter = null, 
            TaskPriority? priorityFilter = null, 
            int? projectFilter = null, 
            string? assignedToFilter = null, 
            DateTime? dueDateFilter = null, 
            bool? overdueOnly = null)
        {
            var tasks = await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
            var userProjects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);

            // Apply search filter
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                tasks = tasks.Where(t => 
                    (t.Project?.Title != null && t.Project.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)) || 
                    t.Status.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                    (t.Title != null && t.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)) ||
                    (t.Assignee?.FirstName != null && t.Assignee.FirstName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)) ||
                    (t.Assignee?.LastName != null && t.Assignee.LastName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                ).ToList();
            }

            // Apply status filter
            if (statusFilter.HasValue)
            {
                tasks = tasks.Where(t => t.Status == statusFilter.Value).ToList();
            }

            // Apply priority filter
            if (priorityFilter.HasValue)
            {
                tasks = tasks.Where(t => t.Priority == priorityFilter.Value).ToList();
            }

            // Apply project filter
            if (projectFilter.HasValue)
            {
                tasks = tasks.Where(t => t.ProjectId == projectFilter.Value).ToList();
            }

            // Apply assigned to filter
            if (!string.IsNullOrWhiteSpace(assignedToFilter))
            {
                tasks = tasks.Where(t => 
                    t.Assignee != null && 
                    (t.Assignee.FirstName.Contains(assignedToFilter, StringComparison.OrdinalIgnoreCase) ||
                     t.Assignee.LastName.Contains(assignedToFilter, StringComparison.OrdinalIgnoreCase))
                ).ToList();
            }

            // Apply due date filter
            if (dueDateFilter.HasValue)
            {
                var filterDate = dueDateFilter.Value.Date;
                tasks = tasks.Where(t => t.Deadline.HasValue && t.Deadline.Value.Date == filterDate).ToList();
            }

            // Apply overdue filter
            if (overdueOnly == true)
            {
                var filterDate = DateTime.Today;
                tasks = tasks.Where(t => t.Deadline.HasValue && t.Deadline.Value.Date < filterDate && t.Status != TaskStatus.Done).ToList();
            }

            // Separate present and past tasks
            var today = DateTime.Today;
            var allPresent = tasks.Where(t => t.Deadline == null || t.Deadline.Value.Date >= today || t.Status == TaskStatus.Done)
                                 .OrderBy(t => t.Deadline ?? DateTime.MaxValue).ToList();
            var allPast = tasks.Where(t => t.Deadline != null && t.Deadline.Value.Date < today && t.Status != TaskStatus.Done)
                               .OrderByDescending(t => t.Deadline).ToList();

            // Build filter options
            var statusOptions = new List<SelectListItem>
            {
                new SelectListItem { Value = "", Text = "All Statuses" }
            };
            statusOptions.AddRange(Enum.GetValues<TaskStatus>().Select(s => new SelectListItem
            {
                Value = ((int)s).ToString(),
                Text = s.ToString(),
                Selected = statusFilter == s
            }));

            var priorityOptions = new List<SelectListItem>
            {
                new SelectListItem { Value = "", Text = "All Priorities" }
            };
            priorityOptions.AddRange(Enum.GetValues<TaskPriority>().Select(p => new SelectListItem
            {
                Value = ((int)p).ToString(),
                Text = p.ToString(),
                Selected = priorityFilter == p
            }));

            var projectOptions = new List<SelectListItem>
            {
                new SelectListItem { Value = "", Text = "All Projects" }
            };
            projectOptions.AddRange(userProjects.Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Title,
                Selected = projectFilter == p.Id
            }));

            var assignedToOptions = new List<SelectListItem>
            {
                new SelectListItem { Value = "", Text = "Anyone" }
            };
            var uniqueAssignees = tasks.Where(t => t.Assignee != null)
                                       .Select(t => t.Assignee!)
                                       .DistinctBy(u => u.Id)
                                       .ToList();
            assignedToOptions.AddRange(uniqueAssignees.Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.FirstName} {u.LastName}",
                Selected = assignedToFilter == u.Id
            }));

            return new AllTasksViewModel
            {
                SearchTerm = searchTerm,
                StatusFilter = statusFilter,
                PriorityFilter = priorityFilter,
                ProjectFilter = projectFilter,
                AssignedToFilter = assignedToFilter,
                DueDateFilter = dueDateFilter,
                OverdueOnly = overdueOnly,
                CurrentPage = page,
                PageSize = pageSize,
                TotalPresentTasks = allPresent.Count,
                TotalPastTasks = allPast.Count,
                PresentTasks = allPresent.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                PastTasks = allPast.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
                StatusOptions = statusOptions,
                PriorityOptions = priorityOptions,
                ProjectOptions = projectOptions,
                AssignedToOptions = assignedToOptions
            };
        }

        public async Task<List<ProjectTask>> GetRawTasksForUserAsync(string userId)
        {
            return await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
        }

        public async Task<BulkOperationResult> PerformBulkOperationAsync(BulkOperationRequest request, string userId)
        {
            var result = new BulkOperationResult();
            var updatedCount = 0;
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(request.Operation))
            {
                return new BulkOperationResult
                {
                    Success = false,
                    Message = "Operation is required"
                };
            }

            var operation = request.Operation.ToLower();

            // Validate that Value is provided for operations that require it
            if (operation is "status" or "priority" && string.IsNullOrWhiteSpace(request.Value))
            {
                return new BulkOperationResult
                {
                    Success = false,
                    Message = $"Value is required for '{request.Operation}' operation"
                };
            }

            foreach (var taskItem in request.Tasks)
            {
                try
                {
                    var task = await _unitOfWork.Tasks.GetByIdAsync(taskItem.Id);
                    if (task == null || task.ProjectId != taskItem.ProjectId)
                    {
                        errors.Add($"Task {taskItem.Id} not found or access denied");
                        continue;
                    }

                    // Check user role-based permissions (not just membership)
                    var projectUser = await _unitOfWork.ProjectUsers.GetByProjectAndUserAsync(task.ProjectId, userId);
                    if (projectUser == null)
                    {
                        errors.Add($"Insufficient permissions for task {taskItem.Id}");
                        continue;
                    }

                    // "delete" and "priority" require Admin or Manager role,
                    // matching the authorization on the individual endpoints.
                    // "status" allows Members as well (assignees can update status).
                    var isAdminOrManager = projectUser.Role == ProjectRole.Admin || projectUser.Role == ProjectRole.Manager;

                    if (operation is "delete" or "priority" && !isAdminOrManager)
                    {
                        errors.Add($"Insufficient permissions to {operation} task {taskItem.Id}");
                        continue;
                    }

                    bool success = operation switch
                    {
                        "status" => await UpdateTaskStatusAsync(taskItem.Id, taskItem.ProjectId, Enum.Parse<TaskStatus>(request.Value!), userId),
                        "priority" => await UpdateTaskPriorityAsync(taskItem.Id, taskItem.ProjectId, Enum.Parse<TaskPriority>(request.Value!), userId),
                        "delete" => await DeleteTaskAsync(taskItem.Id, taskItem.ProjectId),
                        _ => false
                    };

                    if (success)
                    {
                        updatedCount++;
                        await LogActivityAsync(taskItem.Id, AuditActionType.Update, 
                            $"Bulk {request.Operation} operation", userId);
                    }
                    else
                    {
                        errors.Add($"Failed to {request.Operation} task {taskItem.Id}");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Error processing task {taskItem.Id}: {ex.Message}");
                }
            }

            result.Success = errors.Count == 0;
            result.UpdatedCount = updatedCount;
            result.Errors = errors;
            result.Message = result.Success 
                ? $"Successfully processed {updatedCount} task(s)" 
                : $"Completed with {errors.Count} error(s)";

            return result;
        }

        private async Task<bool> UpdateTaskPriorityAsync(int taskId, int projectId, TaskPriority newPriority, string userId)
        {
            var task = await _unitOfWork.Tasks.GetByIdAsync(taskId);
            if (task == null || task.ProjectId != projectId) return false;

            var oldPriority = task.Priority;
            task.Priority = newPriority;

            _unitOfWork.Tasks.Update(task);
            await _unitOfWork.SaveAsync();

            await LogActivityAsync(taskId, AuditActionType.Update, 
                $"Priority changed from {oldPriority} to {newPriority}", userId, oldPriority.ToString(), newPriority.ToString());

            return true;
        }

        public async Task<KanbanBoardViewModel> GetKanbanBoardViewModelAsync(string userId, int? projectId = null)
        {
            var tasks = await _unitOfWork.Tasks.GetAllTasksInUserProjectsAsync(userId);
            var userProjects = await _unitOfWork.Projects.GetProjectsForUserAsync(userId);

            if (projectId.HasValue)
            {
                tasks = tasks.Where(t => t.ProjectId == projectId.Value).ToList();
            }

            var model = new KanbanBoardViewModel
            {
                SelectedProjectId = projectId,
                ToDoTasks = tasks.Where(t => t.Status == TaskStatus.ToDo).OrderBy(t => t.Priority).ThenBy(t => t.Deadline ?? DateTime.MaxValue).ToList(),
                InProgressTasks = tasks.Where(t => t.Status == TaskStatus.InProgress).OrderBy(t => t.Priority).ThenBy(t => t.Deadline ?? DateTime.MaxValue).ToList(),
                ReviewTasks = tasks.Where(t => t.Status == TaskStatus.Review).OrderBy(t => t.Priority).ThenBy(t => t.Deadline ?? DateTime.MaxValue).ToList(),
                DoneTasks = tasks.Where(t => t.Status == TaskStatus.Done).OrderByDescending(t => t.CreatedAt).ToList(),
                ProjectOptions = new List<SelectListItem>
                {
                    new SelectListItem { Value = "", Text = "All Projects" }
                }
            };

            model.ProjectOptions.AddRange(userProjects.Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Title,
                Selected = projectId == p.Id
            }));

            return model;
        }

        private async Task LogActivityAsync(int taskId, AuditActionType actionType, string description, string userId, string? oldValue = null, string? newValue = null)
        {
            if (string.IsNullOrEmpty(userId)) return;

            var log = new AuditLog
            {
                TaskId = taskId,
                ActionType = actionType,
                UserId = userId,
                Description = description,
                OldValue = oldValue,
                NewValue = newValue,
                CreatedAt = DateTime.UtcNow
            };

            await _auditLogRepository.AddAsync(log);
            await _unitOfWork.SaveAsync();
        }

        private async Task NotifyAssignmentAsync(ProjectTask task, string actorId, bool isUpdate = false)
        {
            var project = await _unitOfWork.Projects.GetByIdAsync(task.ProjectId);
            var content = isUpdate 
                ? $"Task \"{task.Title}\" in {project?.Title} has been updated and assigned to you"
                : $"You have been assigned to task \"{task.Title}\" in {project?.Title}";

            var notif = new Notification
            {
                UserId = task.AssigneeId!,
                SenderUserId = actorId,
                Type = NotificationType.TaskAssigned,
                Content = content,
                RelatedEntityType = "ProjectTask",
                RelatedEntityId = task.Id,
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.Notifications.AddAsync(notif);
            await _unitOfWork.SaveAsync();

            var unreadCount = await _unitOfWork.Notifications.GetUnreadCountAsync(task.AssigneeId!);
            await _notificationHub.Clients.Group($"user_{task.AssigneeId}").SendAsync("ReceiveNotification", new
            {
                notif.Id,
                notif.Content,
                Type = "TaskAssigned",
                RelatedEntityType = "ProjectTask",
                RelatedEntityId = task.Id,
                ProjectId = task.ProjectId,
                notif.CreatedAt,
                UnreadCount = unreadCount
            });
        }
    }
}
