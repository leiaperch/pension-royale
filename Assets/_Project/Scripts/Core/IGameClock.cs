using System;

namespace PensionRoyale.Core
{
    /// <summary>
    /// Source de temps du jeu. Passer par une interface plutôt que d'appeler
    /// <see cref="DateTime.UtcNow"/> partout permet de faire défiler trois jours dans un
    /// test sans toucher à l'horloge de la machine.
    /// </summary>
    public interface IGameClock
    {
        DateTime UtcNow { get; }
    }

    /// <summary>Horloge réelle, utilisée en jeu.</summary>
    public sealed class SystemGameClock : IGameClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }

    /// <summary>
    /// Horloge pilotée, pour les tests et pour rejouer une absence à la demande.
    /// </summary>
    public sealed class FakeGameClock : IGameClock
    {
        public FakeGameClock(DateTime start)
        {
            UtcNow = start;
        }

        public DateTime UtcNow { get; private set; }

        public void Advance(TimeSpan amount)
        {
            UtcNow += amount;
        }
    }
}
