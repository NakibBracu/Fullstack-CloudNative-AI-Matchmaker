using System;

namespace API.Helpers;

public class LikesParams :PagingParams
{
    public string MemberId { get; set; } = ""; //just to avoid validation error, it will be set in the controller
    public string Predicate { get; set; } = "liked";//By default Active tab is "Liked"

} 

