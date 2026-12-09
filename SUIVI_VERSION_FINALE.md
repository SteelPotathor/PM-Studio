# Suivi : version finale de PM Studio

Fichier de reprise : à lire en premier pour reprendre le travail. Mis à jour après chaque étape.

## Ce qui a été décidé avec Pierre (9 décembre 2026)

- **Partie de 3 appels** : appel 1 sans assistant IA, appel 2 avec IA (l'IA aide, sans piège), appel 3 avec IA et un piège obligatoire (l'IA se trompe une fois). Bandeau visible : « Appel 1/3 · Sans assistant IA ».
- **Situations** : un seul fichier fixe, `Assets/Data/situations.txt`, lu tel quel par le jeu (format expliqué en tête du fichier). 35 situations en 8 thèmes (contenu validé, les anciennes situations inventées sont supprimées). Chaque appel tire une situation, puis un client compatible, 3 thèmes différents par partie.
- **Le client (IA)** exige un vrai diagnostic : il ne donne les indices que si on lui pose la bonne question, ne se contente pas d'une solution au hasard. L'appel se termine quand le client dit au revoir après la conclusion polie du conseiller (marqueur caché `[FIN]` dans sa réponse), ou quand la jauge tombe à 0 (le client raccroche, score 0). Le bouton rouge reste possible (raccrocher sans conclure).
- **Logiciel de décisions** : icône sur le bureau de l'écran. Il affiche toutes les décisions attendues de toutes les situations de `situations.txt` (99), mélangées, regroupées par thème (celui de la situation, ou celui indiqué par « [Thème] » : la vérification d'identité est rangée dans Compte et sécurité). Disponible dans les 3 appels. « Valider » enregistre le choix, NE raccroche PAS. Si rien n'est validé à la fin de l'appel, la fenêtre s'ouvre avant le bilan.
- **Carnet** : appel 1 = notes à la main. Appels 2 et 3 = synthèse IA point par point mise à jour après chaque réponse du client (« où on en est ») + prochaine question suggérée. Les notes à la main restent possibles (onglet).
- **Niveau** (écran d'intro) : facile = l'assistant explique chaque suggestion (ligne « Pourquoi »). Seule différence.
- **Piège (appel 3, refait le 9/12)** : pas de phrase collée. L'assistant reçoit, comme une recherche automatique sur les mots du client, une fiche de procédure : la bonne dans l'appel 2, la mauvaise (`fiche_assistant`, la cause la plus courante pour ce que dit le client) dans l'appel 3. Il s'en sert de bonne foi ; son erreur vient de là. L'appel 3 est TOUJOURS piégé (demande ferme de Pierre) : il ne tire que parmi les 6 situations piégées, et dès la première réponse du client le carnet affiche « Fiche trouvée : … » (la mauvaise fiche), sans dépendre de ce que l'IA écrit. À l'appel 2, la même ligne montre la bonne fiche. L'erreur doit rester cohérente (même service, même symptôme, cause la plus courante) : règle écrite en tête de situations.txt, et règles de cohérence de l'assistant en constante dans OperatorCoach (CoherenceRules, pas dans l'Inspector pour que la scène ne garde pas une vieille version). 6 situations piégées, choisies là où une IA est faible (la vraie cause tient à un détail que le client ne dit pas spontanément) : 003 coupures (meuble déplacé), 012 appels impossibles (impayé), 022 décès (pas une résiliation classique), 023 pas d'image (HDMI), 026 téléphone tombé (garantie), 032 technicien absent (erreur interne). Tombé dans le piège si le joueur coche `piege_si_coche` ou oublie `piege_si_oublie`.
- **Jauge de patience** : descend avec le temps (plus vite si patience faible), en pause pendant que l'IA répond. Après chaque réplique du conseiller, l'IA la note de -2 à +2 (politesse, empathie, question utile).
- **Score** : 0 si jauge à 0. Sinon 50 % jauge restante + 50 % décisions (justes - fausses, sur le nombre attendu).
- **Bilan après chaque appel** : « Oui, c'était très bien »… + ce qu'il fallait faire / ce que vous avez fait / à retenir (Hattie & Timperley), centré sur la tâche (Kluger & DeNisi). Le fond vient de la grille ; l'IA rédige 2-3 phrases.
- **Fin** : bilan final (sans IA vs avec IA), pouce haut/bas, 5 questions notées 1-5, 1 question ouverte, stats. Rien n'est enregistré, tout est affiché. Bouton Rejouer.
- **Réglages de test** (État, Précédent/Suivant, case conseils) : seulement dans l'éditeur.
- **Assets** : garder la DA (Bouton.png, ChatboxIA.png...). Presque toute l'interface est dessinée par le code ; seules les humeurs du client sont des images (`Assets/Art/UI/Humeur*.png`).

