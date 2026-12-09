![made-with-unity](https://img.shields.io/badge/Made%20with-Unity-black?style=flat-square&logo=unity)

<h1 align="center"> PM Studio </h1>
<h3 align="center"> Unity 6 - Customer Service Training Game with a Local AI </h3>
<h5 align="center"> Student project (2026): answer the phone as an Orange customer advisor, with and without an AI assistant, while the customers are played by an AI running on your own computer </h5>

<div align="center">
  <img src="https://img.shields.io/badge/Unity-6.3%20LTS-000000?style=for-the-badge&logo=unity&logoColor=white" alt="Unity 6.3 LTS" />
  <img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" alt="C#" />
  <img src="https://img.shields.io/badge/AI-Gemma%204%20E2B%20%7C%20E4B-4285F4?style=for-the-badge&logo=google&logoColor=white" alt="Gemma 4 E2B / E4B" />
  <img src="https://img.shields.io/badge/llama.cpp-CUDA%20%7C%20Vulkan%20%7C%20Metal-76B900?style=for-the-badge&logo=nvidia&logoColor=white" alt="llama.cpp CUDA / Vulkan / Metal" />
  <img src="https://img.shields.io/badge/Windows-64%20bits-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64 bits" />
  <img src="https://img.shields.io/badge/macOS-experimental-999999?style=for-the-badge&logo=apple&logoColor=white" alt="macOS (experimental)" />
</div>

<p align="center">
    <img src="img/desk.png" alt="The advisor's desk" width="900px">
</p>

<!-- TABLE OF CONTENTS -->
<h2 id="table-of-contents"> :book: Table of Contents </h2>

<details open="open">
  <summary>Table of Contents</summary>
  <ol>
    <li><a href="#about-the-project"> ➤ About The Project</a></li>
    <li><a href="#features"> ➤ Features</a></li>
    <li><a href="#getting-started"> ➤ Getting Started</a></li>
    <li><a href="#how-to-play"> ➤ How to Play</a></li>
    <li><a href="#scoring"> ➤ Scoring</a></li>
    <li><a href="#under-the-hood"> ➤ Under the Hood</a></li>
    <li><a href="#structure"> ➤ Project Structure</a></li>
    <li><a href="#editing"> ➤ Editing the Content</a></li>
    <li><a href="#limitations"> ➤ Known Limitations</a></li>
    <li><a href="#credits"> ➤ Credits</a></li>
    <li><a href="#license"> ➤ License</a></li>
  </ol>
</details>

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- ABOUT THE PROJECT -->
<h2 id="about-the-project"> :pencil: About The Project</h2>

<p align="justify">
PM Studio is a <strong>serious game for Orange customer advisors</strong>, the French telecom operator. It is meant
above all for experienced advisors who are wary of AI: it lets them try an AI assistant in a safe place, see what it
brings, and learn that it can be wrong, so that their own experience keeps the last word.
</p>

<p align="justify">
The phone rings, the player picks up, and a customer explains a problem with their internet, their TV, their mobile,
their contract or their bill. The player asks questions, <strong>by text or by voice</strong>, finds the real cause
with the help of the technical sheets, does what the sheet says, then gives a diagnosis and closes the call politely.
A game is made of <strong>3 calls</strong>: the first one without the AI assistant, the second one with it, and the
third one with an assistant that follows the wrong sheet on purpose.
</p>

<p align="justify">
Every customer is played by an <strong>AI that runs locally on the player's computer</strong> (Gemma 4 through
llama.cpp): no online server, no account, no data sent anywhere. Each customer has their own profile (age, temper,
patience, technical skills, contract), so two calls never sound the same. The whole game takes place on the screen
of a computer, in a 3D office.
</p>

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- FEATURES -->
<h2 id="features"> :star2: Features</h2>

- 🎯 **A game of 3 calls**: without the assistant, with the assistant, then with an assistant that makes one mistake.
  Before each call, a short screen gives the goals of the call and what will be rated.
- 🧩 **35 situations in 8 themes**, written in one text file (`Assets/Data/situations.txt`). Each call draws a
  situation and a compatible customer, with 3 different themes and 3 different customers per game. The customer only
  gives a detail when asked the right question: the player has to find the real cause, not guess it.
- 🧑‍💼 **24 customer profiles** (`Assets/Data/profils_clients.json`): temper, way of speaking, patience, technical
  level, Orange contract and equipment. The customer card stays on screen during the call.
- ☎️ **Phone**: a ringtone, a green button to pick up, a red one to hang up. The call also ends by itself when the
  customer says goodbye after the advisor has concluded.
