using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Une tache de saleté posée sur le chien. Ticket J1-09.
    ///
    /// Un simple quad plaqué sur une facette du maillage plutôt qu'un masque peint dans
    /// une texture : ça évite de toucher au shader Synty, ça reste net en aplat, et ça
    /// se lit très bien sur du bas-poly.
    /// </summary>
    public class DirtSpot : MonoBehaviour
    {
        [SerializeField] private Renderer quad;

        [SerializeField, Tooltip("Formes de tache disponibles. Une est tirée par index " +
                                 "pour qu'aucune tache ne soit identique à sa voisine.")]
        private Mesh[] shapeVariants;

        [SerializeField] private MeshFilter meshFilter;

        private MaterialPropertyBlock _block;
        private Color _baseColor;
        private float _baseScale;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public int Index { get; private set; }

        public void Initialise(int index, float scale, Color color)
        {
            Index = index;
            _baseScale = scale;
            _baseColor = color;

            if (quad == null)
            {
                quad = GetComponentInChildren<Renderer>();
            }

            if (meshFilter == null)
            {
                meshFilter = GetComponent<MeshFilter>();
            }

            // Une forme différente par tache, plus une rotation libre autour de la
            // normale : sans ça, douze taches identiques se voient tout de suite.
            if (meshFilter != null && shapeVariants != null && shapeVariants.Length > 0)
            {
                meshFilter.sharedMesh = shapeVariants[Mathf.Abs(index) % shapeVariants.Length];
            }

            transform.localRotation *= Quaternion.Euler(0f, 0f, index * 47f % 360f);

            _block = new MaterialPropertyBlock();
            transform.localScale = Vector3.one * scale;
            Apply(0f);
        }

        /// <summary>
        /// Reflète l'avancement du frottage : la tache rétrécit et s'efface. À 1 elle
        /// disparaît complètement.
        /// </summary>
        public void Apply(float scrubbed)
        {
            if (quad == null)
            {
                return;
            }

            var remaining = 1f - Mathf.Clamp01(scrubbed);

            if (remaining <= 0.001f)
            {
                quad.enabled = false;
                return;
            }

            quad.enabled = true;

            // L'effacement passe par la taille et non par l'alpha : la transparence URP
            // demande une configuration de mots-clés fragile, et un rétrécissement se
            // lit tout aussi bien sur un aplat.
            transform.localScale = Vector3.one * (_baseScale * Mathf.Lerp(0.15f, 1f, remaining));

            // La tache s'éclaircit vers la couleur du poil à mesure qu'elle part.
            var color = Color.Lerp(new Color(0.75f, 0.70f, 0.62f), _baseColor, remaining);

            quad.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _block.SetColor(ColorId, color);
            quad.SetPropertyBlock(_block);
        }
    }
}
