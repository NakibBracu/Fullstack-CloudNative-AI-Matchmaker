namespace API.Entities
{
    public class Connection (string connectionId, string userId)
    {
        public string ConnectionId { get; set; } = connectionId;
        public string UserId { get; set; } = userId;

        //navigation property for the group that this connection belongs to
        public Group Group { get; set; } = null!;
    }
}
