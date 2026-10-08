using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Generic DirectInput pads (DragonRise 0079:0006 and similar non-XInput
/// controllers) have no XInput driver, so the Input System's HID fallback
/// registers them as a <see cref="Joystick"/>, not a <see cref="Gamepad"/>. Every
/// <c>&lt;Gamepad&gt;/…</c> binding and <c>Gamepad.current</c> read in the game
/// ignored them; only Move's <c>&lt;Joystick&gt;/stick</c> matched, so the left
/// stick was the one control that worked.
///
/// This bridge mirrors each such joystick into a virtual Gamepad. Gameplay,
/// menus and the UI module see a normal pad and need no per-script changes.
/// It boots itself (no scene wiring) and survives scene loads.
///
/// Button numbering differs between generic pads. The default map is the
/// common DragonRise / PS-style layout. Hold SELECT + START for 2 s (or press
/// F9) to run the remap wizard. The result is saved per VID/PID in PlayerPrefs.
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class JoystickGamepadBridge : MonoBehaviour
{
    // Logical gamepad buttons the map assigns, in wizard order.
    private static readonly GamepadButton[] Targets =
    {
        GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North,
        GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
        GamepadButton.LeftTrigger, GamepadButton.RightTrigger,
        GamepadButton.Select, GamepadButton.Start,
        GamepadButton.LeftStick, GamepadButton.RightStick,
    };

    private static readonly string[] TargetPrompts =
    {
        "BOTTOM face button  (A / Cross) - jump",
        "RIGHT face button  (B / Circle) - dodge / back",
        "LEFT face button  (X / Square) - flask",
        "TOP face button  (Y / Triangle) - interact",
        "LEFT BUMPER  (LB / L1) - weapon art",
        "RIGHT BUMPER  (RB / R1) - technique",
        "LEFT TRIGGER  (LT / L2) - modifier",
        "RIGHT TRIGGER  (RT / R2) - attack",
        "SELECT / BACK / SHARE - items",
        "START / OPTIONS - pause",
        "LEFT STICK CLICK  (L3) - sprint",
        "RIGHT STICK CLICK  (R3) - lock on",
    };

    // Common DragonRise / PS-style DirectInput order (1-based HID buttons):
    // 1 Triangle, 2 Circle, 3 Cross, 4 Square, 5 L1, 6 R1, 7 L2, 8 R2,
    // 9 Select, 10 Start, 11 L3, 12 R3. Right stick = Z (x) / Rz (y).
    private static readonly int[] DefaultButtons = { 3, 2, 4, 1, 5, 6, 7, 8, 9, 10, 11, 12 };

    private static readonly string[] AxisCandidates = { "z", "rz", "rx", "ry", "slider", "dial" };

    private const float StickDeadzone = 0.12f;
    private const float ComboHold = 2f;
    private const float WizardSkip = 8f;
    private const string PrefsPrefix = "JoystickMap.";

    [System.Serializable]
    private sealed class Map
    {
        public int[] buttons = (int[])DefaultButtons.Clone();
        public string rightX = "z";
        public string rightY = "rz";
        public bool invertRightX;
        public bool invertRightY = true; // HID Rz grows downward; Gamepad up is +1
    }

    private sealed class Link
    {
        public Joystick joy;
        public Gamepad pad;
        public string key;
        public Map map;
        public readonly Dictionary<int, ButtonControl> buttons = new Dictionary<int, ButtonControl>();
        public DpadControl hat;
        public AxisControl rightX, rightY;
        public GamepadState last;
        public bool sent;
        public float comboHeld;
    }

    private static JoystickGamepadBridge instance;
    private readonly List<Link> links = new List<Link>();

    // Remap wizard.
    private Link wizard;
    private int wizardStep;
    private float wizardStepTime;
    private Map wizardMap;
    private readonly HashSet<int> wizardHeld = new HashSet<int>();
    private readonly Dictionary<string, float> wizardRest = new Dictionary<string, float>();
    private string hint;
    private float hintUntil;

    /// <summary>True while the remap wizard owns the pad (virtual pad reads neutral).</summary>
    public static bool Remapping => instance != null && instance.wizard != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("JoystickGamepadBridge");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        instance = go.AddComponent<JoystickGamepadBridge>();
    }

    private void OnEnable()
    {
        InputSystem.onDeviceChange += OnDeviceChange;
        InputSystem.onBeforeUpdate += Pump;
        foreach (var d in InputSystem.devices)
            if (d is Joystick j) Attach(j);
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onBeforeUpdate -= Pump;
        for (var i = links.Count - 1; i >= 0; i--) Detach(links[i]);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (!(device is Joystick joy)) return;
        switch (change)
        {
            case InputDeviceChange.Added:
            case InputDeviceChange.Reconnected:
            case InputDeviceChange.Enabled:
                Attach(joy);
                break;
            case InputDeviceChange.Removed:
            case InputDeviceChange.Disconnected:
            case InputDeviceChange.Disabled:
                var link = Find(joy);
                if (link != null) Detach(link);
                break;
        }
    }

    private Link Find(Joystick joy)
    {
        foreach (var l in links) if (l.joy == joy) return l;
        return null;
    }

    private void Attach(Joystick joy)
    {
        if (joy == null || !joy.added || Find(joy) != null) return;
        var link = new Link { joy = joy, key = DeviceKey(joy) };
        link.map = LoadMap(link.key, out var saved);
        Resolve(link);
        link.pad = InputSystem.AddDevice<Gamepad>("Bridged " + (string.IsNullOrEmpty(joy.displayName) ? "Controller" : joy.displayName.Trim()));
        links.Add(link);

        var controls = new List<string>();
        foreach (var c in joy.allControls)
            if (c.parent == joy) controls.Add(c.name);
        Debug.Log($"[JoystickGamepadBridge] Generic controller '{joy.displayName}' ({link.key}) bridged to a virtual Gamepad " +
                  $"({(saved ? "saved" : "default")} map). Controls: {string.Join(", ", controls)}. Hold SELECT+START 2s or press F9 to remap.");
        if (!saved)
            Hint("Controller connected - hold SELECT + START (or press F9) to set up its buttons", 7f);
    }

    private void Detach(Link link)
    {
        if (wizard == link) wizard = null;
        links.Remove(link);
        if (link.pad != null && link.pad.added) InputSystem.RemoveDevice(link.pad);
    }

    private static void Resolve(Link link)
    {
        link.buttons.Clear();
        foreach (var c in link.joy.allControls)
        {
            if (!(c is ButtonControl b) || c.parent != link.joy || c is DpadControl) continue;
            var n = ButtonNumber(c.name);
            if (n > 0 && !link.buttons.ContainsKey(n)) link.buttons[n] = b;
        }
        link.hat = link.joy.TryGetChildControl<DpadControl>("hat");
        link.rightX = Axis(link.joy, link.map.rightX);
        link.rightY = Axis(link.joy, link.map.rightY);
    }

    private static AxisControl Axis(Joystick joy, string name) =>
        string.IsNullOrEmpty(name) ? null : joy.TryGetChildControl<AxisControl>(name);

    // HID fallback names button usage 1 "trigger" and the rest "button<N>".
    private static int ButtonNumber(string name)
    {
        if (name == "trigger") return 1;
        if (name.StartsWith("button") && int.TryParse(name.Substring(6), out var n)) return n;
        return 0;
    }

    private static string DeviceKey(InputDevice d)
    {
        var caps = d.description.capabilities ?? "";
        var vid = Regex.Match(caps, "\"vendorId\"\\s*:\\s*(\\d+)");
        var pid = Regex.Match(caps, "\"productId\"\\s*:\\s*(\\d+)");
        if (vid.Success && pid.Success)
            return $"{int.Parse(vid.Groups[1].Value):X4}:{int.Parse(pid.Groups[1].Value):X4}";
        return string.IsNullOrEmpty(d.description.product) ? "generic" : d.description.product.Trim();
    }

    private static Map LoadMap(string key, out bool saved)
    {
        saved = false;
        var json = PlayerPrefs.GetString(PrefsPrefix + key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var m = JsonUtility.FromJson<Map>(json);
                if (m != null && m.buttons != null && m.buttons.Length == Targets.Length)
                {
                    saved = true;
                    return m;
                }
            }
            catch (System.Exception) { }
        }
        return new Map();
    }

    private bool Pressed(Link link, int hidButton) =>
        hidButton > 0 && link.buttons.TryGetValue(hidButton, out var b) && b.isPressed;

    // Runs before each input update. State read here is from the previous update, and the
    // queued event lands in this one: a single update of latency.
    private void Pump()
    {
        for (var i = links.Count - 1; i >= 0; i--)
        {
            var link = links[i];
            if (link.joy == null || !link.joy.added || link.pad == null || !link.pad.added)
            {
                Detach(link);
                continue;
            }
            var state = wizard != null ? default : Read(link);
            if (!link.sent || !Same(state, link.last))
            {
                InputSystem.QueueStateEvent(link.pad, state);
                link.last = state;
                link.sent = true;
            }
        }
    }

    private GamepadState Read(Link link)
    {
        var map = link.map;
        var s = new GamepadState
        {
            leftStick = Dead(link.joy.stick != null ? link.joy.stick.ReadValue() : Vector2.zero),
        };

        var rx = link.rightX != null ? link.rightX.ReadValue() : 0f;
        var ry = link.rightY != null ? link.rightY.ReadValue() : 0f;
        if (map.invertRightX) rx = -rx;
        if (map.invertRightY) ry = -ry;
        s.rightStick = Dead(new Vector2(rx, ry));

        for (var t = 0; t < Targets.Length; t++)
        {
            var on = Pressed(link, map.buttons[t]);
            if (!on) continue;
            if (Targets[t] == GamepadButton.LeftTrigger) s.leftTrigger = 1f;
            else if (Targets[t] == GamepadButton.RightTrigger) s.rightTrigger = 1f;
            else s = s.WithButton(Targets[t]);
        }

        if (link.hat != null)
        {
            if (link.hat.up.isPressed) s = s.WithButton(GamepadButton.DpadUp);
            if (link.hat.down.isPressed) s = s.WithButton(GamepadButton.DpadDown);
            if (link.hat.left.isPressed) s = s.WithButton(GamepadButton.DpadLeft);
            if (link.hat.right.isPressed) s = s.WithButton(GamepadButton.DpadRight);
        }
        return s;
    }

    private static Vector2 Dead(Vector2 v)
    {
        var m = v.magnitude;
        if (m < StickDeadzone) return Vector2.zero;
        return v / m * Mathf.Min(1f, (m - StickDeadzone) / (1f - StickDeadzone));
    }

    private static bool Same(GamepadState a, GamepadState b) =>
        a.buttons == b.buttons && a.leftStick == b.leftStick && a.rightStick == b.rightStick &&
        a.leftTrigger == b.leftTrigger && a.rightTrigger == b.rightTrigger;

    private void Update()
    {
        if (wizard != null)
        {
            TickWizard();
            return;
        }

        var f9 = Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
        foreach (var link in links)
        {
            // Raw HID read, so the combo works even with a wrong saved map.
            var held = Pressed(link, link.map.buttons[8]) && Pressed(link, link.map.buttons[9]);
            if (!held) held = Pressed(link, DefaultButtons[8]) && Pressed(link, DefaultButtons[9]);
            link.comboHeld = held ? link.comboHeld + Time.unscaledDeltaTime : 0f;
            if (link.comboHeld >= ComboHold || f9)
            {
                link.comboHeld = 0f;
                StartWizard(link);
                break;
            }
        }
    }

    // ---------------------------------------------------------------- Remap wizard

    // Steps: the 12 buttons, then right stick RIGHT, then right stick UP.
    private int WizardSteps => Targets.Length + 2;

    private void StartWizard(Link link)
    {
        wizard = link;
        wizardStep = 0;
        wizardMap = new Map { buttons = new int[Targets.Length] };
        wizardRest.Clear();
        foreach (var name in AxisCandidates)
        {
            var a = Axis(link.joy, name);
            if (a != null) wizardRest[name] = a.ReadValue();
        }
        BeginStep();
    }

    private void BeginStep()
    {
        wizardStepTime = 0f;
        wizardHeld.Clear();
        // Ignore buttons already down when the step starts (e.g. the SELECT+START combo).
        foreach (var kv in wizard.buttons)
            if (kv.Value.isPressed) wizardHeld.Add(kv.Key);
    }

    private void TickWizard()
    {
        if (wizard.joy == null || !wizard.joy.added)
        {
            wizard = null;
            return;
        }
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            wizard = null;
            Hint("Controller setup cancelled", 2.5f);
            return;
        }
        var skip = kb != null && kb.backspaceKey.wasPressedThisFrame;
        wizardStepTime += Time.unscaledDeltaTime;
        if (wizardStepTime >= WizardSkip) skip = true;

        // Release tracking: a button counts again once let go.
        wizardHeld.RemoveWhere(n => !wizard.buttons.TryGetValue(n, out var b) || !b.isPressed);

        if (wizardStep < Targets.Length)
        {
            var got = 0;
            foreach (var kv in wizard.buttons)
                if (kv.Value.wasPressedThisFrame && !wizardHeld.Contains(kv.Key)) { got = kv.Key; break; }
            if (got > 0)
            {
                // A button already assigned to an earlier slot moves to this one.
                for (var i = 0; i < wizardStep; i++)
                    if (wizardMap.buttons[i] == got) wizardMap.buttons[i] = 0;
                wizardMap.buttons[wizardStep] = got;
                Next();
            }
            else if (skip) Next();
            return;
        }

        // Stick steps: the axis (not X/Y, which are the left stick) that moved furthest from rest.
        string best = null;
        var bestDelta = 0.55f;
        var bestSign = 1f;
        foreach (var kv in wizardRest)
        {
            if (wizardStep == Targets.Length + 1 && kv.Key == wizardMap.rightX) continue;
            var a = Axis(wizard.joy, kv.Key);
            if (a == null) continue;
            var d = a.ReadValue() - kv.Value;
            if (Mathf.Abs(d) > bestDelta) { bestDelta = Mathf.Abs(d); best = kv.Key; bestSign = Mathf.Sign(d); }
        }
        if (best != null && wizardStepTime > 0.25f)
        {
            if (wizardStep == Targets.Length) { wizardMap.rightX = best; wizardMap.invertRightX = bestSign < 0f; }
            else { wizardMap.rightY = best; wizardMap.invertRightY = bestSign < 0f; }
            Next();
        }
        else if (skip)
        {
            // Keep the previous map's axis for a skipped stick step.
            if (wizardStep == Targets.Length) { wizardMap.rightX = wizard.map.rightX; wizardMap.invertRightX = wizard.map.invertRightX; }
            else { wizardMap.rightY = wizard.map.rightY; wizardMap.invertRightY = wizard.map.invertRightY; }
            Next();
        }
    }

    private void Next()
    {
        wizardStep++;
        if (wizardStep < WizardSteps)
        {
            BeginStep();
            return;
        }
        // Skipped buttons keep their previous assignment unless that HID button was reused.
        for (var i = 0; i < Targets.Length; i++)
        {
            if (wizardMap.buttons[i] != 0) continue;
            var prev = wizard.map.buttons[i];
            if (System.Array.IndexOf(wizardMap.buttons, prev) < 0) wizardMap.buttons[i] = prev;
        }
        wizard.map = wizardMap;
        Resolve(wizard);
        PlayerPrefs.SetString(PrefsPrefix + wizard.key, JsonUtility.ToJson(wizardMap));
        PlayerPrefs.Save();
        Debug.Log($"[JoystickGamepadBridge] Saved map for {wizard.key}: {JsonUtility.ToJson(wizardMap)}");
        wizard = null;
        Hint("Controller buttons saved", 2.5f);
    }

    private void Hint(string text, float seconds)
    {
        hint = text;
        hintUntil = Time.unscaledTime + seconds;
    }

    private GUIStyle style;

    private void OnGUI()
    {
        if (wizard == null && (hint == null || Time.unscaledTime > hintUntil)) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
        }
        style.fontSize = Mathf.Max(14, Screen.height / 40);

        string text;
        if (wizard != null)
        {
            var prompt = wizardStep < Targets.Length ? "Press  " + TargetPrompts[wizardStep]
                : wizardStep == Targets.Length ? "Push the RIGHT STICK fully RIGHT"
                : "Push the RIGHT STICK fully UP";
            var left = Mathf.CeilToInt(WizardSkip - wizardStepTime);
            text = $"<b>CONTROLLER SETUP  {wizardStep + 1}/{WizardSteps}</b>\n{prompt}\n" +
                   $"<size={style.fontSize * 2 / 3}>skips in {left}s  ·  Backspace skip  ·  Esc cancel</size>";
        }
        else text = hint;

        var w = Mathf.Min(Screen.width - 32f, 760f);
        var h = style.fontSize * (wizard != null ? 5.5f : 2.6f);
        var r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.18f, w, h);
        var prev = GUI.color;
        GUI.color = new Color(0.05f, 0.03f, 0.08f, 0.88f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(0.55f, 0.21f, 0.91f, 1f); // CoreConduit.Main
        GUI.DrawTexture(new Rect(r.x, r.yMax - 3f, r.width, 3f), Texture2D.whiteTexture);
        GUI.color = prev;
        GUI.Label(r, text, style);
    }
}
