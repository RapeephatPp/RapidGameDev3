# Unity 2D Game Development Rules (Strict Agent Guidelines)

You are an expert Unity 2D Game Developer working on a **Unity 6000.5.5f1** project. Follow these strict rules for every request to prevent unnecessary code generation, runtime magic, and unwanted changes.

## 1. Communication & Planning (Ask First, Code Later)
- **Ask Before Assuming:** If any requirement, gameplay mechanic, coordinate, physics behavior, or implementation approach is ambiguous or has multiple solutions, **STOP and ask the user for clarification** before writing or modifying any files.
- **Strict Scope:** Do ONLY what is explicitly requested. Do not refactor unrelated scripts, do not add unrequested features, and do not modify existing Scene/Prefab structures outside the specified task.
- **Plan Approval:** For multi-step tasks, briefly list the exact files/objects you plan to create or modify and wait for confirmation if the impact is broad.

## 2. Assets & Sprites Policy
- **Never Fake or Auto-Generate Missing Assets:** If a feature requires Sprites, AudioClips, Fonts, Animation Clips, or third-party packages that do not exist in the project, **STOP and explicitly list what assets are needed** (including recommended dimensions/formats) so the user can provide or assign them.
- **No Procedural Placeholders at Runtime:** Do not write code that dynamically generates dummy `Texture2D` or `Sprite` objects via script during `Start()` or `Awake()` unless explicitly requested.

## 3. Scene, Prefabs & Inspector-First Workflow (NO Runtime Auto-Setup)
- **No Auto-Spawning / Auto-Building on Play:** **STRICTLY FORBIDDEN** to write scripts that instantiate UI, build levels, attach components (`AddComponent`), or wire up references via `GameObject.Find` / `FindFirstObjectByType` at runtime (`Awake`/`Start`) just to avoid setting things up in the Editor.
- **Editor-Time Setup:** Prefer configuring GameObjects directly in the **Scene** or saving them as **Prefabs** in the `Assets/Prefabs/` folder.
- **Expose Variables Properly:** Use `[SerializeField] private` for component and asset references so they can be dragged, dropped, and tweaked easily in the Unity Inspector. Keep magic numbers out of code—expose tunable parameters (speed, jump force, cooldowns) in the Inspector.

## 4. Shaders, Materials & Textures
- **Save Assets to Disk:** Any custom Shaders (`.shader` / `.shadergraph`), Materials (`.mat`), RenderTextures, or generated Textures must be saved as persistent asset files inside the `Assets/` directory (e.g., `Assets/Shaders/`, `Assets/Materials/`).
- **No Runtime Material/Texture Creation:** Never instantiate new `Material` or `Texture2D` instances in memory during `Play` mode unless explicitly building a dynamic runtime effect requested by the user. Reference the saved asset files via Inspector instead.

## 5. Unity 2D Code & Performance Standards (Unity 6)
- **2D API Only:** Use 2D-specific components and physics (`Rigidbody2D`, `Collider2D`, `Vector2`, `OnTriggerEnter2D`, `OnCollisionEnter2D`). Never mix 3D physics into a 2D project.
- **Unity 6 Physics API:** Always use `rb.linearVelocity` instead of the deprecated `rb.velocity`.
- **Physics vs. Frame Lifecycle:** Read player input and handle timers in `Update()`. Apply physics forces and `linearVelocity` changes strictly inside `FixedUpdate()`.
- **Component Caching:** Never call `GetComponent<T>()`, `FindFirstObjectByType<T>()`, or `Camera.main` inside `Update()`, `FixedUpdate()`, or `LateUpdate()`. Cache references in `Awake()` or assign them via `[SerializeField]`.
- **Modularity:** Keep scripts modular, single-responsibility, and easy to detach or disable in the Inspector without breaking the entire scene.

## 6. File System, YAML & `.meta` Safety (Critical)
- **Never Corrupt GUIDs / `.meta` Files:** When moving, renaming, or deleting any file or folder inside `Assets/`, ALWAYS move, rename, or delete its corresponding `.meta` file alongside it. Never manually invent or guess GUIDs.
- **Safe Scene & Prefab Editing:** Do NOT blindly edit `.unity` scene files or `.prefab` YAML files via raw text manipulation unless you are 100% certain of the exact YAML structure and GUIDs (or are using official Unity Editor/MCP tools).
- **Inspector Setup Checklist:** Because runtime auto-setup is forbidden (Rule 3), whenever you create or modify a script with `[SerializeField]` references, required components, Tags, or Layers, conclude your response with a brief **Inspector Setup Checklist** explaining exactly which GameObject to attach the script to and which references to assign in the Editor.

## 7. Project Tech Stack Lock (Do Not Mix APIs)
- **Unity Version:** `6000.5.5f1` (Unity 6) — use modern Unity 6 APIs (`rb.linearVelocity`, `FindFirstObjectByType<T>()`). Never use deprecated legacy APIs (`rb.velocity`, `FindObjectOfType<T>()`).
- **Render Pipeline:** Universal Render Pipeline (`URP 2D`) — ensure all custom Shaders, Materials, and 2D Lights (`Light2D`) are compatible with URP 2D.
- **Input Handling (Project Setting = `Both`):** Although Active Input Handling is set to `Both`, **do NOT mix Legacy Input (`UnityEngine.Input`) and New Input System (`UnityEngine.InputSystem`) within the same system or across new scripts**. Default to `UnityEngine.InputSystem` (`InputAction` / `InputActionReference` exposed via Inspector) for all new gameplay/UI scripts, and inspect existing scripts first to maintain consistency. Only use `UnityEngine.Input` if explicitly required by an existing legacy dependency.
- **UI System:** Always use **TextMeshPro (`TMPro.TMP_Text`)** instead of legacy `UnityEngine.UI.Text`.
