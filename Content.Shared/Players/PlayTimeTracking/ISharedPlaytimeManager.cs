using Robust.Shared.Player;

namespace Content.Shared.Players.PlayTimeTracking;

public interface ISharedPlaytimeManager
{
    /// <summary>
    /// Gets the playtimes for the session or an empty dictionary if none found.
    /// </summary>
    IReadOnlyDictionary<string, TimeSpan> GetPlayTimes(ICommonSession session);

    /// <summary>
    /// Gets how long since the player's account was first seen by the server,
    /// or <see cref="TimeSpan.Zero"/> if unknown.
    /// </summary>
    TimeSpan GetAccountAge(ICommonSession session);
}