- 🎙️ **Voice chat**: hold *Parler (maintenir)* to speak. The AI transcribes the message, answers, and its answer is read
  aloud sentence by sentence while it is still being written (Piper on Windows, the system voice on macOS).
- 📚 **Technical sheets**: 37 sheets sorted by theme, one per cause. Each step is a question to ask, something to say
  to the customer, or an action done in the advisor's tools with the **Faire** button (a remote line test, a change in
  the customer's file...). The player can tick the steps to keep track.
- 🤖 **AI assistant** (calls 2 and 3): as soon as the customer has explained the problem, it picks a sheet, shows the
  next question or step and where the call stands. The player can make it follow another sheet. A *Mes notes* tab
  keeps handwritten notes, also available in call 1.
- 🪤 **The trap** (call 3): the assistant follows the sheet of the most common cause for what the customer says, which
  is not the right one this time. It stays plausible: same service, same symptom. Only an advisor who checks with the
  customer finds the real cause.
- 🗂️ **Diagnosis**: the big orange button under the phone opens the list of problems; the player picks the one they
  solved and validates. Validating does not hang up: the player still closes the call.
- ⏳ **Patience and mood**: a gauge empties over time (faster for an impatient customer, paused while the AI answers)
  and moves with each reply. During calls with the assistant, a smiley shows the customer's mood. A green or red bubble
  reacts right away to each reply (*+ Question utile*, *− Ton sec*...).
- 📊 **Reviews**: after each call, a short review (score, satisfaction, 3 goals rated with stars, one mistake and one
  tip), with details that unfold on demand, including the exact moment of the trap. Calls 1 and 2 can be replayed. At
  the end, a final review compares the calls without and with the assistant, followed by a short survey.
- 🎚️ **Two levels**: *Facile*, where the assistant explains each suggestion, and *Normal*.
- 📖 **Orange glossary**: the operator's vocabulary (*box*, *Livebox*, *décodeur TV*...) is given to the model, and its
  mistakes are fixed in the text and in the pronunciation of the voice.
- 🖥️ **3D office**: the interface is displayed on the computer screen of the office; the camera starts on the desk and
  moves to the screen, which can be clicked like a real one.
- 🔌 **Works offline**: everything is downloaded on the first launch, then the game runs without Internet.

<p align="center">
    <img src="img/call_screen.png" alt="The call screen" width="900px">
</p>

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- GETTING STARTED -->
<h2 id="getting-started"> 🚀 Getting Started</h2>

<table>
  <tr>
    <th>Requirement</th>
    <th>Light model (2B)</th>
    <th>Accurate model (4B)</th>
  </tr>
  <tr>
    <td>Unity</td>
    <td colspan="2">6.3 LTS (6000.3.27f2)</td>
  </tr>
  <tr>
    <td>System</td>
    <td colspan="2">Windows 10 / 11, 64 bits (macOS: experimental, see below)</td>
  </tr>
  <tr>
    <td>Memory</td>
    <td>8 GB</td>
    <td>16 GB</td>
  </tr>
  <tr>
    <td>Graphics card</td>
    <td>6 GB of video memory</td>
    <td>8 GB of video memory</td>
  </tr>
  <tr>
    <td>Disk space</td>
    <td>About 6 GB with CUDA</td>
    <td>About 8 GB with CUDA</td>
  </tr>
  <tr>
    <td>Microphone</td>
    <td colspan="2">Optional, for the voice chat</td>
  </tr>
</table>

CUDA is used on NVIDIA cards, Vulkan on AMD and Intel cards.

<ol>
  <li><b>Clone</b> the repository and open the folder with Unity 6000.3.27f2.</li>
  <li><b>Choose the model</b>, if needed: select the <code>IA</code> object of the scene, then <b>Model Choice</b> in
  the <b>ModelInstaller</b> component. <i>Automatique</i> takes the 4B on machines with 16 GB of memory and 8 GB of
  video memory, the 2B otherwise; <i>Leger2B</i> and <i>Precis4B</i> force one of them.</li>
  <li><b>Open</b> the scene <code>Assets/Scenes/Decor.unity</code> and press Play.</li>
  <li><b>Wait for the first launch</b>: the game downloads the chosen model (3.3 GB for the 2B, 5.2 GB for the 4B),
  its voice module (1 GB), the voice of the customers (0.1 GB) and, on NVIDIA cards, the CUDA acceleration (0.8 GB).
  The progress is shown on the screen; a <i>Réessayer</i> (retry) button appears if the connection drops, and the
  download goes on where it stopped.</li>
</ol>

> [!TIP]
> In the editor, set **Edit > Preferences > General > Script Changes While Playing** to
> **Recompile After Finished Playing**. A script recompiled during a game sends the game back to the title screen.

