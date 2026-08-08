using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PensionRoyale.Rooms
{
    /// <summary>
    /// Donne à voir l'aménagement d'une pièce : les décorations que la joueuse y a posées,
    /// et la couleur dont elle a repeint ses murs et son sol. Ticket J1-18.
    ///
    /// C'est le chaînon qui manquait : <c>DecorItem.Prefab</c> n'était instancié nulle
    /// part, donc une décoration achetée et affectée à une chambre restait invisible.
    ///
    /// Les positions viennent de <see cref="PlacedDecor"/> et sont **locales à la pièce**.
    /// Elles sont donc appliquées dans le repère de l'ancrage : une pièce déplacée par le
    /// constructeur de scène emmène son mobilier avec elle, ce qu'un repère monde ne ferait
    /// pas.
    /// </summary>
    public class RoomFurnishing : MonoBehaviour
    {
        [SerializeField] private PensionRunner runner;

        [SerializeField, Tooltip("Identifiant de la pièce, tel qu'il figure dans sa RoomDefinition.")]
        private string roomId;

        [SerializeField, Tooltip("Repère de la pièce. Les positions des décorations lui sont " +
                                 "relatives, et c'est ce qui les fait suivre la pièce.")]
        private Transform anchor;

        [SerializeField, Tooltip("Panneaux de mur que la peinture de la pièce colore.")]
        private Renderer[] wallRenderers = System.Array.Empty<Renderer>();

        [SerializeField, Tooltip("Dalles de sol que la peinture de la pièce colore.")]
        private Renderer[] floorRenderers = System.Array.Empty<Renderer>();

        [SerializeField, Tooltip("Ce qu'on pose dans une pièce encore verrouillée : le " +
                                 "panneau d'abord, puis des cartons. Câblé par le " +
                                 "constructeur de scène.")]
        private GameObject[] lockedProps = System.Array.Empty<GameObject>();

        /// <summary>
        /// Les matériaux Synty tournent sous « Synty/Generic_Basic », dont la teinte
        /// s'appelle « _BaseColor » comme dans URP/Lit. Mesuré, pas supposé.
        /// </summary>
        private static readonly int TintProperty = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// Teinte d'une pièce fermée : sombre, désaturée, plus froide que toute la gamme
        /// de peinture. Une pièce verrouillée et une pièce ouverte étaient jusqu'ici
        /// identiques à l'écran — le constructeur les meuble pareil — donc l'ouvrir ne se
        /// voyait pas, et l'achat n'avait aucune récompense. C'est l'éclairage éteint des
        /// travaux, appliqué aux mêmes surfaces que la peinture.
        /// </summary>
        private static readonly Color LockedTint = new Color(0.38f, 0.37f, 0.36f);

        /// <summary>
        /// Où se posent les objets de condamnation, en repère local à l'ancrage. Le +Z
        /// local pointe vers le couloir, donc vers la caméra : le premier emplacement est
        /// donc en plein cadre, et c'est là que va le panneau. Les suivants encombrent le
        /// devant de la pièce, ce qui se lit comme un passage barré.
        /// </summary>
        private static readonly (Vector3 position, float rotationY)[] LockedLayout =
        {
            (new Vector3(0.15f, 0f, 1.35f), 0f),
            (new Vector3(-1.05f, 0f, 1.05f), 25f),
            (new Vector3(0.95f, 0f, 1.15f), -18f),
            (new Vector3(-0.55f, 0f, 0.45f), 8f),
            (new Vector3(1.30f, 0f, 0.35f), 40f),
            (new Vector3(-1.35f, 0f, 0.15f), -35f)
        };

        private const string DecorRootName = "Décorations";
        private const string LockRootName = "Condamnation";

        private Transform _decorRoot;
        private Transform _lockRoot;
        /// <summary>Le matériau d'origine de chaque surface, avant toute peinture.</summary>
        private readonly Dictionary<Renderer, Material> _originals = new();

        /// <summary>Une instance peinte par matériau partagé rencontré.</summary>
        private readonly Dictionary<Material, Material> _painted = new();

        /// <summary>
        /// Empreinte du dernier aménagement affiché. Reconstruire à chaque image coûterait
        /// une instanciation de prefab par décoration et par image ; on ne refait donc le
        /// travail que si le contenu a réellement bougé.
        /// </summary>
        private string _signature;

        private void OnEnable()
        {
            if (runner != null)
            {
                runner.Changed += Refresh;
            }

            Refresh();
        }

        /// <summary>
        /// Le runner construit sa partie dans Awake : au premier OnEnable elle peut ne pas
        /// exister encore, et rien ne garantit qu'un évènement suive tout de suite.
        /// </summary>
        private void Start() => Refresh();

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.Changed -= Refresh;
            }
        }

        /// <summary>
        /// Remet la pièce en accord avec son état. Publique parce que la pose à la Sims
        /// déplacera des objets sans passer par le runner.
        /// </summary>
        public void Refresh()
        {
            var state = runner != null && runner.Game != null
                ? runner.Game.Rooms.FindState(roomId)
                : null;

            if (state == null || anchor == null)
            {
                return;
            }

            var signature = BuildSignature(state);

            if (signature == _signature)
            {
                return;
            }

            _signature = signature;

            RebuildDecor(state);
            RebuildLock(state);
            ApplyPaint(state);
        }

        private string BuildSignature(RoomState state)
        {
            var signature = new StringBuilder();

            for (var i = 0; i < state.PlacedDecor.Count; i++)
            {
                var placed = state.PlacedDecor[i];
                signature.Append(placed.ItemId).Append('@')
                    .Append(placed.LocalPosition).Append('/')
                    .Append(placed.RotationY).Append(';');
            }

            // Les couleurs entrent dans l'empreinte : sans elles, repeindre une pièce sans
            // rien y déplacer ne déclencherait aucune mise à jour. Le verrou aussi, sinon
            // débloquer une pièce ne changerait rien à l'écran tant que la joueuse n'y a
            // pas bougé un meuble.
            signature.Append(state.HasWallColour ? state.WallColour.ToString() : "-")
                .Append(state.HasFloorColour ? state.FloorColour.ToString() : "-")
                .Append(state.Unlocked ? "+" : "!");

            return signature.ToString();
        }

        private void RebuildDecor(RoomState state)
        {
            if (_decorRoot == null)
            {
                var found = anchor.Find(DecorRootName);
                _decorRoot = found != null ? found : new GameObject(DecorRootName).transform;
                _decorRoot.SetParent(anchor, false);
            }

            for (var i = _decorRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_decorRoot.GetChild(i).gameObject);
            }

            var shop = runner.Game.Shop;

            for (var i = 0; i < state.PlacedDecor.Count; i++)
            {
                var placed = state.PlacedDecor[i];
                var item = shop.Get(placed.ItemId);

                if (item == null || item.Prefab == null)
                {
                    // Un objet du catalogue sans prefab est un oubli de saisie, pas une
                    // situation de jeu : il doit se voir dans la console.
                    Debug.LogWarning($"[Rooms] « {placed.ItemId} » n'a pas de prefab, rien à " +
                                     $"poser dans « {roomId} ».");
                    continue;
                }

                var instance = Instantiate(item.Prefab, _decorRoot);
                instance.name = placed.ItemId;
                instance.transform.localPosition = placed.LocalPosition;
                instance.transform.localRotation = Quaternion.Euler(0f, placed.RotationY, 0f);
            }
        }

        /// <summary>
        /// Pose ou retire la condamnation d'une pièce, d'après <c>RoomState.Unlocked</c>
        /// et rien d'autre : aucune liste de pièces fermées n'est écrite ici, sans quoi
        /// ajouter une chambre au catalogue laisserait un panneau à vendre devant une
        /// chambre ouverte, ou l'inverse.
        /// </summary>
        private void RebuildLock(RoomState state)
        {
            if (_lockRoot != null)
            {
                Destroy(_lockRoot.gameObject);
                _lockRoot = null;
            }

            if (state.Unlocked || lockedProps == null || lockedProps.Length == 0)
            {
                return;
            }

            _lockRoot = new GameObject(LockRootName).transform;
            _lockRoot.SetParent(anchor, false);

            for (var i = 0; i < lockedProps.Length; i++)
            {
                if (lockedProps[i] == null)
                {
                    continue;
                }

                var pose = LockedLayout[i % LockedLayout.Length];
                var instance = Instantiate(lockedProps[i], _lockRoot);
                instance.transform.localPosition = pose.position;
                instance.transform.localRotation = Quaternion.Euler(0f, pose.rotationY, 0f);
            }
        }

        /// <summary>
        /// Applique la peinture de la pièce.
        ///
        /// Murs et dalles partagent leurs matériaux entre toutes les pièces : écrire dans
        /// <c>sharedMaterial</c> repeindrait la pension entière. Il faut donc du par-pièce,
        /// et les deux candidats ont été mesurés en jeu, dans la scène de la pension, sur
        /// le **pire cas** — les six pièces murées repeintes d'un coup, soit 50 renderers :
        ///
        ///   sans peinture                    drawCalls 295  setPass 13  matériaux 14
        ///   MaterialPropertyBlock            drawCalls 295  setPass 21  matériaux 14
        ///   une instance de matériau/pièce   drawCalls 294  setPass 13  matériaux 26
        ///
        /// Le bloc de propriétés a gagné cet arbitrage pendant deux jours, sur ces chiffres
        /// et sur ce raisonnement : huit changements d'état bornés une fois pour toutes
        /// valaient mieux qu'une durée de vie d'asset à gérer.
        ///
        /// **Le téléphone a tranché autrement.** Sur l'appareil, les murs et les dalles —
        /// et eux seuls, c'est-à-dire exactement les surfaces qui recevaient un bloc —
        /// s'affichaient en mosaïque de fragments d'atlas, laissant voir le décor derrière,
        /// pendant que chiens, meubles et jouets étaient impeccables. Le bloc de propriétés
        /// est documenté comme incompatible avec le SRP Batcher : sur un pilote de bureau
        /// ça passe, sur celui d'un téléphone non.
        ///
        /// On paie donc les douze matériaux. Une instance par matériau **partagé** et par
        /// pièce, pas une par renderer : les murs d'une même pièce partagent leur matériau.
        /// Elles sont détruites avec la pièce, sous peine de fuite à chaque rechargement.
        ///
        /// La mesure ci-dessus reste vraie, et c'est justement l'intérêt de l'avoir gardée :
        /// elle dit ce que coûte le remède, pas ce qu'il faut choisir. Un banc d'essai sur
        /// PC ne pouvait pas voir le seul argument qui comptait.
        /// </summary>
        private void ApplyPaint(RoomState state)
        {
            if (!state.Unlocked)
            {
                // Une pièce fermée passe avant la peinture : la joueuse peut très bien
                // avoir choisi ses teintes avant de l'ouvrir, et une pièce condamnée mais
                // fraîchement repeinte n'aurait plus l'air fermée du tout.
                Tint(wallRenderers, LockedTint);
                Tint(floorRenderers, LockedTint);
                return;
            }

            // Un bloc de propriétés survit à l'ouverture : sans cette remise à zéro, une
            // pièce jamais repeinte garderait pour toujours le gris qu'on lui avait posé
            // quand elle était fermée, et l'achat n'aurait rien changé à l'image.
            if (state.HasWallColour)
            {
                Tint(wallRenderers, state.WallColour);
            }
            else
            {
                ClearTint(wallRenderers);
            }

            if (state.HasFloorColour)
            {
                Tint(floorRenderers, state.FloorColour);
            }
            else
            {
                ClearTint(floorRenderers);
            }
        }

        /// <summary>Rend leur matériau d'origine aux surfaces, sans teinte par-dessus.</summary>
        private void ClearTint(IReadOnlyList<Renderer> renderers)
        {
            for (var i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }

                Restore(renderers[i]);
            }
        }

        /// <summary>Rend à un renderer le matériau partagé qu'il avait avant peinture.</summary>
        private void Restore(Renderer renderer)
        {
            if (_originals.TryGetValue(renderer, out var original) && original != null)
            {
                renderer.sharedMaterial = original;
            }
        }

        /// <summary>
        /// Peint des surfaces, par instance de matériau.
        ///
        /// Une instance par matériau partagé et par pièce, jamais une par renderer : les
        /// murs d'une même pièce partagent leur matériau, il n'en faut donc qu'un pour
        /// tous. C'est ce qui ramène le surcoût aux douze matériaux mesurés plus haut, et
        /// non aux cinquante renderers.
        /// </summary>
        private void Tint(IReadOnlyList<Renderer> renderers, Color colour)
        {
            for (var i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];

                if (renderer == null)
                {
                    continue;
                }

                // Le matériau d'origine se retient à la première peinture : après, le
                // renderer porte une instance, et le relire donnerait l'instance.
                if (!_originals.TryGetValue(renderer, out var original))
                {
                    original = renderer.sharedMaterial;
                    _originals[renderer] = original;
                }

                if (original == null)
                {
                    continue;
                }

                if (!_painted.TryGetValue(original, out var instance) || instance == null)
                {
                    _painted[original] = instance = new Material(original)
                    {
                        name = $"{original.name} (peint)"
                    };
                }

                instance.SetColor(TintProperty, colour);
                renderer.sharedMaterial = instance;
            }
        }

        /// <summary>
        /// Les instances créées meurent avec la pièce. Un matériau instancié qui n'est
        /// jamais détruit fuit à chaque rechargement de scène, et la pension se reconstruit
        /// à chaque démarrage.
        /// </summary>
        private void OnDestroy()
        {
            foreach (var instance in _painted.Values)
            {
                if (instance != null)
                {
                    Destroy(instance);
                }
            }

            _painted.Clear();
            _originals.Clear();
        }
    }
}
