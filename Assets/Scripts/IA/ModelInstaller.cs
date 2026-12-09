using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace PMStudio.IA
{
    // Télécharge au premier lancement ce qui est trop lourd pour être livré avec le jeu : le modèle choisi
    // (léger ou précis), la voix de l'IA et l'accélération CUDA sous Windows, le serveur d'IA sous Mac.
    public class ModelInstaller : MonoBehaviour
    {
        const string ModelsFolderName = "Models";
        const string VoicesFolderName = "Voix";
        const string CudaFolderName = "llama-cuda";
        const string PiperFolderName = "piper";
        const string MacServerFolderName = "llama-macos";
        const string MacServerExeName = "llama-server";
        const string DownloadsFolderName = "Telechargements";
        const string InstalledMarker = "installation-terminee.txt";
        const string PartialSuffix = ".part";
        const string TarGzExtension = ".tar.gz";
        const string ZipExtension = ".zip";
        const string TarPath = "/usr/bin/tar";
        // Le modèle choisi par le joueur, gardé d'un lancement à l'autre (son identifiant : « 2B », « 4B »).
        const string SelectedModelKey = "PMStudio.ModeleIA";
        const long DiskSpaceMarginBytes = 200L * 1024 * 1024;
        static readonly string[] VisualCppRuntimeFiles = { "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };

        [Serializable]
        public class RemoteFile
        {
            public string url;
            public string sha256;
            public long sizeBytes;
        }

        /// <summary>Un modèle d'IA proposé au joueur sur l'écran d'accueil.</summary>
        [Serializable]
        public class ModelOption
        {
            [Tooltip("Identifiant gardé dans les préférences du joueur.")]
            public string id;
            public string label;
            public string description;
            [Tooltip("Mémoire vive conseillée, en Go. Le jeu propose d'office le plus gros modèle que la machine accepte.")]
            public int recommendedMemoryGb;
            [Tooltip("Mémoire vidéo conseillée sous Windows, en Go (sur Mac, la mémoire est partagée : seule la mémoire vive compte).")]
            public int recommendedVideoMemoryGb;
            public string fileName;
            public RemoteFile file;
            [Tooltip("Module multimodal (écoute). Vide : chat en texte seul.")]
            public string projectorFileName;
            public RemoteFile projector;
        }

        [Header("Modèles proposés, du plus léger au plus précis")]
        [SerializeField] ModelOption[] models =
        {
            new ModelOption
            {
                id = "2B",
                label = "Léger · 2 milliards",
                description = "PC portables, 8 Go de mémoire",
                recommendedMemoryGb = 0,
                fileName = "gemma-4-E2B_q4_0-it.gguf",
                file = new RemoteFile
                {
                    url = "https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/675cff42a74c774d6cb76f76d8eacb49b48c9b93/gemma-4-E2B_q4_0-it.gguf",
                    sha256 = "fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634",
                    sizeBytes = 3349516256
                },
                projectorFileName = "gemma-4-E2B-it-mmproj.gguf",
                projector = new RemoteFile
                {
                    url = "https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/675cff42a74c774d6cb76f76d8eacb49b48c9b93/gemma-4-E2B-it-mmproj.gguf",
                    sha256 = "021059cce659fe7f9170d5599761d7bbaf644b798dab9503aca30dc43e6beb14",
                    sizeBytes = 986833664
                }
            },
            new ModelOption
            {
                id = "4B",
                label = "Précis · 4 milliards",
                description = "16 Go + carte graphique 8 Go, ou Mac 16 Go",
                recommendedMemoryGb = 16,
                // Mesuré sur RTX 3070 : 7,2 à 7,5 Go de mémoire graphique occupés.
                recommendedVideoMemoryGb = 8,
                fileName = "gemma-4-E4B_q4_0-it.gguf",
                file = new RemoteFile
                {
                    url = "https://huggingface.co/google/gemma-4-E4B-it-qat-q4_0-gguf/resolve/4b4a2c1d584be7264f87aac328a1bc739ce81b6c/gemma-4-E4B_q4_0-it.gguf",
                    sha256 = "676c35070db6dbe52f93e9c864ee0fba4eddea94b9c875d9cb10daff453fbaee",
                    sizeBytes = 5154941280
                },
                projectorFileName = "gemma-4-E4B-it-mmproj.gguf",
                projector = new RemoteFile
                {
                    url = "https://huggingface.co/google/gemma-4-E4B-it-qat-q4_0-gguf/resolve/4b4a2c1d584be7264f87aac328a1bc739ce81b6c/gemma-4-E4B-it-mmproj.gguf",
                    sha256 = "7498a37cb619e55f2fcf87eb931f56e99389ed6d432e4c5c66110694c0d65578",
                    sizeBytes = 991552256
                }
            }
        };

        [Header("Voix de l'IA : synthèse vocale Piper, Windows (optionnel)")]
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

        [Header("Accélération CUDA, Windows (cartes NVIDIA)")]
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

        [Header("Serveur d'IA pour Mac (Metal sur puce Apple)")]
        [Tooltip("Changer cette valeur force la réinstallation du serveur chez les joueurs Mac.")]
        [SerializeField] string macServerVersion = "llama.cpp b12995";
        [SerializeField] RemoteFile macServerAppleSilicon = new RemoteFile
        {
            url = "https://github.com/ggml-org/llama.cpp/releases/download/b12995/llama-b12995-bin-macos-arm64.tar.gz",
            sha256 = "9edcc9f9ef6affd0f7d39f7999e4bc96c4cfc88e15a21c981a448788d697ea29",
            sizeBytes = 17067375
        };
        [SerializeField] RemoteFile macServerIntel = new RemoteFile
        {
            url = "https://github.com/ggml-org/llama.cpp/releases/download/b12995/llama-b12995-bin-macos-x64.tar.gz",
            sha256 = "ce87bebcaf0cf66c1eda676aed0daa0b7acb4117accbf8e38c0cb4b32f507b09",
            sizeBytes = 12780561
        };

        public bool IsBusy { get; private set; }
        public string Status { get; private set; } = "";
        public string LastError { get; private set; }

        // --- Le modèle choisi ----------------------------------------------------------------------

        public ModelOption[] Models => models;
        public int SelectedIndex { get; private set; }
        ModelOption Selected => models[SelectedIndex];

        public string ModelName => Path.GetFileNameWithoutExtension(Selected.fileName);
        public string ModelPath => ModelFile(Selected.fileName);
        public bool IsModelInstalled => File.Exists(ModelPath);
        public string ProjectorPath => ModelFile(Selected.projectorFileName);
        public bool IsProjectorInstalled => HasProjector && File.Exists(ProjectorPath);

        /// <summary>Le plus gros modèle dont la machine a la mémoire conseillée (la liste va du plus léger au plus précis).</summary>
        public int RecommendedIndex()
        {
            int memoryGb = Mathf.RoundToInt(SystemInfo.systemMemorySize / 1024f);
            int videoMemoryGb = Mathf.RoundToInt(SystemInfo.graphicsMemorySize / 1024f);
            int best = 0;
            for (int i = 0; i < models.Length; i++)
            {
                bool enoughVideoMemory = Platform.IsMac || videoMemoryGb >= models[i].recommendedVideoMemoryGb;
                if (memoryGb >= models[i].recommendedMemoryGb && enoughVideoMemory) best = i;
            }
            return best;
        }

        /// <summary>Choisit le modèle à utiliser au prochain démarrage du serveur, et s'en souvient.</summary>
        public void Select(int index)
        {
            SelectedIndex = Mathf.Clamp(index, 0, models.Length - 1);
            PlayerPrefs.SetString(SelectedModelKey, Selected.id);
            PlayerPrefs.Save();
        }

        public bool IsInstalled(int index) => File.Exists(ModelFile(models[index].fileName));

        /// <summary>Ce qu'il reste à télécharger pour ce modèle, en Go.</summary>
        public float DownloadGigabytes(int index)
        {
            ModelOption option = models[index];
            long bytes = 0;
            if (!File.Exists(ModelFile(option.fileName))) bytes += option.file.sizeBytes;
            if (!string.IsNullOrEmpty(option.projectorFileName) && !File.Exists(ModelFile(option.projectorFileName)))
                bytes += option.projector.sizeBytes;
            return bytes / 1e9f;
        }

        // --- Les autres paquets ---------------------------------------------------------------------

        public string CudaServerExe => Path.Combine(CudaFolder, "llama-server.exe");
        public bool IsCudaInstalled => IsPackageInstalled(CudaFolder, cudaVersion);

        /// <summary>Le serveur d'IA pour Mac, une fois décompressé (son dossier change avec la version), ou null.</summary>
        public string MacServerExe =>
            Directory.Exists(MacServerFolder)
                ? Directory.GetFiles(MacServerFolder, MacServerExeName, SearchOption.AllDirectories).FirstOrDefault()
                : null;
        public bool IsMacServerInstalled => IsPackageInstalled(MacServerFolder, macServerVersion) && MacServerExe != null;

        // L'archive de Piper contient un dossier "piper" : l'exécutable est un niveau plus bas.
        public string PiperExe => Path.Combine(PiperFolder, "piper", "piper.exe");
        public string VoicePath => Path.Combine(_dataFolder, VoicesFolderName, voiceFileName);
        // Réglages de la voix livrés avec le jeu plutôt que téléchargés : l'original déclare des diphtongues
        // anglaises (« aɪ »...) que Piper 2023 refuse, ce qui le rend muet. Elles sont retirées de cette copie ;
        // le français ne les produit jamais.
        public string VoiceConfigPath => Path.Combine(_streamingAssetsFolder, PiperFolderName, voiceFileName + ".json");
        public bool IsVoiceInstalled =>
            IsPackageInstalled(PiperFolder, piperVersion) && File.Exists(VoicePath) && File.Exists(VoiceConfigPath);

        bool HasProjector => !string.IsNullOrEmpty(Selected.projectorFileName);
        string CudaFolder => Path.Combine(_dataFolder, CudaFolderName);
        string PiperFolder => Path.Combine(_dataFolder, PiperFolderName);
        string MacServerFolder => Path.Combine(_dataFolder, MacServerFolderName);
        string ModelFile(string fileName) => Path.Combine(_dataFolder, ModelsFolderName, fileName ?? "");

        static bool IsPackageInstalled(string folder, string version)
        {
            string marker = Path.Combine(folder, InstalledMarker);
            return File.Exists(marker) && File.ReadAllText(marker) == version;
        }

        // Copiés à l'initialisation : l'API Unity n'est pas accessible depuis les tâches en arrière-plan.
        string _dataFolder;
        string _streamingAssetsFolder;

        UnityWebRequest _activeRequest;

        void Awake()
        {
            _dataFolder = Application.persistentDataPath;
            _streamingAssetsFolder = Application.streamingAssetsPath;

            // Le choix du joueur s'il en a fait un, sinon le modèle conseillé pour cette machine.
            string saved = PlayerPrefs.GetString(SelectedModelKey, "");
            int savedIndex = Array.FindIndex(models, m => m.id == saved);
            SelectedIndex = savedIndex >= 0 ? savedIndex : RecommendedIndex();
        }

        // Sans cela, un téléchargement continuerait d'écrire sur le disque après la sortie du Play Mode.
        void OnDestroy() => Cancel();

        /// <summary>
        /// Abandonne le téléchargement en cours (il reprendra où il s'est arrêté). À appeler après avoir arrêté
        /// la coroutine qui l'attendait, par exemple quand le joueur change de modèle.
        /// </summary>
        public void Cancel()
        {
            _activeRequest?.Abort();
            _activeRequest?.Dispose();
            _activeRequest = null;
            IsBusy = false;
            Status = "";
        }

        /// <summary>
        /// Installe le modèle choisi s'il manque, son module multimodal, puis ce qui dépend du système :
        /// sous Mac, le serveur d'IA (indispensable) ; sous Windows, la voix de l'IA et CUDA si demandé.
        /// Sans module, le chat reste en texte seul ; sans voix, l'IA reste muette ; sans CUDA, le serveur
        /// se rabat sur Vulkan. Consulter LastError et les propriétés Is...Installed ensuite.
        /// </summary>
        public IEnumerator EnsureInstalled(bool withCuda)
        {
            IsBusy = true;
            LastError = null;

            if (!IsModelInstalled)
            {
                string error = null;
                yield return Download(Selected.file, ModelPath, $"Téléchargement du modèle « {Selected.label} »",
                                      result => error = result);
                if (error != null)
                {
                    LastError = error;
                    IsBusy = false;
                    yield break;
                }
            }

            if (HasProjector && !IsProjectorInstalled)
            {
                string error = null;
                yield return Download(Selected.projector, ProjectorPath, "Téléchargement du module vocal", result => error = result);
                if (error != null) Debug.LogWarning($"[IA] Module vocal non installé ({error}), chat en texte seul.");
            }

            if (Platform.IsMac)
            {
                // Sous Mac, le serveur n'est pas livré avec le jeu : sans lui, pas d'IA.
                if (!IsMacServerInstalled)
                {
                    string error = null;
                    RemoteFile archive = Platform.IsAppleSilicon ? macServerAppleSilicon : macServerIntel;
                    yield return InstallPackage("le serveur d'IA", new[] { archive }, MacServerFolder, null,
                                                macServerVersion, result => error = result);
                    if (error != null)
                    {
                        LastError = $"Installation du serveur d'IA impossible : {error}";
                        IsBusy = false;
                        yield break;
                    }
                }
            }
            else
            {
                // La voix de Mac est celle du système (VoiceSynthesizer) : Piper ne sert que sous Windows.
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

        // Télécharge des archives (.zip ou .tar.gz), les décompresse dans un dossier neuf et y ajoute les DLL
        // Visual C++ à côté de l'exécutable (dans exeFolder, si non null), pour que le joueur n'ait rien à installer.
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

            var archivePaths = new string[archives.Length];
            for (int i = 0; i < archives.Length; i++)
            {
                string extension = archives[i].url.EndsWith(TarGzExtension, StringComparison.OrdinalIgnoreCase)
                    ? TarGzExtension : ZipExtension;
                archivePaths[i] = Path.Combine(downloads, $"{Path.GetFileName(destination)}-{i + 1}{extension}");
                string label = archives.Length > 1
                    ? $"Téléchargement de {name} ({i + 1}/{archives.Length})"
                    : $"Téléchargement de {name}";

                string error = null;
                yield return Download(archives[i], archivePaths[i], label, result => error = result);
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
                foreach (string archive in archivePaths)
                {
                    if (archive.EndsWith(TarGzExtension, StringComparison.OrdinalIgnoreCase)) ExtractTarGz(archive, destination);
                    else ExtractZip(archive, destination);
                }
                if (exeFolder != null)
                    foreach (string file in VisualCppRuntimeFiles)
                        File.Copy(Path.Combine(runtimeSource, file), Path.Combine(exeFolder, file), true);

                // Écrit en dernier : une installation interrompue sera refaite au prochain lancement.
                File.WriteAllText(marker, version);
                foreach (string archive in archivePaths) File.Delete(archive);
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

        // Sous Mac, l'outil tar du système : il garde les droits d'exécution et les liens entre bibliothèques
        // (libllama.dylib -> libllama.1.dylib...), sans lesquels le serveur ne démarre pas.
        static void ExtractTarGz(string archivePath, string destination)
        {
            var info = new ProcessStartInfo(TarPath, $"-xzf \"{archivePath}\" -C \"{destination}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            using (Process process = Process.Start(info))
            {
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0) throw new IOException($"décompression impossible ({error.Trim()})");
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
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path)));
                return drive.AvailableFreeSpace >= requiredBytes + DiskSpaceMarginBytes;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                // Espace libre illisible sur ce système : on tente quand même, le téléchargement échouera proprement.
                return true;
            }
        }

        static string FormatGigabytes(long bytes) => (bytes / 1e9).ToString("0.00");
    }
}
