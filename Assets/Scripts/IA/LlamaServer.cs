using System;
using System.Collections;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using Debug = UnityEngine.Debug;

namespace PMStudio.IA
{
    public class LlamaServer : MonoBehaviour
    {
        const string CudaBackend = "CUDA";
        const string VulkanBackend = "Vulkan";
        const string MetalBackend = "Metal";
        const float LoadTimeoutSeconds = 120f;
        const float HealthPollIntervalSeconds = 0.5f;
        const int HealthRequestTimeoutSeconds = 2;
        const int WarmupRequestTimeoutSeconds = 60;
        const int ProcessExitTimeoutMilliseconds = 5000;

        [Tooltip("Télécharge le modèle et la build CUDA au premier lancement.")]
        [SerializeField] ModelInstaller installer;

        [Header("Backends")]
        [Tooltip("Windows : build Vulkan livrée avec le jeu (relative à StreamingAssets), utilisée sur toutes les cartes. " +
                 "Sous Mac, le serveur est téléchargé au premier lancement (voir ModelInstaller).")]
        [FormerlySerializedAs("serverExe")]
        [SerializeField] string vulkanServerExe = "llama/llama-server.exe";
        [Tooltip("Décocher pour forcer Vulkan, par exemple pour comparer les vitesses sur une carte NVIDIA.")]
        [SerializeField] bool allowCuda = true;

        [Header("Réglages")]
        [SerializeField] int port = 8089;
        [Tooltip("Taille du contexte en tokens (mémoire de la conversation).")]
        [SerializeField] int contextSize = 4096;
        [Tooltip("Nombre de couches envoyées au GPU (99 = tout). 0 = CPU uniquement.")]
        [SerializeField] int gpuLayers = 99;
        [Tooltip("Laisse le modèle écrire un raisonnement caché avant de répondre. Mesuré sur Gemma 4 E2B : " +
                 "environ 80 % des tokens générés, soit ~2 s d'attente sans rien afficher. Désactivé par défaut.")]
        [SerializeField] bool allowReasoning;

        [Header("Chauffe")]
        [Tooltip("Envoyés en arrière-plan après le chargement pour que les premières réponses du joueur soient rapides. Les réponses sont ignorées.")]
        [SerializeField] string[] warmupPrompts =
        {
            "Bonjour, présente-toi en une phrase.",
            "Quelle est la capitale du Japon ?",
            "Donne-moi une idée de nom pour une épée magique.",
            "Écris un court haïku sur la pluie.",
            "Explique ce qu'est un PNJ dans un jeu vidéo.",
            "Résume l'histoire du Petit Chaperon rouge en deux phrases."
        };
        [SerializeField] int warmupMaxTokens = 32;

        public bool IsReady { get; private set; }
        public bool HasFailed { get; private set; }
        public string Status { get; private set; } = "Arrêté";
        public string Backend { get; private set; }
        public bool SupportsAudio { get; private set; }
        public string ChatCompletionsUrl => BaseUrl + "/v1/chat/completions";

        /// <summary>Ce qu'il faut afficher au joueur : la progression d'un téléchargement, sinon l'état du serveur.</summary>
        public string DisplayStatus => installer && installer.IsBusy ? installer.Status : Status;

        string BaseUrl => $"http://127.0.0.1:{port}";

        Process _process;
        Coroutine _boot;

        void Start() => StartBoot();

        void StartBoot() => _boot = StartCoroutine(BootThenForget());

        IEnumerator BootThenForget()
        {
            yield return Boot();
            _boot = null;
        }

        /// <summary>
        /// Change de modèle (écran d'accueil) : arrête le serveur ou le téléchargement en cours, puis relance tout
        /// avec le nouveau modèle, téléchargé s'il manque. Un téléchargement abandonné reprendra où il s'est arrêté.
        /// </summary>
        public void SwitchModel(int index)
        {
            if (installer == null || (index == installer.SelectedIndex && !HasFailed)) return;

            if (_boot != null) StopCoroutine(_boot);
            _boot = null;
            installer.Cancel();
            StopServer();
            installer.Select(index);
            StartBoot();
        }

        // Le processus garde la VRAM tant qu'il tourne : il doit mourir avec le jeu et à la sortie du Play Mode.
        void OnApplicationQuit() => StopServer();
        void OnDestroy() => StopServer();