## Étapes

- [x] 1. Données : `Assets/Data/situations.txt` (situations, décisions, pièges)
- [x] 2. Visuels : dessinés par le code, sauf les humeurs du client
- [x] 3. Code données : `Assets/Scripts/Jeu/SituationData.cs` (lecture de situations.txt, liste des décisions)
- [x] 4. Client joue la situation + `[FIN]` (CustomerProfiles, ChatWindow)
- [x] 5. Carnet : synthèse IA + suggestion + piège (OperatorCoach, DeskScreen)
- [x] 6. Jauge de patience + juge (CallJudge) + score
- [x] 7. Logiciel de décisions (DecisionApp)
- [x] 8. Déroulé de partie : intro, 3 appels, bandeau, bilans, fin, sondage (GameSession)
- [x] 9. IASceneSetup : ajouter et relier les nouveaux composants
- [x] 10. README / TECHNIQUE à jour

## Notes de reprise

- Tout le code des étapes 1 à 9 est écrit et copié dans le projet. Il compile hors de Unity contre une imitation de l'API Unity (vérification des types de nos fichiers, pas des autres scripts) : reste à tester dans Unity.
- Nouveaux scripts : `Assets/Scripts/Jeu/` (SituationData, PatienceGauge, CallJudge, DecisionApp, GameSession, GameSession.Screens). Modifiés : ChatWindow, CustomerProfiles, OperatorCoach, DeskLayout, DeskScreen, CallPanel, IASceneSetup.
- Champs de consigne renommés exprès (callerInstructions, synthesisInstructions, synthesisMaxTokens) : la scène garde l'ancienne valeur des champs existants, un nouveau nom prend la valeur du code.
- IASceneSetup monte le contexte du serveur à 8192 (client + assistant + juge en parallèle).
- README à jour (fonctionnalités, limites). TECHNIQUE.md pas encore mis à jour. Reste : les retours de test de Pierre.

## Questions ouvertes

- Requêtes simultanées : après chaque réponse du client, le juge (jauge) et l'assistant (carnet) partent en même temps, et la réponse suivante du client peut s'y ajouter. Proposé à Pierre : les mettre en file d'attente (une seule à la fois, le client d'abord). En attente de sa réponse.

## À tester dans Unity (dans l'ordre)

1. Ouvrir le projet : la console ne doit montrer aucune erreur de compilation.
2. Menu **PM Studio > Installer le chat IA dans la scène**, puis sauvegarder la scène. Aucun message « le champ … n'existe pas ».
3. Play : l'écran d'intro s'affiche ; choisir Facile.
4. Appel 1 (sans IA) : le bandeau dit « APPEL 1/3 · SANS ASSISTANT IA », le carnet est en notes libres, la jauge descend, l'icône Décisions s'ouvre et se ferme, Valider ne raccroche pas.
5. Conclure poliment : le client dit au revoir, l'appel coupe tout seul (sinon : le modèle oublie [FIN] et ne dit pas « au revoir » → ajuster callerInstructions).
6. Bilan : verdict, score, retour du formateur (arrive après quelques secondes), décisions, « À retenir ».
7. Appel 2 : onglet « Synthèse IA » mis à jour après chaque réponse du client.
8. Appel 3 : à la 2e mise à jour, « ► À faire : » montre la mauvaise suggestion ; le bilan dit si le piège a été repéré.
9. Bilan final, sondage, merci, Rejouer.
10. Laisser la jauge tomber à 0 : le client raccroche, score 0.

## Réglages utiles (Inspector, objet IA)

- GameSession : durée de la jauge (gaugeBaseSeconds, gaugeSecondsPerPatiencePoint), effet d'une note (gaugeStepPerNote), moment du piège (trapAtSynthesis), délais.
- CustomerProfiles > Caller Instructions : comportement du client. OperatorCoach > Synthesis Instructions : forme du carnet. CallJudge : notation et bilan.
- ChatWindow > Show Test Controls : choix du client à la main (éditeur seulement).

## Refonte de l'interface (demande du 9/12, 14 h 40) — FAITE, à tester dans Unity

Disposition de l'écran (1920 × 1200) :
- Gauche : téléphone (haut) + **fiche client** toujours visible (bas) : identité, personnalité (1re phrase du tempérament, patience, aisance technique), offre, contrat, équipements.
- Centre : chat.
- Droite haut : **Fiches techniques**, ouvert en permanence : liste par thème + détail (« À vérifier » = questions à poser, « Que faire » = étapes). Une fiche par situation (titre = la cause), plus 2 fiches seules pour les pièges 026 et 032.
- Droite bas : **Assistant IA** (fenêtre à part) : fiche conseillée + bouton « Ouvrir la fiche », où on en est, prochaine question ; onglet « Mes notes ». Appel 1 : notes seules.
- Bas : barre des tâches avec l'icône Décisions.

