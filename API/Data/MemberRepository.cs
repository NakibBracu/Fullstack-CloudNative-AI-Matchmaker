using API.DTOs;
using API.Entities;
using API.Helpers;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace API.Data;

public class MemberRepository(AppDbContext context) : IMemberRepository
{


    // Data/MemberRepository.cs (or AdminRepository)
    // Data/MemberRepository.cs (or AdminRepository)
    // Data/MemberRepository.cs
    public async Task<AdminStatsDto> GetDashboardStatsAsync(string? startDate = null, string? endDate = null)
    {
        var today = DateTime.UtcNow;

        // Default to the 1st of the current month
        var start = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = today;

        // Parse incoming Start Date
        if (!string.IsNullOrEmpty(startDate) && DateTime.TryParse(startDate, out var parsedStart))
        {
            start = DateTime.SpecifyKind(parsedStart, DateTimeKind.Utc);
        }

        // Parse incoming End Date and extend it to 23:59:59 so it includes the whole day
        if (!string.IsNullOrEmpty(endDate) && DateTime.TryParse(endDate, out var parsedEnd))
        {
            end = DateTime.SpecifyKind(parsedEnd.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
        }

        var totalUsers = await context.Users.CountAsync();

        // Filter revenue by the calculated date range
        var rangeRevenue = await context.PaymentTransactions
            .Where(pt => pt.Status == "SUCCESS"
                      && pt.PaidAt.HasValue
                      && pt.PaidAt >= start
                      && pt.PaidAt <= end)
            .SumAsync(pt => pt.Amount);

        return new AdminStatsDto
        {
            TotalUsers = totalUsers,
            MonthlyRevenue = rangeRevenue // Keeping the property name, but it now represents "Range Revenue"
        };
    }

    // Data/MemberRepository.cs
    public async Task<CursorPaginatedResult<AdminUserSummary>> GetAdminDashboardDataAsync(AdminDashboardParams p)
    {
        var query = context.AdminUserSummaries.AsQueryable();

        // 1. Searching (Server-side)
        if (!string.IsNullOrEmpty(p.SearchTerm))
        {
            var lowerSearch = p.SearchTerm.ToLower();
            query = query.Where(x => x.Email.ToLower().Contains(lowerSearch) ||
                                     x.DisplayName.ToLower().Contains(lowerSearch));
        }

        // 2. Sorting & Cursor Parsing
        if (p.OrderBy == "revenue")
        {
            // Sorting by Revenue DESC
            if (!string.IsNullOrEmpty(p.Cursor))
            {
                var parts = p.Cursor.Split('_');
                var cursorRev = decimal.Parse(parts[0]);
                var cursorId = parts[1];

                // Fetch records with less revenue, OR same revenue but a "greater" string ID to break the tie.
                // "<=" instead of "==" on purpose: on SQLite, EF sends the decimal as TEXT ('0.0') and a plain
                // SQL "=" against the view's numeric column is always false. "<"/"<=" go through ef_compare.
                query = query.Where(x => x.VideoCallRevenue < cursorRev ||
                                        (x.VideoCallRevenue <= cursorRev && x.UserId.CompareTo(cursorId) > 0));
            }
            query = query.OrderByDescending(x => x.VideoCallRevenue).ThenBy(x => x.UserId);
        }
        else
        {
            // Default Sorting by UserId ASC
            if (!string.IsNullOrEmpty(p.Cursor))
            {
                query = query.Where(x => x.UserId.CompareTo(p.Cursor) > 0);
            }
            query = query.OrderBy(x => x.UserId);
        }

        // 3. Fetch PageSize + 1
        var items = await query.Take(p.PageSize + 1).ToListAsync();

        string? nextCursor = null;

        // 4. Determine Next Cursor
        if (items.Count > p.PageSize)
        {
            var lastItem = items[p.PageSize - 1];

            // Generate the composite cursor based on the current sort
            nextCursor = p.OrderBy == "revenue"
                ? $"{lastItem.VideoCallRevenue}_{lastItem.UserId}"
                : lastItem.UserId;

            items.RemoveAt(items.Count - 1);
        }

        return new CursorPaginatedResult<AdminUserSummary>
        {
            Items = items,
            NextCursor = nextCursor
        };
    }

    public async Task<IEnumerable<AdminUserSummary>> GetAdminUserSummaryAsync()
    {
        return await context.AdminUserSummaries.ToListAsync();
    }

    public async Task<Member?> GetMemberWithUserByIdAsync(string id)
    {
        return await context.Members
            .Include(x => x.User)
            .SingleOrDefaultAsync(x => x.Id == id);
    }

    public async Task<Member?> GetMemberByIdAsync(string id)
    {
        return await context.Members.FindAsync(id);
        //return await context.Members.Include(x => x.User).FindAsync(id);//we can't do that so new repo method needed
    }

    public async Task<Member?> GetMemberForUpdate(string id)
    {
        return await context.Members
            .Include(x => x.User)
            .Include(x => x.Photos)
            .FirstOrDefaultAsync(x => x.Id == id);
    }

    public async Task<PaginatedResult<Member>> GetMembersAsync(MemberParams memberParams)
    {
        var query = context.Members.AsQueryable();

        query = query.Where(m => m.Id != memberParams.CurrentMemberId);

        if (memberParams.Gender is not null)
        {
            query = query.Where(x => x.Gender == memberParams.Gender);
        }

        var minDob = DateOnly.FromDateTime(DateTime.Today.AddYears(-memberParams.MaxAge - 1));
        var maxDob = DateOnly.FromDateTime(DateTime.Today.AddYears(-memberParams.MinAge));

        query = query.Where(x => x.DateOfBirth >= minDob && x.DateOfBirth <= maxDob);

        query = memberParams.OrderBy switch
        {
            "created" => query.OrderByDescending(u => u.Created),
            _ => query.OrderByDescending(u => u.LastActive)
        };

        return await PaginationHelper.CreateAsync<Member>(query,
         memberParams.PageNumber,
         memberParams.PageSize);
    }

    public async Task<IReadOnlyList<Photo>> GetPhotosForMemberAsync(string memberId)
    {
        return await context.Members
        .Where(x => x.Id == memberId)
        .SelectMany(x => x.Photos).ToListAsync();
    }

    public async Task<IReadOnlyList<Photo>> GetUnApprovedPhotos()
    {
        return await context.Photos.Where(x => x.IsApproved == false).ToListAsync();
    }

    public void Update(Member member)
    {
        context.Entry(member).State = EntityState.Modified;
    }

    public async Task<Photo?> GetPhotoByIdAsync(int photoId)
    {
        return await context.Photos
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == photoId);
    }

