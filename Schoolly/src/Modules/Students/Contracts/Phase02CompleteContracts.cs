namespace Schoolly.Students.Contracts;

public sealed record CreateCampusRequest(string Name, string Code, bool IsMain = false);
public sealed record CreateAcademicYearRequest(string Name, DateOnly StartDate, DateOnly EndDate, bool IsCurrent = false);
public sealed record CreateClassRequest(string Name, int Level);
public sealed record CreateSectionRequest(Guid AcademicYearId, Guid ClassId, Guid CampusId, string Name, int? Capacity = null);
public sealed record CreateRoomRequest(Guid CampusId, string Name, int? Capacity = null);

public sealed record GuardianDto(Guid Id, string FullName, string Phone, string? Email, string Relation, bool CustodyRestricted);
public sealed record CreateGuardianRequest(string FullName, string Phone, string? Email, string Relation, bool CustodyRestricted = false);

public sealed record BranchTransferRequest(Guid StudentId, Guid FromCampusId, Guid ToCampusId, Guid ToSectionId, DateOnly EffectiveDate, string Reason);
public sealed record AdmissionEnquiryRequest(Guid CampusId, Guid AcademicYearId, Guid ClassId, string ApplicantName, string GuardianPhone, string? Notes = null);
public sealed record AdmissionApplicationDto(Guid Id, string ApplicationNo, Guid CampusId, Guid ClassId, string Status, decimal? Score);

public sealed record ImportRowValidationError(int RowNumber, string Field, string Message);
public sealed record ImportPreviewResult(int TotalRows, int ValidRows, IReadOnlyList<ImportRowValidationError> Errors);

public sealed record StudentCertificateDto(Guid Id, Guid StudentId, string CertificateType, string SerialNo, DateOnly IssuedOn);