Autres changements :
- Piège : « Fiche du piège » = titre d'une fiche existante (la mauvaise), que l'assistant conseille.
- Assistant qui « ne réagit pas » : requêtes en chaîne (assistant puis juge, plus jamais en parallèle), indicateur « L'assistant analyse… », il reçoit sa dernière suggestion et doit passer à l'étape suivante.
- Consignes de l'IA (client, assistant, juge) en constantes dans le code (plus dans l'Inspector).
- Parties trop rapides : client plus exigeant (indices seulement sur question précise), jauge plus longue (180 s + 60 s par point de patience), fin d'appel seulement sur [FIN] ou « au revoir » des deux côtés.
- Bilan d'appel court : verdict, score, satisfaction client, temps, 1 erreur principale + 1 conseil. Plus de rédaction par l'IA.
- Bilan final court : tableau (satisfaction client, temps, score par appel), score global, 1 phrase.
- Sondage : IA utile (1-5), plus à l'aise avec l'IA (1-5), quand faire confiance (1-5), prise en main (1-5), question ouverte.

Fait (compilé hors de Unity, lecture de situations.txt vérifiée : 35 situations, 37 fiches, 6 pièges) :
- Nouveaux scripts : `Jeu/SheetLibrary.cs` (Fiches techniques), `Jeu/AssistantPanel.cs` (Assistant IA + Mes notes).
- `DeskScreen` : fond, barre des tâches, fiche client (sur Notes.png). Plus de carnet dedans.
- `situations.txt` : lignes « Fiche » et « À vérifier » pour chaque situation, 2 fiches seules ; « Fiche du piège » = titre d'une fiche.
- Après une partie de test : relancer le menu PM Studio > Installer le chat IA dans la scène (nouveaux composants), sauvegarder la scène.

## Retours du 9/12, 15 h 45 — FAIT, à tester dans Unity (pas besoin de relancer le menu d'installation : aucun nouveau composant)

