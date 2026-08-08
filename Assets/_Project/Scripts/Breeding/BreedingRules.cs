using PensionRoyale.Dogs;

namespace PensionRoyale.Breeding
{
    /// <summary>
    /// Pourquoi deux chiens peuvent, ou ne peuvent pas, faire une portée.
    ///
    /// Une énumération plutôt qu'un booléen, pour la même raison qu'à l'accueil et à la
    /// boutique : un bouton grisé sans explication laisse la joueuse deviner. Ici elle a
    /// de quoi dire « il lui manque un peu d'affinité » plutôt que « non ».
    /// </summary>
    public enum PairingResult
    {
        Ok,
        MemeChien,
        PasResidents,
        MemeSexe,
        AffiniteInsuffisante,
        DejaEngage,
        CaracteresIncompatibles
    }

    /// <summary>
    /// Les conditions d'une portée, GDD §4.6 : deux résidents adultes, sexes opposés,
    /// affinité suffisante, dans le chenil.
    ///
    /// Calcul pur, sans MonoBehaviour : c'est ce qui permet de vérifier par test qu'un
    /// couple mal assorti est refusé, sans lancer de scène ni attendre douze heures.
    ///
    /// L'incompatibilité de caractère réutilise <see cref="DogCompatibility"/>, écrit et
    /// testé depuis le début et qui n'avait jusqu'ici **aucun appelant en jeu**. C'est
    /// exactement le genre de décision qu'il sait rendre : deux meneurs dominants ne font
    /// pas bon ménage, et les enfermer ensemble pour une portée est le pire moment pour
    /// l'ignorer.
    /// </summary>
    public static class BreedingRules
    {
        /// <summary>
        /// Affinité minimale de chaque parent. Le GDD dit « suffisante » sans chiffrer :
        /// à 0,5, il faut s'être occupé du chien un moment sans que ce soit un mur, et ça
        /// donne un sens de plus aux soins quotidiens.
        /// </summary>
        public const float MinAffinity = 0.5f;

        public static PairingResult CanPair(DogInstance a, DogInstance b,
            DogCompatibility.Profile profileA, DogCompatibility.Profile profileB,
            bool alreadyEngaged = false)
        {
            if (a == null || b == null)
            {
                return PairingResult.MemeChien;
            }

            if (a.Id == b.Id)
            {
                return PairingResult.MemeChien;
            }

            if (alreadyEngaged)
            {
                return PairingResult.DejaEngage;
            }

            // Résidents seulement : un pensionnaire repart chez lui, et faire naître une
            // portée d'un chien qu'on doit rendre serait cruel autant qu'incohérent.
            if (a.Status != DogStatus.Resident || b.Status != DogStatus.Resident)
            {
                return PairingResult.PasResidents;
            }

            if (a.Sex == b.Sex)
            {
                return PairingResult.MemeSexe;
            }

            if (a.Affinity < MinAffinity || b.Affinity < MinAffinity)
            {
                return PairingResult.AffiniteInsuffisante;
            }

            var check = DogCompatibility.Evaluate(profileA, profileB);

            return check.IsBad ? PairingResult.CaracteresIncompatibles : PairingResult.Ok;
        }

        /// <summary>Le motif du refus, en clair. Voir ReceptionUI.Explain, même intention.</summary>
        public static string Explain(PairingResult result)
        {
            switch (result)
            {
                case PairingResult.MemeChien:
                    return "Il lui faut un partenaire";
                case PairingResult.PasResidents:
                    return "Seuls les résidents\npeuvent avoir une portée";
                case PairingResult.MemeSexe:
                    return "Il leur faut\ndes sexes opposés";
                case PairingResult.AffiniteInsuffisante:
                    return "Ils ne vous font\npas encore assez confiance";
                case PairingResult.DejaEngage:
                    return "Déjà une portée\nen cours";
                case PairingResult.CaracteresIncompatibles:
                    return "Leurs caractères\nne s'accordent pas";
                default:
                    return "Impossible pour l'instant";
            }
        }
    }
}
