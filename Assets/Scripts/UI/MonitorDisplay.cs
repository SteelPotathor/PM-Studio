using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Affiche l'interface du jeu sur l'écran de l'ordinateur 3D, à placer sur un quad devant la dalle,
    /// de mêmes proportions que DeskLayout (16:10). Deux modes :
    /// - la caméra regarde l'écran bien en face : l'interface est dessinée par-dessus, exactement
    ///   à l'emplacement de l'écran, en pleine résolution, et la souris fonctionne normalement ;
    /// - sinon (vue du bureau, transition) : elle est dessinée dans une texture posée sur la dalle,
    ///   qui suit la perspective, et la souris est ignorée.
    /// Pourquoi pas la souris sur la texture : l'IMGUI garde la position réelle de la souris et la
    /// réapplique à chaque GUI.matrix ou BeginArea ; une position projetée sur l'écran 3D serait écrasée.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class MonitorDisplay : MonoBehaviour
    {
        // Au-delà, la caméra voit l'écran de biais : sa projection n'est plus un rectangle.
        const float FacingToleranceDegrees = 0.5f;

        [Tooltip("La caméra qui regarde l'écran. Vide : Camera.main.")]
        [SerializeField] Camera viewCamera;
        [Tooltip("Résolution de l'image affichée sur la dalle, aux proportions de DeskLayout.")]
        [SerializeField] Vector2Int resolution = new Vector2Int(1920, 1200);

        RenderTexture _texture;
        RenderTexture _previousTarget;
        int _clearedFrame = -1;
        bool _drawingOnTexture;

        void Awake()
        {
            _texture = new RenderTexture(resolution.x, resolution.y, 0, RenderTextureFormat.ARGB32)
            {
                name = "Écran du jeu",
                // Mipmaps : vu de loin ou de biais, l'écran ne scintille pas.
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            GetComponent<MeshRenderer>().material.mainTexture = _texture;
        }

        void OnDestroy()
        {
            if (_texture) _texture.Release();
            Destroy(_texture);
            Destroy(GetComponent<MeshRenderer>().material);
        }

        /// <summary>Début d'un OnGUI qui dessine en coordonnées de référence. À fermer par EndGUI.</summary>
        public void BeginGUI()
        {
            Event e = Event.current;

            if (TryGetScreenRect(out Rect screenRect))
            {
                // Face à l'écran : dessin direct dans la fenêtre du jeu, par-dessus l'écran 3D.
                _drawingOnTexture = false;
                GUI.matrix = Matrix4x4.TRS(new Vector3(screenRect.x, screenRect.y, 0f), Quaternion.identity,
                    new Vector3(screenRect.width / DeskLayout.ReferenceWidth,
                                screenRect.height / DeskLayout.ReferenceHeight, 1f));
                return;
            }

            // Vue de biais : la position de la souris dans la fenêtre ne correspond à rien sur l'image.
            if (e.isMouse || e.type == EventType.ScrollWheel) e.Use();

            _drawingOnTexture = true;
            if (e.type == EventType.Repaint)
            {
                _previousTarget = RenderTexture.active;
                RenderTexture.active = _texture;
                if (_clearedFrame != Time.frameCount)
                {
                    GL.Clear(true, true, Color.black);
                    _clearedFrame = Time.frameCount;
                }
            }

            // L'IMGUI dessine en pixels de la cible : des coordonnées de référence à celles de la texture.
            GUI.matrix = Matrix4x4.Scale(new Vector3(_texture.width / DeskLayout.ReferenceWidth,
                                                     _texture.height / DeskLayout.ReferenceHeight, 1f));
        }

        public void EndGUI()
        {
            GUI.matrix = Matrix4x4.identity;
            if (_drawingOnTexture && Event.current.type == EventType.Repaint)
                RenderTexture.active = _previousTarget;
        }

        /// <summary>
        /// Si la caméra voit l'écran bien en face, son emplacement dans la fenêtre du jeu (coordonnées IMGUI).
        /// Un plan parallèle à l'image de la caméra se projette sans déformation : un simple rectangle.
        /// </summary>
        bool TryGetScreenRect(out Rect rect)
        {
            rect = default;
            Camera cam = viewCamera ? viewCamera : Camera.main;
            if (!cam) return false;

            // La face visible du quad regarde vers -Z local : la caméra doit regarder vers +Z local.
            if (Vector3.Angle(cam.transform.forward, transform.forward) > FacingToleranceDegrees) return false;

            Vector3 topLeft = cam.WorldToScreenPoint(transform.TransformPoint(new Vector3(-0.5f, 0.5f, 0f)));
            Vector3 bottomRight = cam.WorldToScreenPoint(transform.TransformPoint(new Vector3(0.5f, -0.5f, 0f)));
            if (topLeft.z <= 0f || bottomRight.z <= 0f) return false;

            // L'écran compte y depuis le bas, l'IMGUI depuis le haut.
            rect = Rect.MinMaxRect(topLeft.x, Screen.height - topLeft.y, bottomRight.x, Screen.height - bottomRight.y);
            return rect.width > 0f && rect.height > 0f;
        }
    }
}
