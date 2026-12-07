using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Passe de la vue du bureau (la position de départ de la caméra) à l'écran de l'ordinateur,
    /// cadré pour remplir la fenêtre du jeu et rester lisible. Échap recule ou revient à l'écran
    /// (pas Tab, qui fait passer d'un champ de texte à l'autre dans l'interface).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class DeskCamera : MonoBehaviour
    {
        [Tooltip("L'écran à cadrer.")]
        [SerializeField] MonitorDisplay screen;
        [SerializeField] KeyCode toggleKey = KeyCode.Escape;

        [Tooltip("Temps passé sur la vue du bureau au lancement, avant de s'approcher de l'écran.")]
        [SerializeField, Min(0f)] float secondsBeforeZoom = 1.5f;
        [SerializeField, Min(0.01f)] float transitionSeconds = 1.2f;
        [Tooltip("Marge autour de l'écran : 1 le cadre au bord près, 1.1 laisse voir un peu du moniteur.")]
        [SerializeField, Range(1f, 1.5f)] float framingMargin = 1.04f;

        Camera _camera;
        Vector3 _deskPosition;
        Quaternion _deskRotation;
        Vector3 _transitionStartPosition;
        Quaternion _transitionStartRotation;
        float _transitionStartTime;
        bool _focusOnScreen;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _deskPosition = transform.position;
            _deskRotation = transform.rotation;
            // Pas de transition en cours au lancement.
            _transitionStartTime = -transitionSeconds;
        }

        void Start()
        {
            if (screen) Invoke(nameof(FocusScreen), secondsBeforeZoom);
        }

        void Update()
        {
            if (screen && Input.GetKeyDown(toggleKey))
            {
                CancelInvoke(nameof(FocusScreen));
                SetFocus(!_focusOnScreen);
            }

            float t = Mathf.SmoothStep(0f, 1f, (Time.time - _transitionStartTime) / transitionSeconds);
            GetTargetPose(out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(Vector3.Lerp(_transitionStartPosition, position, t),
                                             Quaternion.Slerp(_transitionStartRotation, rotation, t));
        }

        void FocusScreen() => SetFocus(true);

        void SetFocus(bool onScreen)
        {
            _focusOnScreen = onScreen;
            _transitionStartPosition = transform.position;
            _transitionStartRotation = transform.rotation;
            _transitionStartTime = Time.time;
        }

        // Recalculée à chaque image : le cadrage suit un changement de taille de la fenêtre.
        void GetTargetPose(out Vector3 position, out Quaternion rotation)
        {
            if (!_focusOnScreen || !screen)
            {
                position = _deskPosition;
                rotation = _deskRotation;
                return;
            }

            Transform quad = screen.transform;
            // Distance à laquelle l'écran tient en hauteur et en largeur dans le champ de la caméra.
            float halfHeight = quad.lossyScale.y / 2f * framingMargin;
            float halfWidth = quad.lossyScale.x / 2f * framingMargin;
            float tanHalfFov = Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad / 2f);
            float distance = Mathf.Max(halfHeight / tanHalfFov, halfWidth / (tanHalfFov * _camera.aspect));

            // La face visible du quad regarde vers -Z local : la caméra se place de ce côté, en face.
            Vector3 facing = -quad.forward;
            position = quad.position + facing * distance;
            rotation = Quaternion.LookRotation(-facing, quad.up);
        }
    }
}
