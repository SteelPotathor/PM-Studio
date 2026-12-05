# PM Studio — Fiche technique

Dernière mise à jour : 5 décembre 2026.

## En bref

| | |
|---|---|
| Moteur | Unity 6.3 LTS (6000.3.27f2) |
| Plateforme | Windows 10/11 64 bits uniquement |
| IA | Gemma 4 E2B-it (texte et vocal), exécutée en local par llama.cpp |
| Accélération | CUDA sur carte NVIDIA, sinon Vulkan (NVIDIA, AMD, Intel) |
| Connexion Internet | Au premier lancement seulement, pour télécharger le modèle |

## Configuration requise

Valeurs estimées à partir de la taille des fichiers, à confirmer sur d'autres machines.

| | Minimum | Recommandé |
|---|---|---|
| Système | Windows 10 64 bits | Windows 11 64 bits |
| Carte graphique | Compatible Vulkan, 6 Go de mémoire vidéo | NVIDIA GTX 1060 / RTX, 8 Go ou plus |
| Mémoire vive | 8 Go | 16 Go |
| Espace disque | ~5 Go (AMD / Intel) | ~6 Go (NVIDIA, avec CUDA) |
| Micro | Optionnel, pour le vocal | |

Le joueur n'a rien à installer à part un pilote graphique à jour.

## Premier lancement chez le joueur

1. Le joueur décompresse le jeu et le lance.
2. La fenêtre de chat affiche la progression : `Téléchargement du modèle d'IA : 1,20 / 3,35 Go (36 %)`, puis celle du module vocal (0,99 Go).
3. Sur une carte NVIDIA, le jeu télécharge ensuite l'accélération CUDA (environ 0,77 Go à télécharger, 1,4 Go une fois installée).
4. Le modèle se charge, chauffe, et le chat devient utilisable.

Les lancements suivants ne téléchargent plus rien et fonctionnent sans Internet.

**Si la connexion coupe :** un bouton **Réessayer** apparaît. Le téléchargement reprend là où il s'était arrêté, au lancement suivant aussi.

**Si le module vocal ne s'installe pas**, le chat fonctionne en texte seul et le module sera retéléchargé au lancement suivant.

**Si CUDA échoue** (téléchargement, installation ou démarrage), le jeu utilise Vulkan sans rien demander au joueur, et réessaiera CUDA au lancement suivant.

## Fichiers téléchargés

Tous sont vérifiés par leur empreinte SHA-256. Un fichier corrompu est supprimé et retéléchargé.

| Fichier | Source | Taille |
|---|---|---|
| Modèle `gemma-4-E2B_q4_0-it.gguf` | Hugging Face, dépôt officiel `google/gemma-4-E2B-it-qat-q4_0-gguf`, figé sur la révision `675cff4` | 3,35 Go |
| Module multimodal `gemma-4-E2B-it-mmproj.gguf` (écoute et vision) | Même dépôt, même révision | 0,99 Go |
| llama.cpp CUDA 12.4 | GitHub, release officielle `ggml-org/llama.cpp` b12995 | 0,38 Go (zip) |
| Bibliothèques CUDA 12.4 | Même release (`cudart-llama-bin-win-cuda-12.4-x64.zip`) | 0,39 Go (zip) |

Les liens sont figés sur une version précise : le fichier téléchargé ne peut pas changer à l'insu du jeu.

