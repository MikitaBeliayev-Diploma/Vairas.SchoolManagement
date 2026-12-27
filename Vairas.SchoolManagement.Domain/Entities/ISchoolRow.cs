namespace Vairas.SchoolManagement.Domain.Entities;

/// <summary>A row that belongs to one school and is visible only inside a transaction of that school.</summary>
public interface ISchoolRow
{
    Guid SchoolId { get; }
}