    public void RemovePhoto(Photo photo)
    {
        context.Photos.Remove(photo);
    }

    public async Task<CursorPaginatedResult<PhotoForApprovalDto>> GetUnapprovedPhotosAsync(PhotoModerationParams cursorParams)
    {
        var query = context.Photos
            .IgnoreQueryFilters() // Usually needed if you have a global filter hiding unapproved photos
            .Where(p => p.IsApproved == false)
            .OrderBy(p => p.Id) // Process oldest first. (Use OrderByDescending for newest first)
            .AsQueryable();

        // Apply the specific search filter from PhotoModerationParams
        if (!string.IsNullOrEmpty(cursorParams.DisplayName))
        {
            query = query.Where(p => p.Member.DisplayName.ToLower() == cursorParams.DisplayName.ToLower());
        }

        // Apply the specific search filter from PhotoModerationParams
        if (!string.IsNullOrEmpty(cursorParams.Gender))
        {
            query = query.Where(p => p.Member.Gender.ToLower() == cursorParams.Gender.ToLower());
        }

        // 1. Apply the cursor condition if it exists
        if (!string.IsNullOrEmpty(cursorParams.Cursor))
        {
            // We parse the cursor back into an integer ID
            if (int.TryParse(cursorParams.Cursor, out int cursorId))
            {
                query = query.Where(p => p.Id > cursorId);
                // Use < cursorId if sorting by OrderByDescending
            }
        }

        // 2. Fetch PageSize + 1 to determine if there is a next page
        var photos = await query
            .Take(cursorParams.PageSize + 1)
            .Select(p => new PhotoForApprovalDto
            {
                Id = p.Id,
                Url = p.Url,
                DisplayName = p.Member.DisplayName,
                MemberId = p.MemberId
            })
            .ToListAsync();

        string? nextCursor = null;

        // 3. If we got more items than requested, we have a next page
        if (photos.Count > cursorParams.PageSize)
        {
            // Grab the ID of the actual last item of our requested page size
            var lastItemOfPage = photos[cursorParams.PageSize - 1];
            nextCursor = lastItemOfPage.Id.ToString();

            // Remove that extra "+1" item so we don't send it to the frontend
            photos.RemoveAt(photos.Count - 1);
        }

        return new CursorPaginatedResult<PhotoForApprovalDto>
        {
            Items = photos,
            NextCursor = nextCursor
        };
    }

}
