using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application.Classes;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Domain.Classes;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Classes;

public sealed class SectionService(VisuaLabDbContext db) : ISectionService
{
    private const int MaxCodeAttempts = 10;

    public async Task<IReadOnlyList<SectionDto>> TeachingAsync(Caller caller, CancellationToken ct)
    {
        var query = db.Sections.AsNoTracking().Where(s => !s.IsArchived);
        if (!caller.IsAdmin) query = query.Where(s => s.InstructorId == caller.UserId);
        return await Project(query, includeCode: true, enrolledBy: null).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SectionDto>> EnrolledAsync(int studentId, CancellationToken ct)
    {
        var query = db.Sections.AsNoTracking()
            .Where(s => !s.IsArchived && s.Enrollments.Any(e => e.StudentId == studentId));
        return await Project(query, includeCode: false, enrolledBy: studentId).ToListAsync(ct);
    }

    public async Task<ServiceResult<SectionDto>> CreateAsync(Caller caller, CreateSectionRequest request, CancellationToken ct)
    {
        if (!caller.IsInstructor && !caller.IsAdmin)
            return ServiceResult<SectionDto>.Fail(ServiceError.Forbidden, "Only instructors can create sections.");

        var name = request.Name?.Trim() ?? "";
        var year = request.SchoolYear?.Trim() ?? "";
        var term = request.Term?.Trim() ?? "";
        if (name.Length is 0 or > 80) return Invalid("Enter a section name (up to 80 characters).");
        if (year.Length is 0 or > 20) return Invalid("Enter the school year, e.g. 2026–2027.");
        if (term.Length is 0 or > 30) return Invalid("Enter the term, e.g. 1st Semester.");

        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Slug == request.SubjectSlug, ct);
        if (subject is null) return Invalid("Choose a subject.");

        var section = new Section
        {
            SubjectId = subject.SubjectId, InstructorId = caller.UserId,
            Name = name, SchoolYear = year, Term = term,
            JoinCode = await NewUniqueCodeAsync(ct),
        };
        db.Sections.Add(section);
        await db.SaveChangesAsync(ct);
        return await GetAsync(section.SectionId, includeCode: true, ct);
    }

    public async Task<ServiceResult<SectionDto>> RegenerateCodeAsync(Caller caller, int sectionId, CancellationToken ct)
    {
        var section = await db.Sections.FirstOrDefaultAsync(s => s.SectionId == sectionId && !s.IsArchived, ct);
        if (section is null) return ServiceResult<SectionDto>.Fail(ServiceError.NotFound, "Section not found.");
        if (!CanManage(caller, section)) return ServiceResult<SectionDto>.Fail(ServiceError.Forbidden, "You don’t teach this section.");

        section.JoinCode = await NewUniqueCodeAsync(ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(sectionId, includeCode: true, ct);
    }

    public async Task<ServiceResult<SectionDto>> JoinAsync(int studentId, string code, CancellationToken ct)
    {
        var normalized = JoinCode.Normalize(code);
        if (normalized is null) return Invalid("Join codes have 6 letters and numbers, like K7M-Q2P.");

        var section = await db.Sections.FirstOrDefaultAsync(s => s.JoinCode == normalized && !s.IsArchived, ct);
        if (section is null)
            return ServiceResult<SectionDto>.Fail(ServiceError.NotFound, "No class uses that code. Check it with your instructor.");

        if (await db.Enrollments.AnyAsync(e => e.SectionId == section.SectionId && e.StudentId == studentId, ct))
            return ServiceResult<SectionDto>.Fail(ServiceError.Conflict, "You’re already in this class.");

        db.Enrollments.Add(new Enrollment { SectionId = section.SectionId, StudentId = studentId });
        await db.SaveChangesAsync(ct);

        var dto = await Project(db.Sections.AsNoTracking().Where(s => s.SectionId == section.SectionId),
            includeCode: false, enrolledBy: studentId).FirstAsync(ct);
        return ServiceResult<SectionDto>.Success(dto);
    }

    public async Task<ServiceResult<IReadOnlyList<RosterEntryDto>>> RosterAsync(Caller caller, int sectionId, CancellationToken ct)
    {
        var section = await db.Sections.AsNoTracking().FirstOrDefaultAsync(s => s.SectionId == sectionId && !s.IsArchived, ct);
        if (section is null) return ServiceResult<IReadOnlyList<RosterEntryDto>>.Fail(ServiceError.NotFound, "Section not found.");
        if (!CanManage(caller, section))
            return ServiceResult<IReadOnlyList<RosterEntryDto>>.Fail(ServiceError.Forbidden, "You don’t teach this section.");

        var roster = await (
                from e in db.Enrollments.AsNoTracking()
                join u in db.Users.AsNoTracking() on e.StudentId equals u.Id
                where e.SectionId == sectionId
                orderby u.FullName
                select new RosterEntryDto(u.Id, u.FullName, u.Email!, u.StudentNo, e.EnrolledAt))
            .ToListAsync(ct);
        return ServiceResult<IReadOnlyList<RosterEntryDto>>.Success(roster);
    }

    // ---------- helpers ----------

    private static bool CanManage(Caller caller, Section s) => caller.IsAdmin || s.InstructorId == caller.UserId;

    private static ServiceResult<SectionDto> Invalid(string message) => ServiceResult<SectionDto>.Fail(ServiceError.Invalid, message);

    private async Task<ServiceResult<SectionDto>> GetAsync(int sectionId, bool includeCode, CancellationToken ct) =>
        ServiceResult<SectionDto>.Success(await Project(
            db.Sections.AsNoTracking().Where(s => s.SectionId == sectionId), includeCode, enrolledBy: null).FirstAsync(ct));

    private async Task<string> NewUniqueCodeAsync(CancellationToken ct)
    {
        for (var i = 0; i < MaxCodeAttempts; i++)
        {
            var code = JoinCode.Generate();
            if (!await db.Sections.AnyAsync(s => s.JoinCode == code, ct)) return code;
        }
        throw new InvalidOperationException("Could not generate a unique join code.");
    }

    private IQueryable<SectionDto> Project(IQueryable<Section> sections, bool includeCode, int? enrolledBy) =>
        from s in sections
        join u in db.Users on s.InstructorId equals u.Id
        orderby s.SchoolYear descending, s.Name
        select new SectionDto(
            s.SectionId,
            s.Subject!.Slug,
            s.Subject.Name,
            s.Name,
            s.SchoolYear,
            s.Term,
            includeCode ? s.JoinCode : null,
            u.FullName,
            s.Enrollments.Count,
            enrolledBy == null ? null
                : s.Enrollments.Where(e => e.StudentId == enrolledBy).Select(e => (DateTime?)e.EnrolledAt).FirstOrDefault());
}
