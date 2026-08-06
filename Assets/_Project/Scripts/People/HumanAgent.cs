using System;
using System.Collections;
using UnityEngine;

namespace PensionRoyale.People
{
    /// <summary>
    /// Fait marcher un humain, membres compris.
    ///
    /// Le balancement est calculé, pas joué : le pack ne livre aucune animation humaine,
    /// et écrire un cycle de marche Humanoïde à l'aveugle coûterait des dizaines d'essais
    /// pour un personnage qui fait quarante pixels de haut à l'écran. Deux sinusoïdes en
    /// opposition sur les cuisses et les bras suffisent à lire « quelqu'un marche », et
    /// ça reste entièrement pilotable depuis la vitesse.
    /// </summary>
    public class HumanAgent : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 1.5f;
        [SerializeField] private float turnSpeed = 480f;
        [SerializeField] private float arriveDistance = 0.35f;

        [SerializeField, Tooltip("Amplitude du balancement des membres, en degrés.")]
        private float swingAngle = 26f;

        [SerializeField, Tooltip("Pas par seconde. Trop haut, le personnage trottine.")]
        private float stepRate = 1.7f;

        private Transform _leftLeg, _rightLeg, _leftArm, _rightArm;
        private Quaternion _leftLegRest, _rightLegRest, _leftArmRest, _rightArmRest;
        private Coroutine _routine;
        private float _phase;

        public bool IsMoving { get; private set; }

        private void Awake()
        {
            var animator = GetComponent<Animator>();

            if (animator == null || animator.avatar == null || !animator.avatar.isValid)
            {
                return;
            }

            _leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _rightLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

            // La pose de repos est celle que le constructeur a cuite dans le prefab. On la
            // mémorise pour y revenir exactement à l'arrêt.
            if (_leftLeg != null) _leftLegRest = _leftLeg.localRotation;
            if (_rightLeg != null) _rightLegRest = _rightLeg.localRotation;
            if (_leftArm != null) _leftArmRest = _leftArm.localRotation;
            if (_rightArm != null) _rightArmRest = _rightArm.localRotation;
        }

        /// <summary>Envoie l'humain à un point. Un nouvel appel annule le précédent.</summary>
        public void GoTo(Vector3 target, Action onArrive = null)
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
            }

            _routine = StartCoroutine(WalkRoutine(target, onArrive));
        }

        public void Stop()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            IsMoving = false;
            Swing(0f);
        }

        private IEnumerator WalkRoutine(Vector3 target, Action onArrive)
        {
            IsMoving = true;
            target.y = transform.position.y;

            // Un humain qui n'atteint jamais son but doit finir par renoncer, sinon il
            // marche dans un mur jusqu'à la fin de la partie.
            var timeout = 25f;

            while (Vector3.Distance(transform.position, target) > arriveDistance && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                _phase += Time.deltaTime * stepRate * Mathf.PI * 2f;

                var direction = target - transform.position;
                direction.y = 0f;

                if (direction.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        Quaternion.LookRotation(direction),
                        turnSpeed * Time.deltaTime);
                }

                transform.position = Vector3.MoveTowards(
                    transform.position, target, walkSpeed * Time.deltaTime);

                Swing(Mathf.Sin(_phase));
                yield return null;
            }

            IsMoving = false;
            Swing(0f);
            _routine = null;
            onArrive?.Invoke();
        }

        /// <summary>
        /// Jambes et bras opposés : le bras gauche part avec la jambe droite. L'inverse
        /// donne une démarche de pantin qu'on remarque immédiatement, même de loin.
        /// </summary>
        private void Swing(float amount)
        {
            Apply(_leftLeg, _leftLegRest, amount * swingAngle);
            Apply(_rightLeg, _rightLegRest, -amount * swingAngle);
            Apply(_leftArm, _leftArmRest, -amount * swingAngle * 0.6f);
            Apply(_rightArm, _rightArmRest, amount * swingAngle * 0.6f);
        }

        private void Apply(Transform bone, Quaternion rest, float angle)
        {
            if (bone == null)
            {
                return;
            }

            // La rotation se fait autour de l'axe latéral du personnage, pas d'un axe
            // local de l'os : le pack oriente ses os comme il veut, et une rotation
            // locale en X enverrait les jambes de côté.
            var axis = transform.right;
            bone.localRotation = rest;
            bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }
    }
}
