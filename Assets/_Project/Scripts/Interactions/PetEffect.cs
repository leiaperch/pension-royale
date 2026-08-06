using UnityEngine;

namespace PensionRoyale.Interactions
{
    /// <summary>
    /// Le cœur qui s'envole quand on caresse un chien.
    ///
    /// Rose bordé de blanc, comme demandé : deux exemplaires du même maillage, le blanc
    /// derrière et légèrement plus grand. Ça donne un contour net sans texture ni shader
    /// particulier, et ça reste lisible sur n'importe quel fond.
    ///
    /// Le maillage est fabriqué une fois pour toutes et partagé : un cœur par caresse
    /// serait du gaspillage pour une forme de quarante sommets.
    /// </summary>
    public class PetEffect : MonoBehaviour
    {
        [SerializeField] private float rise = 1.1f;
        [SerializeField] private float duration = 1.1f;
        [SerializeField] private float scale = 0.75f;
        [SerializeField] private float drift = 0.25f;

        private static Mesh _heart;
        private static Material _pink;
        private static Material _white;

        private Transform _fill;
        private Transform _outline;
        private Camera _camera;
        private Vector3 _origin;
        private float _elapsed;
        private float _sway;

        /// <summary>Fait apparaître un cœur au-dessus d'un point du monde.</summary>
        public static void Spawn(Vector3 worldPosition, float seed = 0f)
        {
            var host = new GameObject("Cœur");
            host.transform.position = worldPosition;
            var effect = host.AddComponent<PetEffect>();
            effect._sway = seed;
        }

        private void Awake()
        {
            EnsureShared();

            _camera = Camera.main;
            _origin = transform.position;

            _outline = MakeQuad("Contour", _white, 1.3f);
            _fill = MakeQuad("Cœur", _pink, 1f);

            // Le contour est très légèrement derrière : sans ce décalage, les deux
            // maillages coplanaires clignotent l'un sur l'autre.
            _outline.localPosition = new Vector3(0f, 0f, 0.004f);
        }

        private Transform MakeQuad(string quadName, Material material, float factor)
        {
            var go = new GameObject(quadName);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * (scale * factor);

            go.AddComponent<MeshFilter>().sharedMesh = _heart;

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return go.transform;
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            var t = _elapsed / duration;

            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            // Monte en ralentissant, avec un léger balancement : un cœur qui monte tout
            // droit à vitesse constante a l'air d'un ascenseur.
            var eased = 1f - (1f - t) * (1f - t);
            var sway = Mathf.Sin((t * 3f + _sway) * Mathf.PI) * drift;

            transform.position = _origin + new Vector3(sway, rise * eased, 0f);

            if (_camera == null)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                transform.forward = _camera.transform.forward;
            }

            // Petit rebond à l'apparition, puis fondu en fin de course.
            var pop = t < 0.18f ? Mathf.Lerp(0.4f, 1.12f, t / 0.18f) : Mathf.Lerp(1.12f, 1f, (t - 0.18f) / 0.3f);
            transform.localScale = Vector3.one * Mathf.Min(pop, 1.12f);

            // Pas de fondu : la transparence URP se configure par mots-clés et se casse
            // en silence. Le cœur disparaît en rétrécissant sur la fin, ce qui se lit
            // tout aussi bien.
            if (t > 0.7f)
            {
                var shrink = 1f - (t - 0.7f) / 0.3f;
                transform.localScale = Vector3.one * shrink;
            }
        }

        private static void SetAlpha(Transform target, float alpha)
        {
            var renderer = target.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);

            var color = renderer.sharedMaterial.color;
            color.a = alpha;
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }

        private static void EnsureShared()
        {
            if (_heart != null)
            {
                return;
            }

            _heart = BuildHeartMesh();

            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            _pink = new Material(shader) { name = "M_Coeur" };
            _pink.SetColor("_BaseColor", new Color(0.96f, 0.44f, 0.62f));

            _white = new Material(shader) { name = "M_CoeurContour" };
            _white.SetColor("_BaseColor", Color.white);
        }

        /// <summary>
        /// Cœur paramétrique classique, en éventail de triangles autour du centre.
        /// Face visible du côté -Z, comme un Quad Unity.
        /// </summary>
        private static Mesh BuildHeartMesh()
        {
            const int points = 40;
            var vertices = new Vector3[points + 1];
            var normals = new Vector3[points + 1];
            var triangles = new int[points * 3];

            vertices[0] = new Vector3(0f, -0.05f, 0f);
            normals[0] = Vector3.back;

            for (var i = 0; i < points; i++)
            {
                var a = (float)i / points * Mathf.PI * 2f;
                var sin = Mathf.Sin(a);
                var cos = Mathf.Cos(a);

                var x = 16f * sin * sin * sin;
                var y = 13f * cos - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);

                vertices[i + 1] = new Vector3(x / 32f, y / 32f, 0f);
                normals[i + 1] = Vector3.back;
            }

            for (var i = 0; i < points; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % points;
                triangles[i * 3 + 2] = 1 + i;
            }

            var mesh = new Mesh
            {
                name = "Coeur",
                vertices = vertices,
                normals = normals,
                triangles = triangles
            };

            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
