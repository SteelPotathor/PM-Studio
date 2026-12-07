using PMStudio.IA;
using PMStudio.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class IASceneSetup
{
    // La scène du jeu : le décor 3D, où l'interface s'affiche sur l'écran de l'ordinateur.
    const string GameScenePath = "Assets/Scenes/Decor.unity";
    const string ProfilesPath = "Assets/Data/profils_clients.json";
    const string UiFolder = UiTextureImport.Folder;
    const string NotesLogoFileName = "LogoOrange.png";

    // L'écran du jeu est un quad posé sur la dalle du moniteur (ordi.fbx), dans le repère du modèle :
    // ainsi il suit le moniteur si on le déplace. La dalle mesure 3,70 × 2,30 m dans la scène ;
    // le quad garde les proportions 16:10 de DeskLayout et dépasse de 2 mm pour ne pas scintiller.
    const string MonitorName = "ordi";
    const string ScreenName = "Ecran du jeu";
    const string ScreenMaterialPath = "Assets/Materials/ecran_jeu.mat";
    static readonly Vector3 ScreenLocalPosition = new Vector3(0f, -0.00452f, 0.0185f);
    static readonly Vector3 ScreenLocalEuler = new Vector3(270f, 180f, 0f);
    static readonly Vector3 ScreenLocalScale = new Vector3(0.0368f, 0.023f, 0.01f);

    // Peut être relancé sur une scène existante : ajoute seulement les composants manquants et refait les liens.
    [MenuItem("PM Studio/Installer le chat IA dans la scène")]
    public static void Install()
    {
        var existing = Object.FindFirstObjectByType<LlamaServer>();
        GameObject go = existing ? existing.gameObject : new GameObject("IA");
        if (!existing) Undo.RegisterCreatedObjectUndo(go, "Installer le chat IA");

        var installer = GetOrAddComponent<ModelInstaller>(go);
        var server = GetOrAddComponent<LlamaServer>(go);
        var client = GetOrAddComponent<ChatClient>(go);
        var window = GetOrAddComponent<ChatWindow>(go);
        var recorder = GetOrAddComponent<VoiceRecorder>(go);
        var voice = GetOrAddComponent<VoiceSynthesizer>(go);
        var profiles = GetOrAddComponent<CustomerProfiles>(go);
        var coach = GetOrAddComponent<OperatorCoach>(go);
        var glossary = GetOrAddComponent<Glossary>(go);
        var desk = GetOrAddComponent<DeskScreen>(go);
        var call = GetOrAddComponent<CallPanel>(go);

        // Les références sont des champs privés sérialisés : on les renseigne comme le ferait l'Inspector.
        SetReference(server, "installer", installer);
        SetReference(client, "server", server);
        SetReference(window, "server", server);
        SetReference(window, "client", client);
        SetReference(window, "installer", installer);
        SetReference(window, "recorder", recorder);
        SetReference(window, "voice", voice);
        SetReference(voice, "installer", installer);
        SetReference(window, "profiles", profiles);
        SetReference(profiles, "client", client);
        SetReference(coach, "server", server);
        SetReference(window, "coach", coach);
        SetReference(client, "glossary", glossary);
        SetReference(window, "glossary", glossary);
        SetReference(voice, "glossary", glossary);
        SetReference(coach, "glossary", glossary);

        // L'écran du conseiller et ses images.
        SetReference(call, "chat", window);
        SetReference(call, "profiles", profiles);
        SetReference(call, "panelTexture", LoadUiTexture("Appel.png"));
        SetReference(call, "callerIcon", LoadUiTexture("IconeCall.png"));
        SetReference(call, "pickUpTexture", LoadUiTexture("Decroche.png"));
        SetReference(call, "hangUpTexture", LoadUiTexture("Raccroche.png"));
        SetReference(window, "panelTexture", LoadUiTexture("ChatboxIA.png"));
        SetReference(window, "buttonTexture", LoadUiTexture("Bouton.png"));
        SetReference(desk, "wallpaper", LoadUiTexture("FondEcran.jpg"));
        SetReference(desk, "notesTexture", LoadUiTexture("Notes.png"));
        // Optionnel : à déposer dans Assets/Art/UI (fichier officiel de la marque, fond transparent).
        SetReference(desk, "notesLogo", AssetDatabase.LoadAssetAtPath<Texture2D>(UiFolder + NotesLogoFileName));
        SetReference(profiles, "profilesFile", AssetDatabase.LoadAssetAtPath<TextAsset>(ProfilesPath));

        // Sans moniteur dans la scène, l'interface occupe toute la fenêtre du jeu.
        MonitorDisplay display = InstallMonitorDisplay();
        SetReference(window, "display", display);
        SetReference(call, "display", display);
        SetReference(desk, "display", display);

        Camera camera = Camera.main;
        if (display && camera)
        {
            SetReference(display, "viewCamera", camera);
            SetReference(GetOrAddComponent<DeskCamera>(camera.gameObject), "screen", display);
        }

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeObject = go;
    }

    static MonitorDisplay InstallMonitorDisplay()
    {
        var existing = Object.FindFirstObjectByType<MonitorDisplay>();
        if (existing) return existing;

        GameObject monitor = GameObject.Find(MonitorName);
        if (!monitor) return null;

        var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Undo.RegisterCreatedObjectUndo(screen, "Installer l'écran du jeu");
        screen.name = ScreenName;
        // Pas de collision : la souris est projetée sur le plan de l'écran par le calcul.
        Object.DestroyImmediate(screen.GetComponent<Collider>());
        screen.transform.SetParent(monitor.transform, false);
        screen.transform.localPosition = ScreenLocalPosition;
        screen.transform.localEulerAngles = ScreenLocalEuler;
        screen.transform.localScale = ScreenLocalScale;

        var renderer = screen.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = GetOrCreateScreenMaterial();
        // Un écran émet sa propre lumière : ni ombre portée ni ombre reçue.
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return Undo.AddComponent<MonitorDisplay>(screen);
    }

    static Material GetOrCreateScreenMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(ScreenMaterialPath);
        if (material) return material;

        // Unlit : l'image garde ses couleurs quel que soit l'éclairage de la pièce.
        material = new Material(Shader.Find("Unlit/Texture")) { name = "ecran_jeu" };
        AssetDatabase.CreateAsset(material, ScreenMaterialPath);
        return material;
    }

    static Texture2D LoadUiTexture(string fileName)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(UiFolder + fileName);
        if (!texture) Debug.LogWarning($"Image d'interface introuvable : {UiFolder}{fileName}");
        return texture;
    }

    static T GetOrAddComponent<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T component) ? component : Undo.AddComponent<T>(go);

    // Point d'entrée pour Unity en ligne de commande (-batchmode -executeMethod IASceneSetup.InstallInGameScene).
    public static void InstallInGameScene()
    {
        var scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        Install();
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScenePath, true) };
    }

    static void SetReference(Object component, string fieldName, Object target)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).objectReferenceValue = target;
        serialized.ApplyModifiedProperties();
    }
}
