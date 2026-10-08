using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Owns the cinematic camera, presentation and reversible player lock.</summary>
[DefaultExecutionOrder(100)]
public sealed class BossCinematics : MonoBehaviour
{
    public struct Key
    {
        public float t;
        public Vector3 pos, look;
        public float fov;
        public bool cut;
        public Transform focus, anchor;
        public Vector3 focusOffset, anchorOffset;
        public Key(float t, Vector3 pos, Vector3 look, float fov)
        { this.t = t; this.pos = pos; this.look = look; this.fov = fov; cut = false;
            focus = anchor = null; focusOffset = anchorOffset = Vector3.zero; }
    }
    public static bool Playing { get; private set; }
    /// <summary>Set by a held skip input; the shot loop ends and story waits fast-forward.</summary>
    public static bool Skipping { get; private set; }
    public static float HudAlpha { get; private set; } = 1f;
    public static float Elapsed { get; private set; }
    private static WardenBody colourCore;
    private static Transform violetCore;
    private static BossCinematics runner;
    private CinemachineCamera cam;
    private CinemachineBrain brain;
    private CinemachineBlendDefinition oldBlend;
    private Transform owner;
    private PlayerState state;
    private PlayerLocomotion loco;
    private CharacterController capsule;
    private bool wasRooted, wasInvuln, capsuleEnabled, locoEnabled, ownsPlayer;
    private float oldScale, bars, blackTarget;
    private Image top, bottom, black, flash;
    private float flashRemaining, flashLength, skipHold;
    private Text hint;
    private RectTransform ui;
    private PlayerHud[] huds;

