using Microsoft.EntityFrameworkCore;
using MvcProject.Data;
using MvcProject.Models.Domain;
using MvcProject.Repositories.Interfaces;

namespace MvcProject.Repositories.Implementations
{
    public class AttachmentRepository : Repository<Attachment>, IAttachmentRepository
    {
        public AttachmentRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<Attachment?> GetByIdWithTaskAsync(int id)
        {
            return await _dbSet
                .Include(a => a.ProjectTask)
                .FirstOrDefaultAsync(a => a.Id == id);
        }
    }
}
