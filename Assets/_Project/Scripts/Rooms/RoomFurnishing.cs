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
        private MaterialPropertyBlock _block;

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
        /// Le SRP Batcher est bien actif (mesuré sur l'asset URP). Contrairement à ce qu'on
        /// lit, le bloc de propriétés ne fait pas exploser les appels de dessin ici : ils ne
        /// bougent pas. Il coûte **huit changements d'état de plus**, et c'est tout, parce
        /// que les renderers concernés sortent du lot groupé par matériau.
        ///
        /// L'instance de matériau ne coûte, elle, aucun changement d'état, mais douze
        /// matériaux de plus à créer, à réassigner et à détruire à chaque changement de
        /// couleur, sous peine de fuite. Huit setPass bornés une fois pour toutes contre
        /// une durée de vie d'asset à gérer : c'est le bloc qui gagne. Et le témoin
        /// « jamais repeint » fait le reste — une pièce non repeinte ne reçoit aucun bloc
        /// et garde son matériau d'origine intact.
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
        private static void ClearTint(IReadOnlyList<Renderer> renderers)
        {
            for (var i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }

                renderers[i].SetPropertyBlock(null);
            }
        }

        private void Tint(IReadOnlyList<Renderer> renderers, Color colour)
        {
            _block ??= new MaterialPropertyBlock();

            for (var i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];

                if (renderer == null)
                {
                    continue;
                }

                // Relire le bloc avant d'écrire : un renderer peut déjà en porter un, et
                // GetPropertyBlock sur un renderer qui n'en a pas rend simplement un bloc
                // vide.
                renderer.GetPropertyBlock(_block);
                _block.SetColor(TintProperty, colour);
                renderer.SetPropertyBlock(_block);
            }
        }
    }
}
