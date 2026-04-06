using MvcProject.Models.Domain;

namespace MvcProject.Repositories.Interfaces
{
    public interface IAttachmentRepository : IRepository<Attachment>
    {
        Task<Attachment?> GetByIdWithTaskAsync(int id);
    }
}
