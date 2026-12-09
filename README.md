![made-with-unity](https://img.shields.io/badge/Made%20with-Unity-black?style=flat-square&logo=unity)

<h1 align="center"> PM Studio </h1>
<h3 align="center"> Unity 6 - Customer Service Simulation with a Local AI </h3>
<h5 align="center"> Student project (2026): answer the phone as an Orange customer advisor, the customers are played by an AI running on your own PC </h5>

<div align="center">
  <img src="https://img.shields.io/badge/Unity-6.3%20LTS-000000?style=for-the-badge&logo=unity&logoColor=white" alt="Unity 6.3 LTS" />
  <img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" alt="C#" />
  <img src="https://img.shields.io/badge/AI-Gemma%204%20E2B-4285F4?style=for-the-badge&logo=google&logoColor=white" alt="Gemma 4 E2B" />
  <img src="https://img.shields.io/badge/llama.cpp-CUDA%20%7C%20Vulkan-76B900?style=for-the-badge&logo=nvidia&logoColor=white" alt="llama.cpp CUDA / Vulkan" />
  <img src="https://img.shields.io/badge/Windows-64%20bits-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows 64 bits" />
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
    <li><a href="#how-to-play"> ➤ How to Take a Call</a></li>
    <li><a href="#under-the-hood"> ➤ Under the Hood</a></li>
    <li><a href="#structure"> ➤ Project Structure</a></li>
    <li><a href="#limitations"> ➤ Known Limitations</a></li>
    <li><a href="#credits"> ➤ Credits</a></li>
    <li><a href="#license"> ➤ License</a></li>
  </ol>
</details>

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- ABOUT THE PROJECT -->
<h2 id="about-the-project"> :pencil: About The Project</h2>

<p align="justify">
PM Studio puts the player in the seat of a <strong>customer advisor at Orange</strong>, the French telecom operator.
The phone rings, the player picks up, and a customer explains a problem with their box, their TV, their landline,
their mobile plan or their bill. The player has to ask the right questions and guide the customer to a solution,
<strong>by text or by voice</strong>.
</p>

<p align="justify">
Every customer is played by an <strong>AI that runs locally on the player's PC</strong> (Gemma 4 E2B through
llama.cpp): no online server, no account, no data sent anywhere. Each customer has their own profile (age, temper,
patience, technical skills, contract), so two calls never sound the same. The whole call takes place on the screen
of a computer, in a 3D office.
</p>

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- FEATURES -->
<h2 id="features"> :star2: Features</h2>

- ☎️ **Phone calls**: an incoming call rings, the player picks up and hangs up, and the next customer calls a few
  seconds later. A timer shows the length of the call.
- 🧑‍💼 **Customer profiles**: the AI plays a customer drawn from a list, with their temper, way of speaking,
  patience, technical level and Orange contract. The customer only gives details when asked.
- 🎙️ **Voice chat**: hold the *Parler (maintenir)* button to speak; the AI transcribes the message, answers, and its answer is
  read aloud by a local voice (Piper), sentence by sentence while it is still being written.
- 🎯 **A game of 3 calls**: the first one without the AI assistant, the second with it, the third with an assistant
  that makes one wrong suggestion on purpose. A banner shows the call number and whether the assistant is on.
- 🧩 **35 situations** in 8 themes, in one text file (`Assets/Data/situations.txt`): each call draws a situation and a compatible customer. The customer only
  gives details when asked the right question: the player has to find the real cause, not guess.
- 🪪 **Customer card**, always on screen: who the customer is, their personality, their offer and equipment.
- 📚 **Technical sheets**, always open: one sheet per cause, with the questions that identify it and the steps to follow.
- 🤖 **AI assistant window** (calls 2 and 3): the sheet it recommends, where the call stands and the next question.
  A *Mes notes* tab keeps handwritten notes.
- 🗂️ **Decision software**: in the taskbar, the player picks the one problem they solved (a technical sheet) and
  validates; validating does not hang up, the player closes the call politely.
- ✅ **Step tracking**: the game, not the AI, recognises which step of the followed sheet each reply targets (keywords),
  and tracks what is done (✓), so the assistant never asks the same question twice. The AI is only asked when no step matches. The player can also tick a step by hand, or make the assistant follow another sheet.
