# PM Studio

Projet étudiant Unity : un chat, écrit ou vocal, avec une IA qui tourne en local sur le PC du joueur, sans serveur en ligne.

- Unity 6.3 LTS (6000.3.27f2), Windows 64 bits
- IA : Gemma 4 E2B via [llama.cpp](https://github.com/ggml-org/llama.cpp), accélérée par CUDA (NVIDIA) ou Vulkan
- Carte graphique conseillée : 6 Go de mémoire vidéo ou plus

## Lancer le projet

1. Ouvrir le dossier avec Unity 6000.3.27f2.
2. Ouvrir la scène `Assets/Scenes/Main.unity` et lancer Play.

Au premier lancement, le jeu télécharge le modèle d'IA (3,3 Go), son module vocal (1 Go) et, sur carte NVIDIA, l'accélération CUDA (0,8 Go). Ensuite, il fonctionne sans Internet.

Pour parler à l'IA, maintenir le bouton « Parler » pendant qu'on parle.
