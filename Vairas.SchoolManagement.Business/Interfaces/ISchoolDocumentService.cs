namespace Vairas.SchoolManagement.Business.Interfaces;

public interface ISchoolDocumentService
{
    Task<DocumentAuthorityResponse> AuthorityAsync(DocumentAuthorityRequest request, CancellationToken ct);
}