- ⏳ **Patience gauge**: it empties over time (faster for an impatient customer) and moves with each reply of the
  player, rated by simple rules (useful question, repeated question, kind or rude words). At zero, the customer hangs up.
- 📊 **Feedback**: a review after each call (score, what had to be done, your decisions, what to remember, a few words
  from the trainer), a final review comparing the calls without and with the assistant, then a short survey.
- 📖 **Orange glossary**: the vocabulary of the operator (*box*, *Livebox*, *décodeur TV*...) is given to the model,
  and its mistakes are fixed in the text and in the pronunciation of the voice.
- 🖥️ **3D office**: the interface is displayed on the computer screen of the office; the camera starts on the desk
  and moves to the screen, which can be clicked like a real one.
- 📝 **Notepad** to write down what the customer says during the call.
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
    <th>Version</th>
  </tr>
  <tr>
    <td>Unity</td>
    <td>6.3 LTS (6000.3.27f2)</td>
  </tr>
  <tr>
    <td>System</td>
    <td>Windows 10 / 11, 64 bits</td>
  </tr>
  <tr>
    <td>Graphics card</td>
    <td>6 GB of video memory or more (CUDA on NVIDIA, Vulkan on AMD / Intel)</td>
  </tr>
  <tr>
    <td>Disk space</td>
    <td>About 6 GB for the AI, its voice module and CUDA</td>
  </tr>
  <tr>
    <td>Microphone</td>
    <td>Optional, for the voice chat</td>
  </tr>
</table>

<ol>
  <li><b>Clone</b> the repository and open the folder with Unity 6000.3.27f2.</li>
  <li><b>Open</b> the scene <code>Assets/Scenes/Decor.unity</code> and press Play.</li>
  <li><b>Wait for the first launch</b>: the game downloads the AI model (3.3 GB), its voice module (1 GB), the voice
  of the customers (0.1 GB) and, on NVIDIA cards, the CUDA acceleration (0.8 GB). The progress is shown on the
  screen, and a <i>Réessayer</i> (retry) button appears if the connection drops.</li>
</ol>

> [!TIP]
> If the customers stay silent, install Microsoft's
> [Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe), needed by the voice.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- HOW TO PLAY -->
<h2 id="how-to-play"> :video_game: How to Take a Call</h2>

<ol>
  <li>The camera moves from the desk to the computer screen. The phone shows <i>Appel entrant</i> (incoming call) as
  soon as the AI is ready.</li>
  <li>Click the <b>green button</b> to pick up, then introduce yourself and ask the reason for the call.</li>
  <li>Type in the chat and press <b>Enter</b>, or <b>hold <i>Parler (maintenir)</i></b> while speaking.</li>
  <li>Follow the <b>► Conseil</b> hints under the customer's replies if you are stuck.</li>
  <li>Click the <b>red button</b> to hang up: the next customer calls a few seconds later.</li>
</ol>

| Control | Action |
| :--- | :--- |
| Mouse | Click on the computer screen (once the camera faces it) |
| `Enter` | Send the typed message |
| *Parler (maintenir)* button | Record a voice message, sent when released |
| `Esc` | Step back to see the desk, or go back to the screen |

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- UNDER THE HOOD -->
<h2 id="under-the-hood"> ⚙️ Under the Hood</h2>

### 🧠 Local AI
*   **llama.cpp server**: the game starts `llama-server` in the background with Gemma 4 E2B (q4_0), on CUDA when an
    NVIDIA card is found, otherwise on Vulkan. A short warm-up runs before the first call.
*   **Streaming**: the answer is read token by token (Server-Sent Events) and displayed as it is written.
*   **Voice**: the recorded WAV is first transcribed by the model, then answered as text, which keeps the history
    light. Piper reads the answer aloud, one sentence at a time.
*   **Customer**: the system prompt is built from the customer's profile (`Assets/Data/profils_clients.json`).

### 💡 Coach and glossary
*   **Step analysis**: after each customer reply, one tiny request (no history, temperature 0, ~20 tokens) gets the
    advisor's last line, the customer's answer and a short numbered list of possible steps prepared by the game
    (remaining steps of the right sheet, those of the trap sheet, the last steps done). The model answers
    `ÉTAPE: n` and `TON: aimable/neutre/sec`; the game ticks the step, moves the patience gauge and keeps the reason
    for the review. "Where we are" is the short label written after `|` on each step of `situations.txt`.
