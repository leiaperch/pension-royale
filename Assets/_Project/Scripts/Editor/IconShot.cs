using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PensionRoyale.EditorTools
{
    /// <summary>
    /// Rend l'icône de l'application, avec les assets du jeu plutôt qu'un dessin à part.
    ///
    /// Une icône dessinée ailleurs ment toujours un peu sur ce qu'on va trouver dedans.
    /// Celle-ci est un rendu du chien du jeu, dans ses couleurs d'interface, sur la scène
    /// la plus dépouillée possible : ce que la joueuse voit sur son téléphone est
    /// littéralement ce qu'elle verra en ouvrant.
    /// </summary>
    public static class IconShot
    {
        private const string OutputDir = "Captures";
        private const int Size = 1024;
        private const string AssetDir = "Assets/_Project/Art";
        private const string IconAsset = AssetDir + "/Icone.png";

        private static readonly Color Teal = new Color(0.18f, 0.71f, 0.77f);
        private static readonly Color Cream = new Color(1f, 0.97f, 0.91f);

        public static void Execute()
        {
            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var dog = Pose();

            if (dog == null)
            {
                Debug.LogError("[Icone] Chien introuvable.");
                return;
            }

            Sun();

            // Le cadre d'abord, le disque ensuite : il se centre sur ce que la caméra
            // regarde, au lieu d'être posé à des coordonnées devinées puis rattrapées.
            var camera = Frame(dog);
            Disc(camera.transform.position);
            Shoot(camera, Path.Combine(OutputDir, "icone.png"));

            // Et une copie dans les assets : une icône n'est utilisable par le build que
            // si Unity la connaît, et un PNG posé hors du projet ne l'est pas.
            Directory.CreateDirectory(AssetDir);
            File.Copy(Path.Combine(OutputDir, "icone.png"), IconAsset, true);
            AssetDatabase.ImportAsset(IconAsset, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(IconAsset) as TextureImporter;

            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 1024;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            Debug.Log($"[Icone] {OutputDir}/icone.png et {IconAsset}, en {Size}x{Size}.");
        }

        /// <summary>Le chien, assis, dans la pose exacte du clip du jeu.</summary>
        private static GameObject Pose()
        {
            var prefab = AssetDatabase.FindAssets("SK_Dog_GoldenRetrieve_01 t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .FirstOrDefault(p => p != null);

            if (prefab == null)
            {
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = Vector3.zero;

            var clip = AssetDatabase.FindAssets("_POLYGON_Dog_Sitting t:Model")
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

            if (clip != null)
            {
                // Une pose figée, pas une animation : on échantillonne le clip à un instant
                // choisi. C'est la seule façon d'obtenir la pose du jeu sans mode Play.
                clip.SampleAnimation(instance, 0.4f);
            }

            // L'orientation se pose **après** l'échantillonnage, et non avant.
            //
            // Le clip anime aussi la racine : le sampler la réécrit, et la rotation posée
            // avant lui disparaissait sans laisser de trace. Deux essais de cadrage y sont
            // passés, à se demander pourquoi le chien montrait obstinément son dos quel que
            // soit l'angle demandé.
            instance.transform.rotation = Quaternion.Euler(0f, 158f, 0f);

            return instance;
        }

        private static void Sun()
        {
            var sunObject = new GameObject("Soleil");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.97f, 0.9f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.None;

            // De face et un peu de côté : une icône se lit à seize pixels, et l'ombre
            // portée d'un soleil rasant y ferait une tache illisible.
            sunObject.transform.rotation = Quaternion.Euler(28f, 200f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.75f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.58f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f);
        }

        /// <summary>Le disque crème derrière le chien, qui le détache du fond turquoise.</summary>
        private static void Disc(Vector3 centreOfFrame)
        {
            const int texture = 512;
            var pixels = new Color[texture * texture];
            var centre = (texture - 1) * 0.5f;
            var radius = centre * 0.97f;

            for (var y = 0; y < texture; y++)
            {
                for (var x = 0; x < texture; x++)
                {
                    var d = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre));

                    // Un bord adouci sur deux pixels : un disque à bord dur crénèle dès
                    // qu'on réduit l'icône, et une icône passe l'essentiel de sa vie petite.
                    var a = Mathf.Clamp01((radius - d) * 0.5f);
                    pixels[y * texture + x] = new Color(Cream.r, Cream.g, Cream.b, a);
                }
            }

            var map = new Texture2D(texture, texture, TextureFormat.RGBA32, false);
            map.SetPixels(pixels);
            map.Apply();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Disque";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.position = new Vector3(centreOfFrame.x, centreOfFrame.y, 1.6f);

            // Un peu plus large que la tête, jamais jusqu'au bord : Android recadre les
            // icônes en cercle ou en carré arrondi selon le lanceur, et ce qui touche le
            // bord se fait rogner.
            quad.transform.localScale = Vector3.one * 0.80f;

            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.mainTexture = map;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", 5f);
            material.SetFloat("_DstBlend", 10f);
            material.renderQueue = 3000;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            quad.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Camera Frame(GameObject dog)
        {
            var cameraObject = new GameObject("Camera icone");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Teal;
            camera.orthographic = true;

            // Cadré sur la **tête**, dont on prend l'os plutôt qu'une estimation.
            //
            // Estimer sa hauteur depuis l'emprise du chien donnait un cadrage à retoucher
            // à chaque essai, et une caméra inclinée décalait en plus le disque de trente
            // centimètres vers le haut — le disque est loin derrière, et une inclinaison
            // se paie proportionnellement à la distance. Sans inclinaison et sur l'os,
            // tout tombe juste du premier coup.
            // Les os s'appellent « neck_C0_head_joint » et « snout_C0_0_joint » : un
            // filtre sur « commence par head » n'en trouvait aucun et retombait
            // silencieusement sur le centre du corps, d'où un cadrage sur les pattes.
            var bones = dog.GetComponentsInChildren<Transform>();
            var head = bones.FirstOrDefault(t => t.name.Contains("head"));
            var snout = bones.FirstOrDefault(t => t.name.Contains("snout"));

            // Le milieu des deux : le centre du visage, et non le sommet du crâne.
            var aim = head != null && snout != null
                ? (head.position + snout.position) * 0.5f
                : dog.transform.position + Vector3.up * 0.8f;

            camera.orthographicSize = 0.42f;
            // Décalée de cinq centimètres : le chien est tourné de trois quarts, donc son
            // corps déborde du côté opposé à son regard et le déséquilibre. On recentre sur
            // la masse, pas sur l'os.
            cameraObject.transform.position = new Vector3(aim.x - 0.05f, aim.y, -1.9f);
            cameraObject.transform.rotation = Quaternion.identity;

            return camera;
        }

        private static void Shoot(Camera camera, string path)
        {
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(Size, Size, TextureFormat.RGB24, false);

            try
            {
                camera.targetTexture = target;
                camera.Render();

                var previous = RenderTexture.active;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                readback.Apply();
                RenderTexture.active = previous;

                File.WriteAllBytes(path, readback.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(readback);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
