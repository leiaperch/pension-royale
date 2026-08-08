using UnityEngine;

namespace PensionRoyale.Agility
{
    /// <summary>
    /// Ce qu'un obstacle demande à la joueuse.
    ///
    /// Le geste est toujours le même — une tape, au bon moment — et c'est voulu : le
    /// parcours se joue d'un pouce, sur un téléphone, souvent d'une seule main. Ce qui
    /// change d'un obstacle à l'autre, c'est le rythme et ce que le chien fait, pas la
    /// façon d'appuyer. Demander une tape ici, un glissé là et un maintien ailleurs
    /// donnerait un jeu qu'on rate faute d'avoir compris, pas faute d'avoir mal visé.
    /// </summary>
    public enum AgilityObstacleKind
    {
        /// <summary>La haie. Le saut de référence, celui qui apprend la fenêtre de tir.</summary>
        Haie,

        /// <summary>Le cerceau. Même geste, mais il faut viser le trou : on saute plus tôt.</summary>
        Cerceau,

        /// <summary>La rampe. Une impulsion à la montée.</summary>
        Rampe,

        /// <summary>La bascule. Le tempo se prend au basculement, pas à l'entrée.</summary>
        Bascule,

        /// <summary>
        /// Une porte de slalom. Elles vont par trois ou par cinq et se suivent de près :
        /// c'est le passage où le parcours cesse d'être une suite de gestes isolés pour
        /// devenir du rythme.
        /// </summary>
        Slalom
    }

    /// <summary>
    /// Un obstacle sur le tracé : ce qu'il demande, et où il se trouve.
    ///
    /// La position est une **distance le long du tracé**, pas un point du monde. C'est ce
    /// qui permet de juger une tape en mètres plutôt qu'en secondes, donc de garder les
    /// mêmes fenêtres quelle que soit l'allure du chien — un chien rapide traverse la même
    /// fenêtre en moins de temps, ce qui rend le parcours plus dur sans qu'on ait à
    /// réécrire une seule constante.
    /// </summary>
    public readonly struct AgilityObstacle
    {
        public AgilityObstacle(AgilityObstacleKind kind, float distance)
        {
            Kind = kind;
            Distance = distance;
        }

        public AgilityObstacleKind Kind { get; }

        /// <summary>Distance depuis le départ, en mètres le long du tracé.</summary>
        public float Distance { get; }

        /// <summary>
        /// De combien avant l'obstacle le chien doit s'élancer.
        ///
        /// Ces distances ont doublé le jour où le refus est devenu un vrai écart. Un chien
        /// qui renonce doit se dérober **avant** de toucher, donc la fenêtre de tir doit se
        /// fermer avant l'obstacle, donc l'impulsion se prend loin devant. Les valeurs
        /// précédentes (0,90 m pour une haie) faisaient se fermer la fenêtre trente
        /// centimètres **après** la haie : le refus arrivait toujours trop tard, et le
        /// chien ne pouvait que la traverser.
        ///
        /// Elles restent lisibles : 2,40 m à 4 m/s, c'est six dixièmes de seconde
        /// d'anticipation, ce que demande n'importe quel jeu de rythme.
        /// </summary>
        public float TakeOff => Kind switch
        {
            AgilityObstacleKind.Haie => 2.4f,
            AgilityObstacleKind.Cerceau => 2.5f,
            AgilityObstacleKind.Rampe => 2.2f,
            AgilityObstacleKind.Bascule => 2f,
            _ => 0f
        };

        /// <summary>
        /// De combien avant l'obstacle le chien doit avoir tranché : sauter ou se dérober.
        ///
        /// Le slalom n'en a pas, et c'est la seule exception. On ne se dérobe pas devant un
        /// piquet : on passe du mauvais côté, ce qui est déjà la faute et se voit
        /// parfaitement sans écart supplémentaire.
        /// </summary>
        public float SwerveMargin => Kind == AgilityObstacleKind.Slalom ? 0f : 1.3f;

        /// <summary>Le point où la tape est parfaite.</summary>
        public float IdealDistance => Distance - TakeOff;

        /// <summary>
        /// Le dernier moment pour taper. Passé lui, c'est un refus, et le chien s'écarte.
        ///
        /// Deux bornes, la plus proche gagne : la fin de la fenêtre large, et le point où
        /// il est trop tard pour se dérober. C'est la seconde qui rend le refus jouable.
        /// </summary>
        public float Deadline(float goodWindow) => Kind == AgilityObstacleKind.Slalom
            ? IdealDistance + goodWindow
            : Mathf.Min(IdealDistance + goodWindow, Distance - SwerveMargin);
    }
}
