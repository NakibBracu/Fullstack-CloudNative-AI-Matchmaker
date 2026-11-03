using System;

namespace API.Helpers;

public class MemberParams: PagingParams
{
    public string? Prompt { get; set; } // <--- Added for AI Search prompt
    public string? Gender { get; set; }
    public string? CurrentMemberId { get; set; }

    public int MinAge { get; set; } = 18;
    public int MaxAge { get; set; } = 100;

    public string OrderBy { get; set; } = "lastActive";
}