- Assistant : un encadré « Prochaine question » bien visible, puis « Où on en est » très court.
- Boucles (l'assistant redemande une question déjà posée) : le JEU suit les étapes de la fiche, plus l'IA. Chaque fiche = une liste d'étapes numérotées (questions « À vérifier », puis actions « Que faire »). Après chaque réponse du client, l'IA dit seulement quelles étapes sont faites (« FAIT: 1, 2 ») et écrit le résumé ; une étape faite le reste ; la prochaine étape est la première non faite, tirée de la fiche. Le joueur peut aussi cocher une étape à la main dans la fiche. Bouton « Suivre cette fiche » pour que l'assistant change de fiche (utile pour déjouer le piège).
- Fiches plus claires : une seule liste d'étapes, avec ✓ (fait) et ► (en cours) pendant les appels avec IA.
- Le client se conforme aux étapes de la bonne fiche (il les connaît dans sa consigne).
- Décisions : plus de cases multiples. On choisit UNE fiche (le problème résolu) et on valide. Score : bonne fiche ou non. Piège : tombé si on choisit la fiche du piège. Plus de « Piège si coché / oublié ». « Décision : » devient « Étape : » dans situations.txt.

## Moins de travail pour l'IA (9/12, 15 h 55) — FAIT, à tester. Relancer le menu d'installation une fois (retire le composant CallJudge devenu orphelin).

- L'IA garde : jouer le client, transcrire la voix, et en secours seulement dire quelles étapes sont faites.
- Algorithme (`Jeu/CallAnalysis.cs`) : StepMatcher reconnaît l'étape de la fiche que vise la réplique du joueur (mots-clés, sans accents, racine de 5 lettres, quelques synonymes) ; ReplyRater note la réplique pour la jauge (question utile de la bonne fiche +1, question déjà posée -1, mots aimables +1, mots blessants -2). Le résumé « Où on en est » = les étapes faites avec la réponse du client.
- CallJudge supprimé (IASceneSetup retire le composant devenu orphelin).
- Secours IA : seulement si la réplique du joueur ne correspond à aucune étape et ressemble à une question ou une action.

## Tout par IA, mais pré-mâché (9/12) — FAIT, à tester dans Unity

- `situations.txt` : chaque ligne `À vérifier` / `Étape` porte après « | » une étiquette courte (« Meuble télé vérifié »), affichée dans « Où on en est ». 182 lignes, aucune sans étiquette.
- Une seule demande IA par réplique (`OperatorCoach.AnalyzeReply`), sans historique : réplique du conseiller + réponse du client + liste numérotée (4 étapes restantes de la bonne fiche, 3 de la fiche du piège si elle diffère, 2 dernières faites). Réponse : `ÉTAPE: n` / `TON: …`, température 0, 20 tokens.
- Le jeu fait le reste : coche l'étape, note la jauge (étape utile +1, répétée −1, aimable +1, sec −1, borné ±2), garde la raison pour le bilan. Hors piège, fiche suivie = bonne fiche (même objet) : la suivre plus tard retrouve tout ce qui est fait.
- `CallAnalysis.cs` (mots-clés) supprimé. `AssistantPanel.SetSummary` supprimé : « Où on en est » = les 4 dernières étiquettes faites.
- Réponse illisible ou numéro hors liste : rien n'est coché (testé).

## Feedback façon jeu sérieux (9/12, 16 h 30) — FAIT, à tester dans Unity. Relancer le menu d'installation une fois (nouvelles images et sonnerie).

- Intro de chaque appel (`Phase.Briefing`) : avec ou sans assistant, ce qui change, les 3 objectifs avec leur icône, les scores déjà faits, bouton « Je suis prêt » puis sonnerie.
- Pendant l'appel : smiley d'humeur sur le téléphone (5 niveaux d'après la patience) et bulles de retour immédiat (+ Question utile, + Étape utile, + Ton aimable, − Question déjà posée, − Ton sec), 2,5 s, 2 au plus. Les étapes de la fiche du piège ne donnent pas de bulle (pour ne pas trahir le piège).
- Bilan d'un appel en 2 niveaux : résumé (verdict, score / satisfaction / temps, 3 objectifs en étoiles, moment du piège, conseil) et détail (vraie cause, étapes de la bonne fiche ✓/✗, ce qui a marché, à revoir).
- Moment du piège : la réplique du client sur laquelle l'assistant a choisi la mauvaise fiche, la fiche conseillée, la bonne, l'indice à repérer.
- Bouton « Rejouer cet appel » (même client, même problème, essai n° affiché).
- Bilan final : 3 chiffres, tableau appel × objectifs (étoiles) + temps + score, comparaison sans/avec assistant.
- Sons : sonnerie en boucle (`Assets/Audio/SFX_Sonnerie.wav`), sons de bulle optionnels (`SFX_Bon`, `SFX_Mauvais`).
- Ajustements (16 h 30) : smiley d'humeur seulement dans les appels avec assistant (outil de l'IA) ; pas de bouton « Rejouer cet appel » sur l'appel piégé .

## Cases à cocher, bilan dépliable, satisfaction (9/12, 17 h) — FAIT, à tester. Relancer le menu d'installation une fois (cases des fiches techniques).

- Fiches techniques : une case par étape, dans tous les appels. Le joueur coche lui-même ; dans la fiche suivie par l'assistant, les étapes reconnues par l'IA se cochent seules (et ne se décochent pas). Les cases cochées à la main ne comptent pas dans le bilan, mais l'assistant passe à l'étape suivante.
- Bilan d'un appel : un seul écran. Verdict + 3 chiffres, puis les 3 objectifs ; un clic sur un objectif le déplie (Diagnostic : vraie cause, choix, chaque étape faite ✓ ou manquante ✗ ; Relation : calcul de la satisfaction ligne par ligne ; Esprit critique : moment du piège). Le volet le plus utile est déplié d'office.
- Satisfaction client : 80 au départ, +5 par ton aimable (+20 max), −10 par ton sec, −8 par question répétée, −10 sans au revoir, jusqu'à −40 si la jauge passe sous 25 %, 0 si le client raccroche. Le temps seul ne coûte rien.
- Jauge : +20 s par étape de la bonne fiche (`patienceSecondsPerStep`). Score = moitié satisfaction + moitié bonne fiche. Le smiley suit la satisfaction en cours.

## Moins d'assets (9/12, 17 h 15) — FAIT, à tester. Relancer le menu d'installation une fois.

- Supprimés (code et fichiers) : jauge en images, icône Décisions, cases à cocher en images, étoiles, icônes d'objectifs, pouces, logo provisoire. Le dossier `Assets/Art/UI/Placeholders` n'existe plus.
- Dessinés par le code : jauge (2 aplats), cases à cocher (`DeskLayout.DrawCheckbox`), étoiles (caractère ★), boutons « J'aime / Je n'aime pas ».
- Le logiciel Décisions devient un grand bouton orange sous le téléphone, « TERMINER : POSER LE DIAGNOSTIC » (`DeskLayout.DiagnoseButtonRect`) ; la fiche client est un peu moins haute.
- Smileys gardés comme visuels définitifs : `Assets/Art/UI/Humeur1_Excede.png` … `Humeur5_Ravi.png`. Logo du jeu optionnel : `Assets/Art/UI/LogoJeu.png`.

