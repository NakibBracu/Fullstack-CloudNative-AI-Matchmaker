using API.Data;
using API.DTOs;
using API.Entities;
using API.Helpers;
using System;

namespace API.Interfaces;

public interface IMemberRepository
{
    void Update(Member member);
    Task<PaginatedResult<Member>> GetMembersAsync(MemberParams pagingParams);
    Task<Member?> GetMemberByIdAsync(string id);
    Task<IReadOnlyList<Photo>> GetPhotosForMemberAsync(string memberId);

    Task<Member?> GetMemberForUpdate(string id);

    Task<IReadOnlyList<Photo>> GetUnApprovedPhotos();

    Task<Photo?> GetPhotoByIdAsync(int photoId);

    void RemovePhoto(Photo photo);

    Task<Member?> GetMemberWithUserByIdAsync(string id);// as member has appuser nav property

    Task<CursorPaginatedResult<PhotoForApprovalDto>> GetUnapprovedPhotosAsync(PhotoModerationParams cursorParams);

    Task<IEnumerable<AdminUserSummary>> GetAdminUserSummaryAsync();
    Task<CursorPaginatedResult<AdminUserSummary>> GetAdminDashboardDataAsync(AdminDashboardParams p);
    Task<AdminStatsDto> GetDashboardStatsAsync(string? startDate = null, string? endDate = null);

}
