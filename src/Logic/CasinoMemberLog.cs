using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A log-once registry for casino members the mod could not find. A missing member logs one time per game and member.
    /// A game with a missing member is broken: the slime still watches it, but never reacts to it. Other games keep working.
    /// </summary>
    public sealed class CasinoMemberLog
    {
        private readonly HashSet<string> _logged = new HashSet<string>();
        private readonly HashSet<string> _broken = new HashSet<string>();

        /// <summary>True the first time this game and member is reported. The caller logs then.</summary>
        public bool ShouldLog(string game, string member) => _logged.Add(game + "\n" + member);

        /// <summary>Reports a missing member. Marks the game broken. Returns the line to log, or null when it was logged before.</summary>
        public string? Missing(string game, string member)
        {
            _broken.Add(game);
            return ShouldLog(game, member) ? Line(game, member) : null;
        }

        public bool IsBroken(string game) => _broken.Contains(game);

        public void Clear() { _logged.Clear(); _broken.Clear(); }

        public static string Line(string game, string member)
            => $"Casino game {game} cannot be read: {member} was not found. The slime watches it but does not react.";
    }
}