**Emplacement sur le PC du joueur :** `%USERPROFILE%\AppData\LocalLow\PM Studio\Jeu\`

- `Models\` : le modèle et son module multimodal ;
- `llama-cuda\` : la version CUDA de llama.cpp, avec le fichier `installation-terminee.txt` écrit à la fin de l'installation ;
- `Telechargements\` : fichiers temporaires pendant l'installation de CUDA.

Ce chemin dépend des réglages **Company Name** (`PM Studio`) et **Product Name** (`Jeu`) du projet (Project Settings > Player). Le nom du produit est aussi celui de l'exécutable (`Jeu.exe`). Les changer change le dossier, et le jeu retéléchargera tout.

**Sur le PC de développement**, le modèle et la version CUDA sont déjà dans ce dossier : rien n'est téléchargé. Pour tester le premier lancement d'un joueur, renommer temporairement le dossier `Jeu` ci-dessus.

## Le modèle d'IA

| | |
|---|---|
| Modèle | Gemma 4 E2B-it, quantification q4_0 (QAT officielle Google) |
| Mode | Texte seul (sans le fichier `mmproj`, donc sans vision) |
| Contexte | 4096 tokens (réglable dans l'Inspector) |
| Moteur d'inférence | llama.cpp, version b12995 |

### Remplacer le modèle

Il suffit de changer, dans l'Inspector du composant **ModelInstaller**, les quatre champs **Model File Name**, **Url**, **Sha256** et **Size Bytes**. Aucun code à modifier. Conditions :

- le modèle doit être au format **GGUF** ;
- son architecture doit être gérée par la version de llama.cpp livrée (b12995) ;
- il doit tenir dans la mémoire vidéo des joueurs.

La mise en forme des conversations propre à chaque modèle est lue dans le fichier GGUF par llama.cpp. Le code et l'interface ne mentionnent aucun modèle en particulier (l'assistant s'appelle « IA »). L'ancien modèle n'est pas supprimé du disque des joueurs.

## Fonctionnement

Le jeu lance `llama-server.exe` en arrière-plan. Ce programme charge le modèle et répond sur `127.0.0.1:8089`, une adresse locale qui n'est pas visible depuis le réseau. Le jeu lui parle avec le format de l'API OpenAI (`/v1/chat/completions`) et reçoit les réponses mot par mot (streaming SSE).

### Séquence de démarrage

1. **Installation.** `ModelInstaller` télécharge ce qui manque : le modèle, puis CUDA si un pilote NVIDIA est présent (`nvcuda.dll`).
2. **CUDA.** Si CUDA est installé, le serveur est lancé avec `--device CUDA0`. Il s'arrête si la carte n'est pas utilisable au lieu de basculer en silence sur le processeur.
3. **Repli sur Vulkan.** Si CUDA est absent ou échoue, le serveur CUDA est arrêté et la version Vulkan, livrée avec le jeu, est lancée.
4. **Attente du chargement.** Le jeu interroge `/health` toutes les 0,5 s, avec une limite de 120 s.
5. **Chauffe.** Six questions courtes sont envoyées en arrière-plan ; leurs réponses sont ignorées.
6. **Prêt.** L'état affiche `Prêt (CUDA)` ou `Prêt (Vulkan)`.

À la fermeture du jeu ou à la sortie du Play Mode, le serveur et un éventuel téléchargement sont arrêtés.

### Les deux versions de llama.cpp

| | CUDA | Vulkan |
|---|---|---|
| Emplacement | Téléchargée dans le dossier de données | Livrée : `StreamingAssets/llama/` |
| Cartes | NVIDIA uniquement | NVIDIA, AMD, Intel |
| Taille installée | ~1,4 Go | ~0,1 Go |
| Pilote requis | Pilote NVIDIA récent (branche 527 ou plus) | Tout pilote graphique récent avec Vulkan |

CUDA 12.4 a été préféré à CUDA 13 parce qu'il accepte les anciennes cartes NVIDIA (GTX 900 / 1000) et les pilotes plus anciens. Sur NVIDIA, CUDA lit surtout plus vite les messages et l'historique de la conversation.

Sans aucune carte utilisable, la version Vulkan devrait se replier sur le processeur, beaucoup plus lentement. Ce cas n'a pas encore été testé.

## Vocal

Le joueur **maintient le bouton « Parler »** pendant qu'il parle (30 s au maximum) ; le message part au relâchement. Un appui de moins de 0,3 s est ignoré.

- L'enregistrement (micro par défaut de Windows, 16 kHz) est converti en WAV et envoyé tel quel à l'IA (`input_audio`). **Gemma écoute directement**, il n'y a pas de transcription : le chat affiche « [Message vocal, 3,2 s] » à la place du texte.
- L'écoute vient du module multimodal (`--mmproj`), qui apporte aussi la vision (pas encore utilisée).
- **Le bouton n'apparaît que si le modèle chargé sait écouter.** Le jeu le demande au serveur (`/props`) au démarrage : un futur modèle texte seul désactivera le vocal tout seul, sans erreur.
- Les messages vocaux restent dans l'historique de la conversation et occupent le contexte (4096 tokens) plus vite que du texte. Le bouton **Reset** vide la conversation.
- Windows doit autoriser l'accès au micro pour les applications de bureau (Paramètres > Confidentialité > Microphone).

## Code

| Fichier | Rôle |
|---|---|
| `Assets/Scripts/IA/ModelInstaller.cs` | Télécharge, reprend, vérifie et installe le modèle, son module multimodal et CUDA |
| `Assets/Scripts/IA/VoiceRecorder.cs` | Enregistre le micro et produit un fichier WAV |
| `Assets/Scripts/IA/LlamaServer.cs` | Lance et arrête `llama-server`, choisit CUDA ou Vulkan, fait la chauffe, permet de réessayer |
| `Assets/Scripts/IA/ChatClient.cs` | Garde l'historique de la conversation, envoie les messages, lit le streaming |
| `Assets/Scripts/IA/ChatApi.cs` | Format JSON de l'API : requêtes (texte ou audio, écrites à la main) et réponses |
| `Assets/Scripts/IA/ChatWindow.cs` | Fenêtre de chat (IMGUI), bouton Parler, progression et bouton Réessayer |
| `Assets/Scripts/Editor/IASceneSetup.cs` | Menu **PM Studio > Installer le chat IA dans la scène**, qui peut être relancé pour compléter une scène existante |

Les cinq composants sont sur l'objet `IA` de la scène `Assets/Scenes/Main.unity`.

### Réglages dans l'Inspector

**LlamaServer**

| Réglage | Valeur | Rôle |
|---|---|---|
| Vulkan Server Exe | `llama/llama-server.exe` | Version Vulkan, relative à StreamingAssets |
| Allow Cuda | coché | Décocher pour forcer Vulkan (comparaison de vitesse) |
| Port | 8089 | Port local du serveur |
| Context Size | 4096 | Mémoire de la conversation, en tokens |
| Gpu Layers | 99 | Couches sur la carte graphique (0 = processeur seul) |
| Allow Reasoning | décoché | Laisse le modèle réfléchir en silence avant de répondre (`--reasoning off` quand décoché) |
| Warmup Prompts | 6 questions | Questions de chauffe |
| Warmup Max Tokens | 32 | Longueur maximale des réponses de chauffe |

**ModelInstaller**

| Réglage | Rôle |
|---|---|
| Model File Name, Model (url, sha256, taille) | Le modèle à télécharger |
| Projector File Name, Projector | Le module multimodal. Vide = pas de vocal |
| Cuda Version | Texte comparé à `installation-terminee.txt`. Le changer force la réinstallation de CUDA |
| Cuda Llama Zip, Cuda Runtime Zip | Les deux archives CUDA à télécharger |
| Visual Cpp Runtime Folder | Dossier d'où copier les DLL Visual C++ vers la version CUDA |

## Bibliothèques livrées avec le jeu

- **Visual C++ 2015-2022** (`msvcp140.dll`, `vcruntime140.dll`, `vcruntime140_1.dll`, version 14.51.36247.0) : dans `StreamingAssets/llama/`. Elles sont recopiées dans le dossier CUDA à l'installation. Copiées depuis `C:\Windows\System32` ; Microsoft autorise cette distribution à côté du programme.

## Diagnostic

Chaque lancement de serveur écrit un journal dans le dossier de données :

- `llama-server-cuda.log` ;
- `llama-server-vulkan.log`.

Ces journaux indiquent la carte détectée, la mémoire utilisée et la vitesse de chaque réponse (`prompt eval time`, `eval time`, en tokens par seconde).

Pour comparer CUDA et Vulkan sur une même machine, décocher **Allow Cuda**, puis comparer les deux journaux.

## Latence et réflexion cachée

Gemma 4 E2B « réfléchit » par défaut : il écrit un raisonnement caché avant sa réponse. Mesure du 5 décembre 2026 sur RTX 3070 (CUDA), même question :

| | Réflexion activée | Réflexion désactivée |
|---|---|---|
| Tokens générés | 340 à 353 | 53 à 97 |
| Temps de réponse complet | 2,3 à 2,5 s | 0,4 à 0,9 s |
| Vitesse de génération | ~150 tokens/s | ~150 tokens/s |

Le jeu n'affiche pas ce raisonnement : avec la réflexion, le joueur attend ~2 s sans rien voir. Elle est donc désactivée par défaut (**Allow Reasoning**). Si un futur modèle répond mieux en réfléchissant, cocher la case.

## Distribution (GitHub)

Le jeu livré ne contient plus ni le modèle ni CUDA : `StreamingAssets` pèse environ 0,1 Go. Aucun fichier ne dépasse les limites de GitHub (100 Mo par fichier dans git, 2 Go par fichier de Release), et Git LFS n'est pas nécessaire pour les fichiers de l'IA.

## Licences

| Composant | Licence |
|---|---|
| Gemma 4 E2B-it | Apache 2.0 |
| llama.cpp | MIT |
| LLVM OpenMP (`libomp.dll`) | Apache 2.0 avec exception LLVM (`LICENSE-LLVM-OpenMP`) |
| Bibliothèques CUDA (téléchargées depuis la release llama.cpp) | NVIDIA CUDA EULA, fichiers redistribuables |
| Visual C++ | Licence Visual Studio, fichiers redistribuables |