        /// <summary>Relance l'installation et le démarrage après un échec (connexion coupée, par exemple).</summary>
        public bool TryRetry()
        {
            if (!HasFailed) return false;
            StartBoot();
            return true;
        }

        IEnumerator Boot()
        {
            HasFailed = false;
            Backend = null;
            SupportsAudio = false;
            bool useCuda = !Platform.IsMac && allowCuda && IsNvidiaDriverInstalled();

            if (installer == null)
            {
                Fail("ModelInstaller manquant : utilisez le menu PM Studio > Installer le chat IA dans la scène.");
                yield break;
            }

            StopOrphanServers();

            Status = "Vérification des fichiers de l'IA...";
            yield return installer.EnsureInstalled(useCuda);
            if (!installer.IsModelInstalled)
            {
                Fail(installer.LastError);
                yield break;
            }

            string error = null;

            if (Platform.IsMac)
            {
                // Sous Mac, une seule build : Metal sur puce Apple (le processeur sur les anciens Mac Intel).
                yield return TryStartBackend(MetalBackend, installer.MacServerExe, "", result => error = result);
                if (error != null)
                {
                    Fail(error);
                    yield break;
                }
            }
            else if (useCuda && installer.IsCudaInstalled)
            {
                // --device CUDA0 fait quitter le serveur quand CUDA est inutilisable (carte trop ancienne,
                // pilote trop vieux) au lieu de le laisser basculer en silence sur le processeur.
                yield return TryStartBackend(CudaBackend, installer.CudaServerExe, "--device CUDA0", result => error = result);
                if (error != null) Debug.LogWarning($"[IA] CUDA indisponible ({error}), passage à Vulkan.");
            }

            if (Backend == null && !Platform.IsMac)
            {
                string vulkanExe = Path.Combine(Application.streamingAssetsPath, vulkanServerExe);
                yield return TryStartBackend(VulkanBackend, vulkanExe, "", result => error = result);
                if (error != null)
                {
                    Fail(error);
                    yield break;
                }
            }

            yield return ReadCapabilities();
            yield return WarmUp();

            IsReady = true;
            Status = $"Prêt : {installer.ModelName} ({Backend}{(SupportsAudio ? ", vocal" : "")})";
            Debug.Log($"[IA] {installer.ModelName} chargé et chauffé sur {Backend}, prêt à discuter. Audio : {SupportsAudio}.");
        }

        // Le serveur annonce ce que le modèle chargé sait traiter : le vocal s'active seul
        // avec un modèle qui écoute, et disparaît avec un modèle texte seul.
        IEnumerator ReadCapabilities()
        {
            using (var request = UnityWebRequest.Get(BaseUrl + "/props"))
            {
                request.timeout = HealthRequestTimeoutSeconds;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[IA] Capacités du modèle illisibles ({request.error}), vocal désactivé.");
                    yield break;
                }

                var props = JsonUtility.FromJson<ServerProps>(request.downloadHandler.text);
                SupportsAudio = props?.modalities != null && props.modalities.audio;
            }
        }

        // Un serveur laissé par un plantage d'Unity garde la mémoire graphique et le port :
        // le nouveau serveur ne pourrait pas démarrer, et /health répondrait à sa place.
        // Seuls les serveurs lancés depuis les dossiers du jeu sont arrêtés.
        void StopOrphanServers()
        {
            if (_process != null) return;

            string streamingAssets = Path.GetFullPath(Application.streamingAssetsPath);
            string dataFolder = Path.GetFullPath(Application.persistentDataPath);

            foreach (Process process in Process.GetProcessesByName("llama-server"))
            {
                using (process)
                {
                    try
                    {
                        string path = process.MainModule?.FileName;
                        if (path == null) continue;

                        bool isOurs = path.StartsWith(streamingAssets, StringComparison.OrdinalIgnoreCase)
                                   || path.StartsWith(dataFolder, StringComparison.OrdinalIgnoreCase);
                        if (!isOurs) continue;

                        process.Kill();
                        process.WaitForExit(ProcessExitTimeoutMilliseconds);
                        Debug.LogWarning($"[IA] Ancien llama-server arrêté (PID {process.Id}), sans doute laissé par un plantage.");
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is Win32Exception || e is NotSupportedException)
                    {
                        // Processus déjà terminé ou inaccessible : il n'est pas à nous.
                    }
                }
            }
        }

