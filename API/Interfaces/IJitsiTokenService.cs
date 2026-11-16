namespace API.Interfaces
{
    public interface IJitsiTokenService
    {
        /// <summary>
        /// A token that lets this one user into this one Jitsi room, or null when
        /// Jitsi JWT auth is not configured (Jitsi:AppSecret is empty).
        /// </summary>
        string? CreateRoomToken(string roomName, string userId, string displayName, string? avatarUrl);
    }
}