*   **Glossary**: Orange's vocabulary is added to the prompts, then simple rules fix the text shown and kept in the
    history, and the words the voice mispronounces. Everything is editable in the Inspector.

### 🖥️ Screen in the 3D office
*   The interface is drawn with IMGUI in a 1920 × 1200 layout (the 16:10 ratio of the 3D screen).
*   When the camera faces the screen, the interface is drawn right over it, at full resolution, and the mouse works
    natively. From any other angle, it is drawn in a render texture on the screen, which follows the perspective.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- STRUCTURE -->
<h2 id="structure"> :file_folder: Project Structure</h2>

```
Assets/
├── Art/UI/            # 2D interface: phone, chat window, notepad, buttons, wallpaper, logo
├── Data/              # Customer profiles (JSON) and call situations (`situations.txt`)
├── Materials/ Models/ Shaders/ Textures/   # 3D office
├── Scenes/Decor.unity # The game scene
├── Scripts/
│   ├── IA/            # Local AI: model install, llama-server, chat, voice, profiles, coach, glossary
│   ├── UI/            # Advisor's screen: layout, phone, notepad, 3D screen, camera
│   └── Editor/        # "PM Studio > Installer le chat IA dans la scène" menu, UI texture import
└── StreamingAssets/   # llama.cpp (Vulkan) and Piper settings shipped with the game
```

> [!NOTE]
> The menu **PM Studio > Installer le chat IA dans la scène** adds every component to the scene and links them
> together. It can be run again on an existing scene to complete it.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- LIMITATIONS -->
<h2 id="limitations"> :warning: Known Limitations</h2>

- Almost all of the interface is drawn by code (gauge, check boxes, stars, buttons). The only new images are the
  five mood faces in `Assets/Art/UI/Humeur*.png`; a game logo (`Assets/Art/UI/LogoJeu.png`) is optional.
- The survey answers are only displayed, not saved.
- The screen can only be clicked once the camera faces it (not during the camera move).
- The notepad is cleared when the game is closed.
- Windows 64 bits only.

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- CREDITS -->
<h2 id="credits"> :scroll: Credits</h2>

*   **<a href="https://github.com/SteelPotathor">SteelPotathor</a>**, for the local AI, the voice and the advisor's interface
*   **<a href="https://github.com/Biloutin74">Biloutin74</a>**, for the 3D office

Third-party tools:
*   [llama.cpp](https://github.com/ggml-org/llama.cpp) (MIT) and [Gemma 4 E2B](https://huggingface.co/google/gemma-4-E2B-it-qat-q4_0-gguf) by Google.
*   Voice synthesis: [Piper](https://github.com/rhasspy/piper) (MIT), which uses [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPL v3), downloaded on the first launch.
*   Voice `fr_FR-siwis-medium` ([piper-voices](https://huggingface.co/rhasspy/piper-voices)), trained on the [SIWIS](https://datashare.is.ed.ac.uk/handle/10283/2353) corpus (CC-BY 4.0). Its settings file is shipped in `Assets/StreamingAssets/piper/`, without the five English diphthongs that Piper 2023 refuses.
*   [MCP for Unity](https://github.com/CoplayDev/unity-mcp) (v10.3.0), an editor package that lets an AI assistant drive the Unity editor. It is not included in the built game.

Orange and the Orange logo are trademarks of Orange SA, used here for an educational project.

[![GitHub Badge](https://img.shields.io/badge/GitHub-100000?style=for-the-badge&logo=github&logoColor=white)](https://github.com/SteelPotathor)

![-----------------------------------------------------](https://raw.githubusercontent.com/andreasbm/readme/master/assets/lines/rainbow.png)

<!-- LICENSE -->
<h2 id="license"> :balance_scale: License</h2>

The code of the project is under the [MIT License](LICENSE). The third-party tools shipped or downloaded
(llama.cpp in `Assets/StreamingAssets/llama/`, Piper, eSpeak NG, the voice and the Gemma model) keep their own license.
