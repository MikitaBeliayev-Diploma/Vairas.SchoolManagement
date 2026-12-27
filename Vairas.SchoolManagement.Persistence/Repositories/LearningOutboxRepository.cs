namespace Vairas.SchoolManagement.Persistence.Repositories;

public sealed class LearningOutboxRepository(SchoolDbContext db) : ILearningOutboxRepository
{
    public void Add(SchoolLearningOutbox message)
    {
        db.LearningOutbox.Add(message);
    }
}
