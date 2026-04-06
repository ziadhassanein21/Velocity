using MvcProject.Models.Enums;

namespace MvcProject.ViewModels.ProjectTask
{
    public class BulkOperationRequest
    {
        public string Operation { get; set; } = string.Empty;
        public string? Value { get; set; }
        public List<BulkTaskItem> Tasks { get; set; } = new();
    }

    public class BulkTaskItem
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
    }

    public class BulkOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int UpdatedCount { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