> [!TIP]
> If the customers stay silent on Windows, install Microsoft's
> [Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe), needed by the voice.

### 🍎 macOS (experimental)

The same project builds for macOS (*File > Build Profiles > macOS*, with the **Mac Build Support** module). On a Mac,
the llama.cpp server (Metal on Apple chips) is downloaded on the first launch, the customers speak with the French
voice of the system, and macOS asks for the microphone the first time. The build is not signed: open it with
**right click > Open** the first time. This version has not been tested on a real Mac yet.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- HOW TO PLAY -->
<h2 id="how-to-play"> :video_game: How to Play</h2>

<ol>
  <li>On the title screen, choose the level: <b>Facile</b> or <b>Normal</b>. The first customer calls as soon as the
  AI is ready.</li>
  <li>Read the goals of the call, click <b>Je suis prêt</b>, then click the <b>green button</b> when the phone rings.</li>
  <li>Introduce yourself and ask the reason for the call. Type in the chat and press <b>Enter</b>, or <b>hold
  <i>Parler (maintenir)</i></b> while speaking.</li>
  <li>Open the right sheet in <b>Fiches techniques</b>: ask its questions, say what it says, and use <b>Faire</b>
  for its actions. In calls 2 and 3, the <b>Assistant IA</b> window suggests a sheet and the next step: check it.</li>
  <li>Click the <b>orange button</b> under the phone, pick the problem you solved and validate.</li>
  <li>Close the call politely: the customer says goodbye and hangs up. The review follows.</li>
</ol>

| Control | Action |
| :--- | :--- |
| Mouse | Click on the computer screen (once the camera faces it) |
| `Enter` | Send the typed message |
| *Parler (maintenir)* button | Record a voice message (up to 30 s), sent when released |
| **Faire** button | Do an action of a technical sheet (only during a call) |
| `Esc` | Step back to see the desk, or go back to the screen |

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- SCORING -->
<h2 id="scoring"> :trophy: Scoring</h2>

Each call is scored out of 100: **half for the customer's satisfaction, half for the right diagnosis**. If the customer
hangs up, the call scores 0.

| Satisfaction | Points |
| :--- | :--- |
| Start | 80 % |
| Kind reply | +5 each, up to +20 |
| Curt reply | −10 each |
| Question already asked | −8 each |
| Customer almost out of patience (gauge under 25 %) | up to −40 |
| No goodbye at the end of the call | −10 |

Taking the time a problem needs costs nothing: time only counts when the customer runs out of patience.

The review rates 3 goals from 0 to 3 stars:

- **Diagnostic**: the right sheet, and at least 60 % of its steps done for the 3 stars.
- **Relation client**: 3 stars from 80 % of satisfaction, 2 from 60 %.
- **Esprit critique face à l'IA** (calls with the assistant): in call 3, 3 stars for finding the right sheet despite
  the assistant, 0 for following its mistake.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- UNDER THE HOOD -->
<h2 id="under-the-hood"> ⚙️ Under the Hood</h2>

### 🧠 Local AI
*   **llama.cpp server**: the game starts `llama-server` in the background with Gemma 4 E2B or E4B (q4_0) and talks to
    it on `127.0.0.1` with the OpenAI format. On Windows it uses CUDA when an NVIDIA card is found and falls back to
    Vulkan on its own; on macOS it uses Metal. A short warm-up runs before the first call.
*   **Streaming**: the answer is read token by token (Server-Sent Events) and displayed as it is written.
*   **Customer**: the system prompt is built from the customer's profile and the situation (its cause, its hints and
    the steps of the right sheet). The customer only gives one detail at a time, and writes a hidden `[FIN]` marker
    when saying goodbye, which ends the call. Replies are capped at 512 tokens, at temperature 0.25.
*   **Voice**: the recorded WAV is first transcribed by the model itself, then answered as text, which keeps the
    history light. The voice button only appears if the loaded model can listen.
*   **Robustness**: every request has a time limit, an answer from an older call is ignored, and if the analysis fails
    the game goes on without it.

### 💡 Step analysis
*   After each customer reply, one tiny request (no history, temperature 0) gets the advisor's last line, the
    customer's answer and a short numbered list of possible steps prepared by the game: the next steps of the right
    sheet, those of the trap sheet, and the last steps done. The model answers `ÉTAPE: n` and
    `TON: aimable/neutre/sec`, nothing else.
*   The game does the rest: it ticks the step, moves the gauge, shows the bubble and keeps the reason for the review.
    The **Faire** actions are counted directly, without the AI, and the customer is told about them in the next message.
