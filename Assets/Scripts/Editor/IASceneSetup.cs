using System.IO;
using PMStudio.IA;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class IASceneSetup
{
    const string MainScenePath = "Assets/Scenes/Main.unity";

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

        // Les références sont des champs privés sérialisés : on les renseigne comme le ferait l'Inspector.
        SetReference(server, "installer", installer);
        SetReference(client, "server", server);
        SetReference(window, "server", server);
        SetReference(window, "client", client);
        SetReference(window, "installer", installer);
        SetReference(window, "recorder", recorder);
        SetReference(window, "voice", voice);
        SetReference(voice, "installer", installer);

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeObject = go;
    }

    static T GetOrAddComponent<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T component) ? component : Undo.AddComponent<T>(go);

    // Point d'entrée pour Unity en ligne de commande (-batchmode -executeMethod IASceneSetup.CreateMainScene).
    public static void CreateMainScene()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MainScenePath));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Install();
        EditorSceneManager.SaveScene(scene, MainScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
    }

    static void SetReference(Object component, string fieldName, Object target)
    {
        var serialized = new SerializedObject(component);
        serialized.FindProperty(fieldName).objectReferenceValue = target;
        serialized.ApplyModifiedProperties();
    }
}
