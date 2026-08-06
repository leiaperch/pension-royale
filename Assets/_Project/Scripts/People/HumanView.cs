using UnityEngine;

namespace PensionRoyale.People
{
    /// <summary>
    /// Un humain visible dans la pension : la maîtresse ou le maître qui dépose son chien,
    /// et la personne qui tient l'accueil.
    ///
    /// Même principe que <see cref="Dogs.DogView"/> : une coquille unique portant les neuf
    /// maillages du pack sur un squelette partagé, dont un seul est allumé. Instancier un
    /// prefab par personnage coûterait neuf fois le même squelette pour rien.
    /// </summary>
    public class HumanView : MonoBehaviour
    {
        /// <summary>
        /// Les neuf personnages du pack. L'ordre suit celui des maillages dans le FBX, et
        /// les noms sont ceux du pack : les traduire ferait perdre le lien avec l'asset.
        /// </summary>
        public static readonly string[] MeshNames =
        {
            "Character_Daughter_01",
            "Character_Father_01",
            "Character_Father_02",
            "Character_Mother_01",
            "Character_Mother_02",
            "Character_SchoolBoy_01",
            "Character_SchoolGirl_01",
            "Character_ShopKeeper_01",
            "Character_Son_01"
        };

        [SerializeField] private RuntimeAnimatorController idleController;
        [SerializeField] private RuntimeAnimatorController walkController;

        private SkinnedMeshRenderer[] _meshes;
        private Animator _animator;

        public int MeshIndex { get; private set; } = -1;

        private void Awake() => Collect();

        private void Collect()
        {
            if (_meshes != null)
            {
                return;
            }

            _meshes = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _animator = GetComponent<Animator>();
        }

        /// <summary>
        /// Allume un seul personnage. Un index hors bornes est ramené dans les bornes
        /// plutôt que refusé : cette valeur vient d'un tirage aléatoire, et une exception
        /// au moment où un client se présente ne rendrait service à personne.
        /// </summary>
        public void Bind(int meshIndex)
        {
            Collect();

            MeshIndex = _meshes.Length == 0 ? -1 : ((meshIndex % _meshes.Length) + _meshes.Length) % _meshes.Length;

            for (var i = 0; i < _meshes.Length; i++)
            {
                _meshes[i].enabled = i == MeshIndex;
            }
        }

        public void PlayIdle() => Play(idleController);

        public void PlayWalk() => Play(walkController);

        private void Play(RuntimeAnimatorController controller)
        {
            if (_animator == null || controller == null || _animator.runtimeAnimatorController == controller)
            {
                return;
            }

            _animator.runtimeAnimatorController = controller;
        }
    }
}
