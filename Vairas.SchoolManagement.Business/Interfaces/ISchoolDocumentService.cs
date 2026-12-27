namespace Vairas.SchoolManagement.Business.Interfaces;

public interface ISchoolDocumentService
{
    Task<DocumentAuthorityDto> AuthorityAsync(CheckDocumentAuthorityCommand request, CancellationToken ct);
}