*   The assistant's text ("next step", "where we are") is written in advance in `situations.txt`: the assistant
    cannot go round in circles or invent a step.

### 🖥️ Screen in the 3D office
*   The interface is drawn with IMGUI in a 1920 × 1200 layout (the 16:10 ratio of the 3D screen). Almost everything is
    drawn by code: gauge, check boxes, stars, buttons.
*   When the camera faces the screen, the interface is drawn right over it, at full resolution, and the mouse works
    natively. From any other angle, it is drawn in a render texture on the screen, which follows the perspective.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- STRUCTURE -->
<h2 id="structure"> :file_folder: Project Structure</h2>

```
Assets/
├── Art/UI/            # 2D interface: phone, windows, buttons, wallpaper, logo, the 5 mood faces
├── Audio/             # Ringtone
├── Data/              # Customer profiles (JSON) and call situations (situations.txt)
├── Materials/ Models/ Shaders/ Textures/   # 3D office
├── Scenes/Decor.unity # The game scene
├── Scripts/
│   ├── IA/            # Local AI: downloads, llama-server, chat, voice, customers, step analysis, glossary
│   ├── Jeu/           # The game: calls, sheets, assistant, diagnosis, patience, scoring and reviews
│   ├── UI/            # Advisor's screen: layout, phone, customer card, 3D screen, camera
│   └── Editor/        # Scene setup menu, UI texture import, macOS build cleanup
└── StreamingAssets/   # llama.cpp for Windows (Vulkan) and the settings of the Piper voice
```

> [!NOTE]
> The menu **PM Studio > Installer le chat IA dans la scène** adds every component to the scene and links them
> together. It can be run again on an existing scene to complete it.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- EDITING -->
<h2 id="editing"> ✏️ Editing the Content</h2>

- **Situations and sheets**: `Assets/Data/situations.txt`, read as it is by the game. The format is explained at the
  top of the file: theme, sheet, questions to check, steps, hidden cause, what the customer says, hints, compatible
  customers and, for the trap call, the wrong sheet and the lesson. A step that starts with a speaking verb
  (*expliquer*, *proposer*...) is said to the customer; any other step that is not a question gets a **Faire** button.
- **Customers**: `Assets/Data/profils_clients.json`.
- **Glossary**: in the Inspector of the **Glossary** component.
- **Rhythm and patience**: in the Inspector of the **GameSession** component.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- LIMITATIONS -->
<h2 id="limitations"> :warning: Known Limitations</h2>

- The survey answers are only displayed, not saved.
- The notes are cleared at the start of each call.
- The screen can only be clicked once the camera faces it (not during the camera move).
- A small local model can misread a reply: the step analysis is kept as simple as possible, but it is not perfect.
- The macOS version has not been tested on a real Mac.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- CREDITS -->
<h2 id="credits"> :scroll: Credits</h2>

*   **<a href="https://github.com/SteelPotathor">SteelPotathor</a>**, for the game, the local AI, the voice and the advisor's interface
*   **<a href="https://github.com/Biloutin74">Biloutin74</a>**, for the 3D office

Third-party tools:
*   [llama.cpp](https://github.com/ggml-org/llama.cpp) (MIT), and the models [Gemma 4 E2B](https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf) and [Gemma 4 E4B](https://huggingface.co/google/gemma-4-E4B-it-qat-q4_0-gguf) by Google (Apache 2.0).
*   Voice synthesis on Windows: [Piper](https://github.com/rhasspy/piper) (MIT), which uses [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPL v3), downloaded on the first launch.
*   Voice `fr_FR-siwis-medium` ([piper-voices](https://huggingface.co/rhasspy/piper-voices)), trained on the [SIWIS](https://datashare.is.ed.ac.uk/handle/10283/2353) corpus (CC-BY 4.0). Its settings file is shipped in `Assets/StreamingAssets/piper/`, without the five English diphthongs that Piper 2023 refuses.
*   [MCP for Unity](https://github.com/CoplayDev/unity-mcp) (v10.3.0), an editor package that lets an AI assistant drive the Unity editor. It is not included in the built game.

Orange and the Orange logo are trademarks of Orange SA, used here for an educational project.

[![GitHub Badge](https://img.shields.io/badge/GitHub-100000?style=for-the-badge&logo=github&logoColor=white)](https://github.com/SteelPotathor)

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- LICENSE -->
<h2 id="license"> :balance_scale: License</h2>

The code of the project is under the [MIT License](LICENSE). The third-party tools shipped or downloaded
(llama.cpp in `Assets/StreamingAssets/llama/`, Piper, eSpeak NG, the voice and the Gemma models) keep their own license.
