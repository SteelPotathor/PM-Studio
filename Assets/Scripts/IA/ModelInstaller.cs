using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    // Télécharge au premier lancement ce qui est trop lourd pour être livré avec le jeu :
    // le modèle, la voix de l'IA, et l'accélération CUDA pour les joueurs NVIDIA.
    public class ModelInstaller : MonoBehaviour
    {
        const string ModelsFolderName = "Models";
        const string VoicesFolderName = "Voix";
        const string CudaFolderName = "llama-cuda";
        const string PiperFolderName = "piper";
        const string DownloadsFolderName = "Telechargements";
        const string InstalledMarker = "installation-terminee.txt";
        const string PartialSuffix = ".part";
        const long DiskSpaceMarginBytes = 200L * 1024 * 1024;
        static readonly string[] VisualCppRuntimeFiles = { "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };

        // Fichier propre à ce PC (UserSettings n'est pas versionné) : permet de tester un autre modèle
        // dans l'éditeur sans modifier la scène, donc sans risquer de le publier.
        const string LocalTestModelFile = "UserSettings/IA-modele-local.json";

        [Serializable]
        class RemoteFile
        {
            public string url;
            public string sha256;
            public long sizeBytes;
        }

        [Serializable]
        class LocalTestModel
        {
            public string modelFileName;
            public string projectorFileName;
        }

        [Header("Modèle")]
        [SerializeField] string modelFileName = "gemma-4-E2B_q4_0-it.gguf";
        [SerializeField] RemoteFile model = new RemoteFile
        {
            url = "https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/675cff42a74c774d6cb76f76d8eacb49b48c9b93/gemma-4-E2B_q4_0-it.gguf",
            sha256 = "fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634",
            sizeBytes = 3349516256
        };

        [Header("Module multimodal : écoute et vision (optionnel)")]
        [Tooltip("Laisser vide pour un modèle sans module multimodal : le vocal sera alors désactivé.")]
        [SerializeField] string projectorFileName = "gemma-4-E2B-it-mmproj.gguf";
        [SerializeField] RemoteFile projector = new RemoteFile
        {
            url = "https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/675cff42a74c774d6cb76f76d8eacb49b48c9b93/gemma-4-E2B-it-mmproj.gguf",
            sha256 = "021059cce659fe7f9170d5599761d7bbaf644b798dab9503aca30dc43e6beb14",
            sizeBytes = 986833664
        };

        [Header("Voix de l'IA : synthèse vocale Piper (optionnel)")]
        [Tooltip("Changer cette valeur force la réinstallation de Piper chez les joueurs.")]
        [SerializeField] string piperVersion = "piper 2023.11.14-2";
        // Dernière version sous licence MIT ; les suivantes sont sous GPL.
        [SerializeField] RemoteFile piperZip = new RemoteFile
        {
            url = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip",
            sha256 = "f3c58906402b24f3a96d92145f58acba6d86c9b5db896d207f78dc80811efcea",
            sizeBytes = 22477236
        };
        [Tooltip("Voix française à un seul locuteur (CC-BY 4.0, corpus SIWIS). Son fichier de réglages est livré " +
                 "avec le jeu, dans StreamingAssets/piper : voir VoiceConfigPath.")]
        [SerializeField] string voiceFileName = "fr_FR-siwis-medium.onnx";
        [SerializeField] RemoteFile voice = new RemoteFile
        {
            url = "https://huggingface.co/rhasspy/piper-voices/resolve/0e65c26a78e9a841beb05f417d0240aca74d38cb/fr/fr_FR/siwis/medium/fr_FR-siwis-medium.onnx",
            sha256 = "b1d946fd68d0347155fa59bce0a018924abbef3c1561181db45ca463d83963ef",
            sizeBytes = 63221984
        };

        [Header("Accélération CUDA (cartes NVIDIA)")]
        [Tooltip("Changer cette valeur force la réinstallation de CUDA chez les joueurs.")]
        [SerializeField] string cudaVersion = "llama.cpp b12995, CUDA 12.4";
        [SerializeField] RemoteFile cudaLlamaZip = new RemoteFile
        {
            url = "https://github.com/ggml-org/llama.cpp/releases/download/b12995/llama-b12995-bin-win-cuda-12.4-x64.zip",
            sha256 = "fe614eb181434cd82edbfadaf5ccd1916dc739b96162f5fe4989c8a3c5d0dd23",
            sizeBytes = 375588417
        };
        [SerializeField] RemoteFile cudaRuntimeZip = new RemoteFile
        {
            url = "https://github.com/ggml-org/llama.cpp/releases/download/b12995/cudart-llama-bin-win-cuda-12.4-x64.zip",
            sha256 = "8c79a9b226de4b3cacfd1f83d24f962d0773be79f1e7b75c6af4ded7e32ae1d6",
            sizeBytes = 391443627
        };
        [Tooltip("Dossier (relatif à StreamingAssets) d'où copier les DLL Visual C++ dont la build CUDA a besoin.")]
        [SerializeField] string visualCppRuntimeFolder = "llama";

        public bool IsBusy { get; private set; }
        public string Status { get; private set; } = "";
        public string LastError { get; private set; }

        public string ModelName => Path.GetFileNameWithoutExtension(_modelFileName);
        public string ModelPath => Path.Combine(_dataFolder, ModelsFolderName, _modelFileName);
        public string CudaServerExe => Path.Combine(CudaFolder, "llama-server.exe");
        public bool IsModelInstalled => File.Exists(ModelPath);
        public string ProjectorPath => Path.Combine(_dataFolder, ModelsFolderName, _projectorFileName);
        public bool IsProjectorInstalled => HasProjector && File.Exists(ProjectorPath);
        public bool IsCudaInstalled => IsPackageInstalled(CudaFolder, cudaVersion);

        // L'archive de Piper contient un dossier "piper" : l'exécutable est un niveau plus bas.
        public string PiperExe => Path.Combine(PiperFolder, "piper", "piper.exe");
        public string VoicePath => Path.Combine(_dataFolder, VoicesFolderName, voiceFileName);
        // Réglages de la voix livrés avec le jeu plutôt que téléchargés : l'original déclare des diphtongues
        // anglaises (« aɪ »...) que Piper 2023 refuse, ce qui le rend muet. Elles sont retirées de cette copie ;
        // le français ne les produit jamais.
        public string VoiceConfigPath => Path.Combine(_streamingAssetsFolder, PiperFolderName, voiceFileName + ".json");
        public bool IsVoiceInstalled =>
            IsPackageInstalled(PiperFolder, piperVersion) && File.Exists(VoicePath) && File.Exists(VoiceConfigPath);

        bool HasProjector => !string.IsNullOrEmpty(_projectorFileName);
        string CudaFolder => Path.Combine(_dataFolder, CudaFolderName);
        string PiperFolder => Path.Combine(_dataFolder, PiperFolderName);

        static bool IsPackageInstalled(string folder, string version)
        {
            string marker = Path.Combine(folder, InstalledMarker);
            return File.Exists(marker) && File.ReadAllText(marker) == version;
        }

        // Copiés à l'initialisation : l'API Unity n'est pas accessible depuis les tâches en arrière-plan.
        string _dataFolder;
        string _streamingAssetsFolder;

        string _modelFileName;
        string _projectorFileName;
        bool _usesLocalTestModel;

        UnityWebRequest _activeRequest;

        void Awake()
        {
            _dataFolder = Application.persistentDataPath;
            _streamingAssetsFolder = Application.streamingAssetsPath;
            _modelFileName = modelFileName;
            _projectorFileName = projectorFileName;
            ApplyLocalTestModel();
        }

        void ApplyLocalTestModel()
        {
            if (!Application.isEditor || !File.Exists(LocalTestModelFile)) return;

            var testModel = JsonUtility.FromJson<LocalTestModel>(File.ReadAllText(LocalTestModelFile));
            if (string.IsNullOrEmpty(testModel?.modelFileName)) return;

            _modelFileName = testModel.modelFileName;
            _projectorFileName = testModel.projectorFileName ?? "";
            _usesLocalTestModel = true;
            Debug.Log($"[IA] Modèle de test local ({LocalTestModelFile}) : {_modelFileName}");
        }

        // Sans cela, un téléchargement continuerait d'écrire sur le disque après la sortie du Play Mode.
        void OnDestroy()
        {
            _activeRequest?.Abort();
            _activeRequest?.Dispose();
            _activeRequest = null;
        }

        /// <summary>
        /// Installe le modèle s'il manque, son module multimodal s'il en a un, la voix de l'IA, et CUDA si demandé.
        /// Seul le modèle est indispensable : sans module, le chat reste en texte seul ; sans voix, l'IA
        /// reste muette ; sans CUDA, le serveur se rabat sur Vulkan. Consulter les propriétés Is...Installed ensuite.
        /// </summary>
        public IEnumerator EnsureInstalled(bool withCuda)
        {
            IsBusy = true;
            LastError = null;

            // Les liens de téléchargement décrivent le modèle de la scène, pas le modèle de test :
            // celui-ci doit déjà être sur le disque.
            if (_usesLocalTestModel && !IsModelInstalled)
            {
                LastError = $"Modèle de test introuvable : {ModelPath}";
                IsBusy = false;
                yield break;
            }

            if (!IsModelInstalled)
            {
                string error = null;
                yield return Download(model, ModelPath, "Téléchargement du modèle d'IA", result => error = result);
                if (error != null)
                {
                    LastError = error;
                    IsBusy = false;
                    yield break;
                }
            }

            if (HasProjector && !IsProjectorInstalled && !_usesLocalTestModel)
            {
                string error = null;
                yield return Download(projector, ProjectorPath, "Téléchargement du module vocal", result => error = result);
                if (error != null) Debug.LogWarning($"[IA] Module vocal non installé ({error}), chat en texte seul.");
            }

            if (!IsVoiceInstalled)
            {
                string error = null;
                yield return InstallVoice(result => error = result);
                if (error != null) Debug.LogWarning($"[IA] Voix de l'IA non installée ({error}), l'IA restera muette.");
            }

            if (withCuda && !IsCudaInstalled)
            {
                string error = null;
                yield return InstallPackage("l'accélération NVIDIA", new[] { cudaLlamaZip, cudaRuntimeZip },
                    CudaFolder, CudaFolder, cudaVersion, result => error = result);
                if (error != null) Debug.LogWarning($"[IA] Installation de CUDA impossible ({error}), Vulkan sera utilisé.");
            }

            IsBusy = false;
        }

        IEnumerator InstallVoice(Action<string> onFinished)
        {
            if (!File.Exists(VoiceConfigPath))
            {
                onFinished($"réglages de la voix absents du jeu ({VoiceConfigPath})");
                yield break;
            }

            string error = null;
            // Piper est installé sans copie des DLL Visual C++ (exeFolder null), tel qu'il a été testé.
            if (!IsPackageInstalled(PiperFolder, piperVersion))
                yield return InstallPackage("la voix de l'IA", new[] { piperZip },
                    PiperFolder, null, piperVersion, result => error = result);
            if (error == null && !File.Exists(VoicePath))
                yield return Download(voice, VoicePath, "Téléchargement de la voix de l'IA", result => error = result);
            onFinished(error);
        }

        // Télécharge des archives, les décompresse dans un dossier neuf et y ajoute les DLL Visual C++
        // à côté de l'exécutable (dans exeFolder, si non null), pour que le joueur n'ait rien à installer lui-même.
        IEnumerator InstallPackage(string name, RemoteFile[] archives, string destination, string exeFolder,
                                   string version, Action<string> onFinished)
        {
            string downloads = Path.Combine(_dataFolder, DownloadsFolderName);

            // Les archives décompressées pèsent environ deux fois leur taille, en plus des archives elles-mêmes.
            long requiredBytes = 0;
            foreach (RemoteFile archive in archives) requiredBytes += 3 * archive.sizeBytes;
            if (!HasFreeSpace(downloads, requiredBytes))
            {
                onFinished($"espace disque insuffisant, il faut {FormatGigabytes(requiredBytes)} Go de libre");
                yield break;
            }

            var zipPaths = new string[archives.Length];
            for (int i = 0; i < archives.Length; i++)
            {
                zipPaths[i] = Path.Combine(downloads, $"{Path.GetFileName(destination)}-{i + 1}.zip");
                string label = archives.Length > 1
                    ? $"Téléchargement de {name} ({i + 1}/{archives.Length})"
                    : $"Téléchargement de {name}";

                string error = null;
                yield return Download(archives[i], zipPaths[i], label, result => error = result);
                if (error != null)
                {
                    onFinished(error);
                    yield break;
                }
            }

            Status = $"Installation de {name}...";
            string runtimeSource = Path.Combine(_streamingAssetsFolder, visualCppRuntimeFolder);
            string marker = Path.Combine(destination, InstalledMarker);

            var extraction = Task.Run(() =>
            {
                if (Directory.Exists(destination)) Directory.Delete(destination, true);
                Directory.CreateDirectory(destination);
                foreach (string zip in zipPaths) ExtractZip(zip, destination);
                if (exeFolder != null)
                    foreach (string file in VisualCppRuntimeFiles)
                        File.Copy(Path.Combine(runtimeSource, file), Path.Combine(exeFolder, file), true);

                // Écrit en dernier : une installation interrompue sera refaite au prochain lancement.
                File.WriteAllText(marker, version);
                foreach (string zip in zipPaths) File.Delete(zip);
            });
            yield return new WaitUntil(() => extraction.IsCompleted);

            onFinished(extraction.IsFaulted ? extraction.Exception?.GetBaseException().Message : null);
        }

        // Reprend un téléchargement interrompu là où il s'est arrêté, et ne garde le fichier
        // que si son empreinte SHA-256 est la bonne.
        IEnumerator Download(RemoteFile file, string destination, string label, Action<string> onFinished)
        {
            string partialPath = destination + PartialSuffix;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            long alreadyDownloaded = File.Exists(partialPath) ? new FileInfo(partialPath).Length : 0;
            if (alreadyDownloaded > file.sizeBytes)
            {
                File.Delete(partialPath);
                alreadyDownloaded = 0;
            }

            if (!HasFreeSpace(destination, file.sizeBytes - alreadyDownloaded))
            {
                onFinished($"Espace disque insuffisant : il faut {FormatGigabytes(file.sizeBytes - alreadyDownloaded)} Go de libre.");
                yield break;
            }

            if (alreadyDownloaded < file.sizeBytes)
            {
                _activeRequest = new UnityWebRequest(file.url, UnityWebRequest.kHttpVerbGET)
                {
                    downloadHandler = new DownloadHandlerFile(partialPath, alreadyDownloaded > 0)
                };
                if (alreadyDownloaded > 0) _activeRequest.SetRequestHeader("Range", $"bytes={alreadyDownloaded}-");

                var operation = _activeRequest.SendWebRequest();
                while (!operation.isDone)
                {
                    long received = alreadyDownloaded + (long)_activeRequest.downloadedBytes;
                    Status = $"{label} : {FormatGigabytes(received)} / {FormatGigabytes(file.sizeBytes)} Go " +
                             $"({received * 100 / file.sizeBytes} %)";
                    yield return null;
                }

                bool succeeded = _activeRequest.result == UnityWebRequest.Result.Success;
                string requestError = _activeRequest.error;
                _activeRequest.Dispose();
                _activeRequest = null;

                if (!succeeded)
                {
                    onFinished($"Téléchargement interrompu ({requestError}). Il reprendra où il s'est arrêté.");
                    yield break;
                }
            }

            Status = $"{label} : vérification du fichier...";
            var hashing = Task.Run(() => ComputeSha256(partialPath));
            yield return new WaitUntil(() => hashing.IsCompleted);

            if (hashing.IsFaulted || !string.Equals(hashing.Result, file.sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(partialPath);
                onFinished("Le fichier téléchargé est corrompu, il sera retéléchargé.");
                yield break;
            }

            if (File.Exists(destination)) File.Delete(destination);
            File.Move(partialPath, destination);
            onFinished(null);
        }

        static void ExtractZip(string zipPath, string destination)
        {
            string root = Path.GetFullPath(destination + Path.DirectorySeparatorChar);
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;

                    string target = Path.GetFullPath(Path.Combine(destination, entry.FullName));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Chemin invalide dans l'archive : " + entry.FullName);

                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                }
            }
        }

        static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        static bool HasFreeSpace(string path, long requiredBytes)
        {
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path)));
            return drive.AvailableFreeSpace >= requiredBytes + DiskSpaceMarginBytes;
        }

        static string FormatGigabytes(long bytes) => (bytes / 1e9).ToString("0.00");
    }
}