        // nvcuda.dll est installé par le pilote NVIDIA et la build CUDA ne fonctionne pas sans lui :
        // le tester évite un lancement inutile sur les cartes AMD et Intel.
        static bool IsNvidiaDriverInstalled() =>
            File.Exists(Path.Combine(Environment.SystemDirectory, "nvcuda.dll"));

        /// <param name="onFinished">Reçoit null si le modèle est chargé, sinon la raison de l'échec.</param>
        IEnumerator TryStartBackend(string backend, string exe, string extraArgs, Action<string> onFinished)
        {
            string error = LaunchProcess(backend, exe, extraArgs);
            if (error == null)
                yield return WaitForModelLoaded(result => error = result);

            if (error == null)
                Backend = backend;
            else
                StopServer();

            onFinished(error);
        }

        string LaunchProcess(string backend, string exe, string extraArgs)
        {
            string model = installer.ModelPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return $"llama-server ({backend}) introuvable : {exe}";

            string logFile = Path.Combine(Application.persistentDataPath, $"llama-server-{backend.ToLowerInvariant()}.log");

            // Le module multimodal (--mmproj) apporte l'écoute et la vision ; sans lui, le modèle ne lit que du texte.
            // Sans --reasoning, le serveur garde le comportement par défaut du modèle.
            string projectorArg = installer.IsProjectorInstalled ? $"--mmproj \"{installer.ProjectorPath}\"" : "";
            string reasoningArg = allowReasoning ? "" : "--reasoning off";
            string args =
                $"-m \"{model}\" {projectorArg} --host 127.0.0.1 --port {port} " +
                $"-c {contextSize} -ngl {gpuLayers} {reasoningArg} {extraArgs} --no-webui " +
                $"--log-file \"{logFile}\"";

            _process = Process.Start(new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe)
            });

            Status = $"Chargement de {installer.ModelName} ({backend})...";
            Debug.Log($"[IA] llama-server {backend} lancé avec {installer.ModelName} (PID {_process.Id}). Log : {logFile}");
            return null;
        }

        /// <param name="onFinished">Reçoit null si le modèle est chargé, sinon la raison de l'échec.</param>
        IEnumerator WaitForModelLoaded(Action<string> onFinished)
        {
            float deadline = Time.realtimeSinceStartup + LoadTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_process.HasExited)
                {
                    onFinished("le serveur s'est arrêté, voir le log");
                    yield break;
                }

                // /health répond 503 pendant le chargement, 200 quand le modèle est prêt.
                using (var request = UnityWebRequest.Get(BaseUrl + "/health"))
                {
                    request.timeout = HealthRequestTimeoutSeconds;
                    yield return request.SendWebRequest();
                    if (request.responseCode == 200)
                    {
                        onFinished(null);
                        yield break;
                    }
                }

                yield return new WaitForSecondsRealtime(HealthPollIntervalSeconds);
            }

            onFinished("délai dépassé au chargement du modèle");
        }

        // Les premières générations paient des coûts uniques côté GPU (compilation des shaders, allocations).
        // Une chauffe ratée ne bloque pas le chat : elle rend seulement les premières réponses plus lentes.
        IEnumerator WarmUp()
        {
            for (int i = 0; i < warmupPrompts.Length; i++)
            {
                Status = $"Chauffe de {installer.ModelName} ({i + 1}/{warmupPrompts.Length})...";

                var body = new ChatRequest
                {
                    Messages = new[] { ChatMessage.FromText("user", warmupPrompts[i]) },
                    Stream = false,
                    MaxTokens = warmupMaxTokens
                };

                using (var request = ChatApi.CreatePost(ChatCompletionsUrl, body, new DownloadHandlerBuffer()))
                {
                    request.timeout = WarmupRequestTimeoutSeconds;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"[IA] Chauffe interrompue : {request.error}");
                        yield break;
                    }
                }
            }
        }

        void Fail(string message)
        {
            HasFailed = true;
            Status = message;
            Debug.LogError("[IA] " + message);
        }

        void StopServer()
        {
            IsReady = false;
            if (_process == null) return;

            try
            {
                // Attendre la fin libère le port avant un éventuel relancement avec l'autre backend.
                if (!_process.HasExited)
                {
                    _process.Kill();
                    _process.WaitForExit(ProcessExitTimeoutMilliseconds);
                }
            }
            catch (Exception e) when (e is InvalidOperationException || e is Win32Exception)
            {
                // Le processus s'est terminé entre la vérification et Kill.
            }

            _process.Dispose();
            _process = null;
        }
    }
}
