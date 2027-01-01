// -----------------------------------------------------------------------
// <copyright file="RentalCooldown.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

/// <summary>Limits new room creation independently for each member and guild.</summary>
internal sealed class RentalCooldown
{
    private readonly Lock _sync = new();
    private readonly Dictionary<(ulong Guild, ulong Member), long> _expires = new();
    private int _requests;

    /// <summary>Reserves the next creation interval using a monotonic timestamp.</summary>
    /// <param name="guildId">The generator’s guild.</param>
    /// <param name="memberId">The member who joined.</param>
    /// <param name="now">Monotonic milliseconds since the machine started.</param>
    /// <param name="interval">The minimum time between creation attempts.</param>
    /// <returns>True if this request acquired the creation interval.</returns>
    internal bool TryBegin(ulong guildId, ulong memberId, long now, TimeSpan interval)
    {
        lock (_sync)
        {
            if (++_requests % 256 == 0)
            {
                foreach (var pair in _expires.Where(pair => pair.Value <= now).ToArray())
                    _expires.Remove(pair.Key);
            }

            var key = (guildId, memberId);
            if (_expires.TryGetValue(key, out long until) && now < until)
                return false;

            _expires[key] = now + (long)interval.TotalMilliseconds;
            return true;
        }
    }
}
