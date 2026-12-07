# PM Studio

Projet étudiant Unity : le joueur est conseiller au service client d'Orange et répond, à l'écrit ou à la voix, à des clients joués par une IA qui tourne en local sur son PC, sans serveur en ligne. L'appel se passe sur l'écran de l'ordinateur d'un bureau en 3D, avec un téléphone (décrocher, raccrocher), un bloc-notes et des conseils pour guider la conversation.

- Unity 6.3 LTS (6000.3.27f2), Windows 64 bits
- IA : Gemma 4 E2B via [llama.cpp](https://github.com/ggml-org/llama.cpp), accélérée par CUDA (NVIDIA) ou Vulkan
- Carte graphique conseillée : 6 Go de mémoire vidéo ou plus

## Lancer le projet

1. Ouvrir le dossier avec Unity 6000.3.27f2.
2. Ouvrir la scène `Assets/Scenes/Decor.unity` et lancer Play.

La caméra montre le bureau, puis s'approche de l'écran de l'ordinateur, où se joue l'appel : on clique directement sur l'écran 3D. **Échap** recule ou revient à l'écran.

Au premier lancement, le jeu télécharge le modèle d'IA (3,3 Go), son module vocal (1 Go), la voix de l'IA (0,1 Go) et, sur carte NVIDIA, l'accélération CUDA (0,8 Go). Ensuite, il fonctionne sans Internet.

Pour parler à l'IA, maintenir le bouton « Parler » pendant qu'on parle. L'IA répond à voix haute. Si l'IA reste muette, installer le [Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe) de Microsoft.

Le projet inclut le paquet d'éditeur [MCP for Unity](https://github.com/CoplayDev/unity-mcp) (v10.3.0), qui permet à un assistant IA comme Claude Code de piloter l'éditeur. Il n'est pas inclus dans le jeu compilé.

## Crédits

- Synthèse vocale : [Piper](https://github.com/rhasspy/piper) (MIT), qui utilise [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPL v3), téléchargés au premier lancement.
- Voix `fr_FR-siwis-medium` ([piper-voices](https://huggingface.co/rhasspy/piper-voices)), entraînée sur le corpus [SIWIS](https://datashare.is.ed.ac.uk/handle/10283/2353) (CC-BY 4.0). Son fichier de réglages est livré dans `Assets/StreamingAssets/piper/`, sans les cinq diphtongues anglaises que Piper 2023 refuse.

## Licence

Le code du projet est sous [licence MIT](LICENSE). Les outils tiers livrés ou téléchargés (llama.cpp dans `Assets/StreamingAssets/llama/`, Piper, eSpeak NG, la voix et le modèle Gemma) gardent leur propre licence.
