using VISUALLabAI.Application.Common;

namespace VISUALLabAI.Application.Classes;

/// <summary>Class sections and join codes (FR-INS-01, FR-AUTH-03).</summary>
public interface ISectionService
{
    /// <summary>Sections the caller teaches (all sections for administrators).</summary>
    Task<IReadOnlyList<SectionDto>> TeachingAsync(Caller caller, CancellationToken ct);

    /// <summary>Sections the caller is enrolled in.</summary>
    Task<IReadOnlyList<SectionDto>> EnrolledAsync(int studentId, CancellationToken ct);

    Task<ServiceResult<SectionDto>> CreateAsync(Caller caller, CreateSectionRequest request, CancellationToken ct);

    Task<ServiceResult<SectionDto>> RegenerateCodeAsync(Caller caller, int sectionId, CancellationToken ct);

    Task<ServiceResult<SectionDto>> JoinAsync(int studentId, string code, CancellationToken ct);

    Task<ServiceResult<IReadOnlyList<RosterEntryDto>>> RosterAsync(Caller caller, int sectionId, CancellationToken ct);
}
