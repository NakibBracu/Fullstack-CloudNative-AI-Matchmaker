namespace API.Data
{
    public class AdminUserSummary
    {
        public string UserId { get; set; } // Note: AspNetUsers.Id is usually a string by default in Identity
        public string DisplayName { get; set; }
        public string Email { get; set; }
        public DateTime? MemberSince { get; set; }
        public int TotalPhotos { get; set; }
        public int MessagesSent { get; set; }
        public int MessagesReceived { get; set; }
        public int LikesGiven { get; set; }
        public int LikesReceived { get; set; }
        public int LoginRecords { get; set; }
        public int AssignedRoles { get; set; }
        public decimal VideoCallRevenue { get; set; } // Add this property
    }
}
