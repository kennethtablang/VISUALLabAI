namespace VISUALLabAI.Application.Users;

public sealed record UserSummaryDto(
    int Id,
    string FullName,
    string Email,
    string? StudentNo,
    IReadOnlyList<string> Roles,
    bool IsActive,
    DateTime CreatedAt);

public sealed record UserPageDto(IReadOnlyList<UserSummaryDto> Items, int Total, int Page, int PageSize);

public sealed record SetRolesRequest(IReadOnlyList<string> Roles);

public sealed record SetActiveRequest(bool IsActive);