    private static BossCinematics Runner()
    {
        if (runner != null) return runner;
        var go = new GameObject("BossCinematics");
        runner = go.AddComponent<BossCinematics>();
        runner.cam = go.AddComponent<CinemachineCamera>();
        runner.cam.Priority = 0; runner.cam.enabled = false;
        runner.BuildUi(); return runner;
    }
    public static void Play(Transform boss, float scale, Key[] keys, (float t, System.Action act)[] beats = null,
        float blendIn = 0.6f, float blendOut = 0.9f, float slowMo = 1f)
        => StartShot(boss, scale, keys, beats, blendIn, blendOut, slowMo, false);
    public static void PlayWorld(Transform owner, Key[] keys, float blendIn = 0.5f, float blendOut = 0.8f)
        => StartShot(owner, 1f, keys, null, blendIn, blendOut, 1f, true);
    private static void StartShot(Transform owner, float scale, Key[] keys,
        (float t, System.Action act)[] beats, float blendIn, float blendOut, float slowMo, bool world)
    {
        if (owner == null || keys == null || keys.Length == 0) return;
        var r = Runner(); r.StopAllCoroutines(); r.Restore();
        r.StartCoroutine(r.Run(owner, scale, keys, beats, blendIn, blendOut, slowMo, world));
    }
    public static void Cancel(Transform owner)
    {
        // A cancelled sequence is done fast-forwarding even if Restore already ran.
        Skipping = false;
        if (runner == null || runner.owner != owner) return;
        runner.StopAllCoroutines(); runner.Restore(); runner.bars = 0f; runner.PaintUi();
    }
    public static void Black(float amount) { if (runner != null) runner.blackTarget = Mathf.Clamp01(amount); }
    public static void Flash(float seconds = 0.1f)
    { if (runner != null) runner.flashRemaining = runner.flashLength = Mathf.Max(0.02f, seconds); }
    public static void CoreColours(WardenBody crimson, Transform violet) { colourCore = crimson; violetCore = violet; }
    private IEnumerator Run(Transform host, float s, Key[] keys, (float t, System.Action act)[] beats,
        float blendIn, float blendOut, float slowMo, bool world)
    {
        owner = host; Playing = true; Skipping = false; skipHold = 0f; Elapsed = 0f; blackTarget = 0f;
        hint.text = "HOLD SPACE / START — SKIP";
        brain = FindFirstObjectByType<CinemachineBrain>(); oldBlend = brain != null ? brain.DefaultBlend : default;
        if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendIn);
        loco = FindFirstObjectByType<PlayerLocomotion>();
        huds = FindObjectsByType<PlayerHud>(FindObjectsSortMode.None);
        state = loco != null ? loco.GetComponent<PlayerState>() : null;
        capsule = loco != null ? loco.GetComponent<CharacterController>() : null;
        wasRooted = state != null && state.IsRooted; wasInvuln = state != null && state.IsInvulnerable;
        locoEnabled = loco != null && loco.enabled; capsuleEnabled = capsule != null && capsule.enabled;
        ownsPlayer = true;
        if (state != null) { state.IsRooted = true; state.IsInvulnerable = true; }
        if (loco != null) loco.enabled = false;
        // Scripted walking/lifting owns position: no gravity or root-motion double write.
        if (capsule != null) capsule.enabled = false;
        oldScale = Time.timeScale; if (slowMo < 1f) Time.timeScale = slowMo;
        var origin = host.position; var rotation = Quaternion.Euler(0f, host.eulerAngles.y, 0f);
        Vector3 W(Vector3 local) => world ? local : origin + rotation * (local * s);
        Place(keys, 0f, W); cam.enabled = true; cam.Priority = 900;
        var fired = new bool[beats?.Length ?? 0]; var end = keys[keys.Length - 1].t;
        while (Elapsed < end && host != null && !Skipping)
        {
            Elapsed += Time.unscaledDeltaTime; Place(keys, Elapsed, W);
            if (beats != null)
                for (var i = 0; i < beats.Length; i++)
                    if (!fired[i] && Elapsed >= beats[i].t) { fired[i] = true; beats[i].act?.Invoke(); }
            yield return null;
        }
        if (loco != null && host != null) loco.GetComponent<PlayerCameraController>()?.ReturnFromCinematic(host.position);
        if (Skipping) blendOut = 0.2f;
        if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendOut);
        cam.Priority = 0;
        // Input stays locked throughout the blend behind the protagonist.
        var t = 0f; while (t < blendOut) { t += Time.unscaledDeltaTime; yield return null; }
        Restore();
    }
    private void Restore()
    {
        if (ownsPlayer)
        {
            if (state != null) { state.IsRooted = wasRooted; state.IsInvulnerable = wasInvuln; }
            if (capsule != null) capsule.enabled = capsuleEnabled;
            if (loco != null) { loco.enabled = locoEnabled; loco.ResumeVerticalMotion(0f); }
            Time.timeScale = oldScale;
        }
        ownsPlayer = false;
        if (brain != null) brain.DefaultBlend = oldBlend;
        if (cam != null) { cam.Priority = 0; cam.enabled = false; }
        if (hint != null) hint.text = "";
        blackTarget = 0f; Shader.SetGlobalFloat("_WardenAftermath", 0f);
        flashRemaining = 0f;
        colourCore = null; violetCore = null;
        Playing = false; skipHold = 0f; owner = null; HudAlpha = 1f;
        GameHud.CinematicAlpha(1f);
        if (huds != null) foreach (var hud in huds) if (hud != null) hud.CinematicAlpha(1f);
    }
    private void Place(Key[] keys, float t, System.Func<Vector3, Vector3> world)
    {
        var i = 0; while (i < keys.Length - 1 && keys[i + 1].t <= t) i++;
        var a = keys[i]; var b = keys[Mathf.Min(i + 1, keys.Length - 1)];
        var k = b.t > a.t ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a.t) / (b.t - a.t))) : 1f;
        // Different shot setups cut; nearby keys describe a dolly. Never fly a
        // close-up camera across sixty metres of architecture between edits.
        if (b.cut) k = 0f;
        Vector3 Position(Key key) => key.anchor != null ? key.anchor.position + key.anchorOffset : world(key.pos);
        Vector3 Look(Key key) => key.focus != null ? key.focus.position + key.focusOffset : world(key.look);
        transform.position = Vector3.Lerp(Position(a), Position(b), k);
        var dir = Vector3.Lerp(Look(a), Look(b), k) - transform.position;
        if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var lens = cam.Lens; lens.FieldOfView = Mathf.Lerp(a.fov, b.fov, k); cam.Lens = lens;
    }
    private void Update()
    {
        if (Playing && !Skipping)
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            var held = (kb != null && (kb.spaceKey.isPressed || kb.enterKey.isPressed))
                    || (gp != null && (gp.startButton.isPressed || gp.buttonSouth.isPressed));
            skipHold = held ? skipHold + Time.unscaledDeltaTime : 0f;
            if (skipHold >= 0.5f) { Skipping = true; if (hint != null) hint.text = ""; }
        }
        bars = Mathf.MoveTowards(bars, Playing ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
        HudAlpha = 1f - bars; GameHud.CinematicAlpha(HudAlpha);
        if (huds != null) foreach (var hud in huds) if (hud != null) hud.CinematicAlpha(HudAlpha);
        PaintUi();
    }
    private void LateUpdate()
    {
        var main = Camera.main;
        if (colourCore == null || main == null) return;
        Vector4 Mask(Vector3 p, float radius)
        {
            var centre = main.WorldToViewportPoint(p);
            var edge = main.WorldToViewportPoint(p + main.transform.up * radius);
            return centre.z > 0f ? new Vector4(centre.x, centre.y, Mathf.Abs(edge.y - centre.y), (float)Screen.width / Screen.height) : Vector4.zero;
        }
        Shader.SetGlobalVector("_WardenCrimsonCore", Mask(colourCore.CorePosition, 0.48f));
        Shader.SetGlobalVector("_WardenVioletCore", violetCore != null ? Mask(violetCore.position + violetCore.forward * 0.13f, 0.3f) : Vector4.zero);
    }
    private void PaintUi()
    {
        if (ui == null) return;
        var h = Mathf.Max(0f, (Screen.height - Screen.width / 2.39f) * 0.5f) * bars;
        top.rectTransform.sizeDelta = bottom.rectTransform.sizeDelta = new Vector2(0f, h);
        var c = black.color; c.a = Mathf.MoveTowards(c.a, blackTarget, Time.unscaledDeltaTime * 3f); black.color = c;
        flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
        flash.color = new Color(1f, 1f, 1f, flashRemaining / Mathf.Max(0.02f, flashLength));
        hint.rectTransform.anchoredPosition = new Vector2(0f, h + 34f);
    }
    private void BuildUi()
    {
        var go = new GameObject("Warden Cinema Overlay", typeof(RectTransform), typeof(Canvas)); go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
        ui = (RectTransform)go.transform;
        top = Panel("Top letterbox", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f));
        bottom = Panel("Bottom letterbox", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f));
        hint = Caption("Skip hint", 22, TextAnchor.LowerCenter);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f); hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        black = Panel("Cut to black", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)); black.color = Color.clear;
        flash = Panel("Core fracture flash", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)); flash.color = Color.clear;
    }
    private Image Panel(string name, Vector2 min, Vector2 max, Vector2 pivot)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(ui, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot; rt.sizeDelta = Vector2.zero;
        var img = go.GetComponent<Image>(); img.color = Color.black; img.raycastTarget = false; return img;
    }
    private Text Caption(string name, int size, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(ui, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = new Vector2(-100f, 100f);
        var text = go.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size; text.alignment = alignment; text.color = new Color(0.94f, 0.9f, 0.8f); text.raycastTarget = false;
        go.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f); return text;
    }
    private void OnDisable() => Restore();
    private void OnDestroy() { Restore(); if (runner == this) runner = null; }
}
