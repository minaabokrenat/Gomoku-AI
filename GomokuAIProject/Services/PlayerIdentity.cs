using System.Security.Claims;

namespace GomokuAIProject.Services
{
    /// <summary>
    /// Identifies who is playing: a signed-in user (UserId from the authentication cookie)
    /// and/or the games this browser session started as a guest.
    /// </summary>
    public sealed class PlayerIdentity
    {
        public PlayerIdentity(int? userId, IReadOnlyCollection<int> guestGameIds)
        {
            UserId = userId;
            GuestGameIds = guestGameIds;
        }

        public int? UserId { get; }

        public IReadOnlyCollection<int> GuestGameIds { get; }
    }

    public static class PlayerIdentityExtensions
    {
        private const string GuestGameIdsKey = "GuestGameIds";
        private const int MaxGuestGames = 200;

        public static PlayerIdentity GetPlayerIdentity(this HttpContext httpContext)
        {
            return new PlayerIdentity(GetUserId(httpContext), GetGuestGameIds(httpContext));
        }

        public static int? GetUserId(this HttpContext httpContext)
        {
            if (httpContext.User.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            string? value = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(value, out int userId) ? userId : null;
        }

        /// <summary>Remembers that this browser session owns a game it started as a guest.</summary>
        public static void AddGuestGameId(this HttpContext httpContext, int gameId)
        {
            List<int> ids = GetGuestGameIds(httpContext).ToList();

            if (!ids.Contains(gameId))
            {
                ids.Add(gameId);
            }

            if (ids.Count > MaxGuestGames)
            {
                ids = ids.Skip(ids.Count - MaxGuestGames).ToList();
            }

            httpContext.Session.SetString(GuestGameIdsKey, string.Join(",", ids));
        }

        private static IReadOnlyCollection<int> GetGuestGameIds(HttpContext httpContext)
        {
            string? stored = httpContext.Session.GetString(GuestGameIdsKey);

            if (string.IsNullOrEmpty(stored))
            {
                return Array.Empty<int>();
            }

            return stored
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => int.TryParse(part, out int id) ? id : 0)
                .Where(id => id > 0)
                .ToList();
        }
    }
}
