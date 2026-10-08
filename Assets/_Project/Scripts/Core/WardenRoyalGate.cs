using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Project-owned throne doors and the machinery beyond Aldren's court.</summary>
public sealed class WardenRoyalGate : MonoBehaviour
{
    private CoreSanctum arena;
    private Transform entryL, entryR, exitL, exitR;
    private GameObject bridge;
    private Material stone, metal;
    private BossLord boss;
    private bool prompt, exitOpen;
    public bool EntranceOpened { get; private set; }
    public bool SealedDoorOpened => exitOpen;
    public bool ExitFloorReady => bridge != null && bridge.activeInHierarchy;
    private Transform throneVisual;
    private Vector3 throneHome;
    private Collider[] throneColliders;
    private bool[] throneCollisionHome;
    private Transform rearWall;
    private Vector3 rearWallHome;
    private Collider[] rearColliders;
    private bool[] rearCollisionHome;
    private readonly Transform[] machineWheels = new Transform[2];
    private readonly Renderer[] machineCores = new Renderer[2];
    private MaterialPropertyBlock machineBlock;
    public Vector3 SealedDoor => arena.Center + arena.transform.forward * (arena.OuterRadius + 9f);

    public void Build(CoreSanctum sanctum)
    {
        if (arena != null) return;
        arena = sanctum; boss = FindFirstObjectByType<BossLord>();
        var thronePiece = arena.transform.Find("Ring_0");
        throneVisual = thronePiece != null ? thronePiece.Find("Visual") : null;
        if (throneVisual != null) throneHome = throneVisual.localPosition;
        throneColliders = thronePiece != null ? thronePiece.GetComponentsInChildren<Collider>(true) : new Collider[0];
        throneCollisionHome = new bool[throneColliders.Length];
        for (var i = 0; i < throneColliders.Length; i++) throneCollisionHome[i] = throneColliders[i].enabled;
        rearWall = arena.transform.Find("Wall_0");
        if (rearWall != null) rearWallHome = rearWall.localPosition;
        rearColliders = rearWall != null ? rearWall.GetComponentsInChildren<Collider>(true) : new Collider[0];
        rearCollisionHome = new bool[rearColliders.Length];
        for (var i = 0; i < rearColliders.Length; i++) rearCollisionHome[i] = rearColliders[i].enabled;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        stone = new Material(shader) { name = "Aldren gate stone (runtime)" }; stone.color = new Color(0.22f, 0.19f, 0.22f);
        metal = new Material(shader) { name = "Aldren ancient metal (runtime)" }; metal.color = new Color(0.18f, 0.13f, 0.12f);
        metal.SetFloat("_Metallic", 0.65f); metal.SetFloat("_Smoothness", 0.22f);
        var entry = new GameObject("Final throne chamber door").transform;
        entry.SetParent(transform, false); entry.localPosition = new Vector3(0f, 0f, -arena.OuterRadius - 1.7f);
        entryL = Leaf(entry, "Left oak and iron", new Vector3(-3f, 0f, 0f), 3f, 8f, false);
        entryR = Leaf(entry, "Right oak and iron", new Vector3(3f, 0f, 0f), 3f, 8f, true);
        var gate = new GameObject("Sealed kingdom machinery").transform;
        gate.SetParent(transform, false); gate.localPosition = new Vector3(0f, 0f, arena.OuterRadius + 9f);
        for (var side = -1; side <= 1; side += 2)
        {
            Block(gate, "Corestone gate pier", new Vector3(side * 8f, 7f, 0f), new Vector3(3f, 14f, 4f), stone);
            Block(gate, "Upper machine tooth", new Vector3(side * 5.5f, 15f, 0f), new Vector3(4f, 3f, 4.5f), stone);
        }
        Block(gate, "Lintel", new Vector3(0f, 14f, 0f), new Vector3(16f, 2f, 4f), stone);
        exitL = Leaf(gate, "Left Corestone seal", new Vector3(-6.5f, 0f, 0f), 6.5f, 13f, false);
        exitR = Leaf(gate, "Right Corestone seal", new Vector3(6.5f, 0f, 0f), 6.5f, 13f, true);
        for (var i = 0; i < machineWheels.Length; i++)
        {
            var wheel = new GameObject("Ancient seal drive " + i).transform; wheel.SetParent(gate, false);
            wheel.localPosition = new Vector3(i == 0 ? -8f : 8f, 7.5f, -2.3f); machineWheels[i] = wheel;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); disc.name = "Ruined iron wheel";
            disc.transform.SetParent(wheel, false); disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(3.5f, 0.14f, 3.5f); disc.GetComponent<Renderer>().sharedMaterial = metal;
            Destroy(disc.GetComponent<Collider>());
            for (var tooth = 0; tooth < 16; tooth++)
            {
                var a = tooth * Mathf.PI / 8f;
                var t = Block(wheel, "Broken drive tooth", new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.85f, new Vector3(0.7f, 0.35f, 0.42f), metal);
                t.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            }
            var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder); hub.name = "Violet machine response";
            hub.transform.SetParent(wheel, false); hub.transform.localPosition = Vector3.back * 0.25f;
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); hub.transform.localScale = new Vector3(0.8f, 0.08f, 0.8f);
            Destroy(hub.GetComponent<Collider>()); machineCores[i] = hub.GetComponent<Renderer>();
            machineCores[i].sharedMaterial = WardenFx.GlowMaterial; machineCores[i].enabled = false;
            machineCores[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        bridge = new GameObject("Restored royal approach"); bridge.transform.SetParent(transform, false);
        var start = arena.PlatformRadius - 1f; var end = arena.OuterRadius + 16f;
        Block(bridge.transform, "Ancient processional floor", new Vector3(0f, -0.4f, (start + end) * 0.5f), new Vector3(6f, 0.8f, end - start), stone);
        bridge.SetActive(false);
    }
    private Transform Leaf(Transform parent, string name, Vector3 hinge, float width, float height, bool right)
    {
        var root = new GameObject(name).transform; root.SetParent(parent, false); root.localPosition = hinge;
        var x = right ? -width * 0.5f : width * 0.5f;
        Block(root, "Door slab", new Vector3(x, height * 0.5f, 0f), new Vector3(width, height, 0.75f), stone);
        for (var i = 0; i < 4; i++)
            Block(root, "Ancient iron binding", new Vector3(x, height * (0.16f + i * 0.22f), -0.45f), new Vector3(width * 0.9f, 0.22f, 0.22f), metal);
        Block(root, "Corestone channel", new Vector3(x, height * 0.5f, -0.48f), new Vector3(0.14f, height * 0.76f, 0.15f), metal);
        return root;
    }
    private GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = material;
        // Door slabs and floor carry collision; fittings never obstruct the cinematic camera.
        if (name != "Door slab" && name != "Ancient processional floor") Destroy(go.GetComponent<Collider>());
        return go;
    }
    private void Update()
    {
        if (exitOpen)
            for (var i = 0; i < machineWheels.Length; i++)
                if (machineWheels[i] != null) machineWheels[i].Rotate(0f, 0f, Time.deltaTime * (i == 0 ? 14f : -14f), Space.Self);
        if (arena == null || EntranceOpened || boss == null || boss.Engaged || BossCinematics.Playing) return;
        var player = FindFirstObjectByType<PlayerLocomotion>(); if (player == null) return;
        var doorway = arena.Center - arena.transform.forward * (arena.OuterRadius + 1.7f);
        var near = Vector3.ProjectOnPlane(player.transform.position - doorway, Vector3.up).magnitude < 4.5f;
        if (near && !prompt) { GameHud.ShowPrompt("E", "OPEN THRONE CHAMBER"); prompt = true; }
        if (!near && prompt) { GameHud.HidePrompt(); prompt = false; }
        if (near && !UiGates.MenuOpen && (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
        { GameHud.HidePrompt(); prompt = false; boss.Engage(); }
    }
    public void OpenEntrance()
    {
        if (EntranceOpened || entryL == null) return;
        EntranceOpened = true; prompt = false; GameHud.HidePrompt();
        StartCoroutine(Open(entryL, entryR, 2.4f));
    }
    public void OpenSealedDoor()
    {
        if (exitOpen || exitL == null) return;
        exitOpen = true; bridge.SetActive(true);
        machineBlock ??= new MaterialPropertyBlock(); machineBlock.SetColor(WardenFx.TintId, WardenFx.Purple);
        foreach (var core in machineCores) if (core != null) { core.enabled = true; core.SetPropertyBlock(machineBlock); }
        StartCoroutine(LowerThrone());
        WardenAudio.Play("sub", SealedDoor, 1f, 0.45f); WardenAudio.Play("stone", SealedDoor, 1f, 0.45f);
        WardenFx.Pulse(SealedDoor + Vector3.up * 7f, -arena.transform.forward, 0.5f, 5f, 1.2f, WardenFx.Purple, 1f);
        StartCoroutine(Open(exitL, exitR, 4.5f));
    }
    private IEnumerator LowerThrone()
    {
        // The old royal dais descends into the broken floor, exposing the sealed
        // machinery beyond it. This changes only the live scene instances.
        foreach (var c in throneColliders) if (c != null) c.enabled = false;
        foreach (var c in rearColliders) if (c != null) c.enabled = false;
        if (throneVisual == null) yield break;
        var t = 0f;
        WardenFx.Dust(arena.Center + arena.transform.forward * (arena.OuterRadius - 2f), 24, 4f, 2f);
        while (t < 3.5f)
        {
            t += Time.deltaTime;
            throneVisual.localPosition = throneHome + Vector3.down * (30f * Mathf.SmoothStep(0f, 1f, t / 3.5f));
            if (rearWall != null) rearWall.localPosition = rearWallHome + Vector3.down * (35f * Mathf.SmoothStep(0f, 1f, t / 3.5f));
            yield return null;
        }
    }
    private IEnumerator Open(Transform left, Transform right, float seconds)
    {
        foreach (var c in left.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (var c in right.GetComponentsInChildren<Collider>()) c.enabled = false;
        var t = 0f;
        while (t < seconds)
        {
            t += Time.deltaTime; var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
            left.localRotation = Quaternion.Euler(0f, -92f * k, 0f); right.localRotation = Quaternion.Euler(0f, 92f * k, 0f);
            yield return null;
        }
    }
    public void ResetCourt()
    {
        StopAllCoroutines(); EntranceOpened = exitOpen = false; prompt = false;
        foreach (var wheel in machineWheels) if (wheel != null) wheel.localRotation = Quaternion.identity;
        foreach (var core in machineCores) if (core != null) core.enabled = false;
        if (bridge != null) bridge.SetActive(false);
        if (throneVisual != null) throneVisual.localPosition = throneHome;
        if (rearWall != null) rearWall.localPosition = rearWallHome;
        for (var i = 0; i < throneColliders.Length; i++) if (throneColliders[i] != null) throneColliders[i].enabled = throneCollisionHome[i];
        for (var i = 0; i < rearColliders.Length; i++) if (rearColliders[i] != null) rearColliders[i].enabled = rearCollisionHome[i];
        foreach (var t in new[] { entryL, entryR, exitL, exitR })
        {
            if (t == null) continue; t.localRotation = Quaternion.identity;
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
    }
    private void OnDestroy() { if (stone != null) Destroy(stone); if (metal != null) Destroy(metal); }
}
