using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Ce qu'un chien voit devant lui, et comment il contourne.
    ///
    /// Il n'y a ni navmesh ni graphe : le monde est reconstruit à chaque démarrage et la
    /// joueuse y pose ses décorations en cours de partie, donc tout maillage de navigation
    /// serait périmé avant d'avoir servi. En revanche la collision, elle, est déjà là :
    /// **chaque prop Synty porte son MeshCollider**, murs compris. Il suffit de la lire.
    ///
    /// D'où un évitement par sondage : on lance des moustaches devant le chien, et s'il y
    /// a quelque chose on cherche l'angle le plus proche qui soit libre. C'est du pilotage
    /// local, avec ce que ça implique : dans un fond de couloir en U, le chien butera. Il
    /// n'y en a pas un seul dans le jeu, et le temps mort de <see cref="DogAgent"/> le
    /// délivre de toute façon.
    ///
    /// Les colliders ne se filtrent pas par couche : tout le décor est sur « Default », y
    /// compris le chien lui-même, et la caméra s'en sert pour désigner au doigt. Le tri se
    /// fait donc sur la **hauteur** de l'obstacle, ce qui a un sens ici : un tapis, une
    /// balle, une gamelle et un frisbee se marchent dessus ; une plante, une niche, une
    /// armoire et un mur se contournent.
    /// </summary>
    public static class DogNavigation
    {
        /// <summary>
        /// En deçà, ça se marche dessus. Mesuré sur le contenu réel d'une chambre : tapis
        /// 6 cm, balle 10 cm, gamelle 8 cm, frisbee 5 cm, panier et corbeille 38 cm — tout
        /// ça reste franchissable, et le panier est même une destination. Au-dessus : pot
        /// de fleurs 77 cm, niche 1,55 m, lampe 1,72 m, bibliothèque 2,22 m, murs.
        /// </summary>
        public const float MinObstacleHeight = 0.45f;

        /// <summary>Hauteur du sondage, au poitrail. Assez haut pour ne jamais voir le sol.</summary>
        private const float ProbeHeight = 0.5f;

        /// <summary>
        /// Demi-largeur du chien, un peu élargie : on frôle moins. Elle sert d'écartement
        /// aux moustaches latérales, pas de rayon de balayage — voir <see cref="Clearance"/>.
        /// </summary>
        private const float BodyRadius = 0.42f;

        /// <summary>Ce qu'on regarde devant soi. Au-delà, contourner trop tôt se lit mal.</summary>
        private const float LookAhead = 1.6f;

        /// <summary>
        /// Ce qu'on garde entre le centre du chien et ce qu'il a devant lui. Un museau
        /// dans le mur se voit autant qu'un corps au travers.
        /// </summary>
        private const float StandOff = 0.35f;

        /// <summary>
        /// Écarts essayés, en degrés, de part et d'autre du cap voulu. On s'écarte du
        /// minimum nécessaire : commencer à 60° donne un chien qui part de travers pour
        /// éviter un pied de lampe.
        /// </summary>
        private static readonly float[] Deviations = { 25f, 50f, 80f, 115f, 150f };

        /// <summary>
        /// Tampon de sondage, partagé : rien de tout ceci ne doit allouer, c'est appelé à
        /// chaque image et par chien. Un rayon traverse plusieurs volumes (le mur, sa
        /// plinthe, le meuble derrière), d'où la taille.
        /// </summary>
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        /// <summary>
        /// Le cap à suivre pour aller vers <paramref name="desired"/> sans rentrer dedans.
        ///
        /// Rend le cap voulu quand la voie est libre — le cas de loin le plus fréquent, et
        /// il ne coûte alors qu'un seul balayage.
        /// </summary>
        /// <param name="body">Le chien. Sa propre hiérarchie est exclue du sondage.</param>
        /// <param name="desired">Cap voulu, horizontal et normalisé.</param>
        /// <param name="remaining">
        /// Distance restante jusqu'au but. Elle borne le sondage : sans elle, un chien qui
        /// s'approche de sa gamelle contre le mur contournerait le mur d'en face.
        /// </param>
        /// <param name="clearance">
        /// Ce qui reste de libre dans le cap rendu. L'appelant doit en borner son pas :
        /// sans ça, un chien coincé face à une cloison pousse contre elle jusqu'à y entrer,
        /// et **une fois dedans il ne voit plus rien** — un rayon ne rapporte pas les faces
        /// arrière, donc il ressort tranquillement de l'autre côté. C'est exactement le
        /// bogue qu'on prétendait corriger, déplacé d'un cran.
        /// </param>
        /// <param name="deviated">
        /// Vrai quand il a fallu s'écarter du cap voulu. L'appelant s'en sert pour choisir
        /// comment avancer : tant que rien ne barre la route, il doit glisser vers sa
        /// cible comme avant tout ceci. Avancer là où l'on regarde n'a de sens **que**
        /// pendant un contournement ; le reste du temps, ça fait décrire un arc au chien
        /// qui part de dos, et il n'a plus l'air d'aller droit à sa gamelle.
        /// </param>
        public static Vector3 Steer(Transform body, Vector3 desired, float remaining,
            out float clearance, out bool deviated)
        {
            var origin = body.position + Vector3.up * (ProbeHeight * body.localScale.y);
            var range = Mathf.Min(LookAhead, Mathf.Max(0.25f, remaining));

            clearance = Clearance(body, origin, desired, range);
            deviated = true;

            if (clearance >= range)
            {
                deviated = false;
                return desired;
            }

            // Le côté vers lequel dévier n'est pas neutre : à obstacle centré, partir
            // toujours du même côté fait que deux chiens qui se croisent choisissent le
            // même et se collent. On tranche sur ce qui est libre, pas sur une préférence.
            var best = desired;
            var bestClearance = -1f;

            foreach (var deviation in Deviations)
            {
                var left = Quaternion.Euler(0f, -deviation, 0f) * desired;
                var right = Quaternion.Euler(0f, deviation, 0f) * desired;

                var leftClearance = Clearance(body, origin, left, range);
                var rightClearance = Clearance(body, origin, right, range);

                // Dès qu'un côté passe, on le prend : c'est le plus petit écart qui
                // convient, donc la trajectoire la plus proche de la ligne droite.
                if (leftClearance >= range || rightClearance >= range)
                {
                    clearance = Mathf.Max(leftClearance, rightClearance);
                    return leftClearance >= rightClearance ? left : right;
                }

                if (leftClearance > bestClearance)
                {
                    bestClearance = leftClearance;
                    best = left;
                }

                if (rightClearance > bestClearance)
                {
                    bestClearance = rightClearance;
                    best = right;
                }
            }

            // Rien de franchement libre : on longe par le moins encombré plutôt que de
            // pousser contre l'obstacle. Le chien glisse le long du mur au lieu de vibrer.
            clearance = Mathf.Max(0f, bestClearance);
            return best;
        }

        /// <summary>
        /// Vrai quand on peut aller d'un point à l'autre en ligne droite sans rien
        /// heurter. Sert à écarter les destinations posées dans un meuble : mieux vaut
        /// retirer un point de promenade que d'envoyer le chien pousser une armoire.
        /// </summary>
        public static bool PathIsClear(Transform body, Vector3 from, Vector3 to)
        {
            var origin = from + Vector3.up * (ProbeHeight * body.localScale.y);
            var direction = to - from;
            direction.y = 0f;

            var distance = direction.magnitude;

            if (distance < 0.05f)
            {
                return true;
            }

            return Clearance(body, origin, direction / distance, distance) >= distance;
        }

        /// <summary>
        /// Ce qui est libre droit devant, dans un cap donné. Un appelant qui n'avance pas
        /// dans la direction rendue par <see cref="Steer"/> doit mesurer la sienne : une
        /// distance libre relevée dans un cap ne dit rien d'un autre.
        /// </summary>
        public static float ClearanceAhead(Transform body, Vector3 direction, float range)
        {
            var origin = body.position + Vector3.up * (ProbeHeight * body.localScale.y);

            return Clearance(body, origin, direction, Mathf.Max(0.05f, range));
        }

        /// <summary>
        /// La distance dont on peut avancer dans un cap sans entrer dans quoi que ce soit.
        /// C'est <see cref="StandOff"/> qui tient le chien à distance du mur : la mesure
        /// part de son centre, pas de son museau.
        /// </summary>
        public static float Advance(float clearance, float step) =>
            Mathf.Min(step, Mathf.Max(0f, clearance - StandOff));

        /// <summary>
        /// Distance jusqu'au premier obstacle qui compte, bornée par <paramref name="range"/>.
        ///
        /// Trois rayons parallèles plutôt qu'un balayage de sphère, et ce n'est pas un
        /// détail : une sphère qui démarre déjà dans un volume rend une distance nulle
        /// **quelle que soit la direction**, ce qui arrive dès qu'on longe un mur d'un peu
        /// près et laisse le chien sans aucune direction préférable aux autres. Un rayon
        /// part d'un point, et ce point n'est dans un mur que si le chien l'est aussi.
        /// L'écartement des deux moustaches tient lieu de largeur d'épaules.
        /// </summary>
        private static float Clearance(Transform body, Vector3 origin, Vector3 direction,
            float range)
        {
            var side = Vector3.Cross(Vector3.up, direction).normalized * BodyRadius;

            return Mathf.Min(
                Whisker(body, origin, direction, range),
                Whisker(body, origin + side, direction, range),
                Whisker(body, origin - side, direction, range));
        }

        /// <summary>Un rayon, et la distance de ce qu'il rencontre qui mérite un détour.</summary>
        private static float Whisker(Transform body, Vector3 origin, Vector3 direction,
            float range)
        {
            var root = body.root;
            var count = Physics.RaycastNonAlloc(origin, direction, Hits, range, ~0,
                QueryTriggerInteraction.Ignore);

            var nearest = range;

            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];

                // Sa propre coque : elle est sur « Default » comme le reste, et le chien
                // se contournerait lui-même.
                if (hit.collider == null || hit.collider.transform.IsChildOf(root))
                {
                    continue;
                }

                // Ce qui est bas se franchit. Le seuil porte sur la hauteur du volume, pas
                // sur celle de son sommet : une applique accrochée à 2 m ne barre pas le
                // passage, et son volume est plat.
                if (hit.collider.bounds.size.y < MinObstacleHeight)
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                }
            }

            return nearest;
        }
    }
}
