using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Manual geometry, composition and live checks in the already-open editor.</summary>
public static class ProjectRestartWardenReview
{
    [MenuItem("Tools/Project Restart/Warden/Review Aldren Ending (Play Mode)")]
    public static void ReviewAldrenEnding()
    {
        if (!EditorApplication.isPlaying || smokeReview != null) return;
        var boss = Object.FindFirstObjectByType<BossLord>(); var arena = Object.FindFirstObjectByType<CoreSanctum>();
        var player = Object.FindFirstObjectByType<PlayerLocomotion>();
        if (boss == null || arena == null || player == null) return;
        Directory.CreateDirectory("Tools/WardenReview"); smokeNotes.Clear(); smokeReport = "AldrenEndingReview";
        smokeFrame = -1; smokeReview = AldrenEndingReview(boss, arena, player); EditorApplication.update += TickSmokeReview;
    }
    private static IEnumerator AldrenEndingReview(BossLord boss, CoreSanctum arena, PlayerLocomotion player)
    {
        var hp = player.GetComponent<PlayerHealth>(); var original = hp.Max; hp.ConfigureMax(10000f);
        Place(player.transform, arena.Center - arena.transform.forward * 9f); Place(boss.transform, arena.Center + arena.transform.forward * 3f);
        boss.DebugStage(3); var until = Time.unscaledTime + 1.5f;
        while (Time.unscaledTime < until) yield return null;
        boss.DebugStoryBeat(4); var start = Time.unscaledTime; var captures = new[] { 0.35f, 1f, 4.5f, 7.8f, 11.5f, 15.9f }; var next = 0;
        do
        {
            if (next < captures.Length && Time.unscaledTime - start >= captures[next])
            {
                var body = boss.GetComponent<WardenBody>();
                var point = Camera.main != null ? Camera.main.WorldToViewportPoint(body.CorePosition) : Vector3.zero;
                smokeNotes.Add("Ending capture " + next + ": Core=" + body.CorePosition + "; viewport=" + point);
                ScreenCapture.CaptureScreenshot("Tools/WardenReview/AldrenEnding_" + next + ".png"); next++;
            }
            yield return null;
        } while (BossCinematics.Playing && Time.unscaledTime < start + 25f);
        var block = new MaterialPropertyBlock();
        foreach (var r in boss.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.GetPropertyBlock(block);
            smokeNotes.Add("Body " + r.name + ": shader=" + r.sharedMaterial.shader.name + "; shutdown=" + block.GetFloat("_WardenDarkening").ToString("F2") + "; shoulder=" + block.GetVector("_WardenBody0"));
        }
        smokeNotes.Add("Ending restored player/control: " + (!BossCinematics.Playing && player.enabled && player.GetComponent<CharacterController>().enabled && !player.GetComponent<PlayerState>().IsRooted && Time.timeScale == 1f ? "PASS" : "FAIL"));
        var gate = arena.GetComponent<WardenRoyalGate>();
        smokeNotes.Add("Ending gate: " + (gate != null && gate.SealedDoorOpened && gate.ExitFloorReady ? "PASS" : "FAIL"));
        var shader = Shader.Find("Universal Render Pipeline/Stylized Weapon Wire");
        smokeNotes.Add("Shutdown shader: " + (shader != null && !ShaderUtil.ShaderHasError(shader) ? "PASS" : "FAIL"));
        hp.ConfigureMax(original); hp.Heal();
        File.WriteAllLines("Tools/WardenReview/AldrenEndingReview.txt", smokeNotes);
        Debug.Log("[AldrenEndingReview] " + string.Join("\n", smokeNotes));
    }
    [MenuItem("Tools/Project Restart/Warden/Review Aldren Cinematics (Play Mode)")]
    public static void ReviewAldren()
    {
        if (!EditorApplication.isPlaying || smokeReview != null) return;
        var boss = Object.FindFirstObjectByType<BossLord>();
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        var player = Object.FindFirstObjectByType<PlayerLocomotion>();
        if (boss == null || arena == null || player == null) return;
        Directory.CreateDirectory("Tools/WardenReview"); smokeNotes.Clear();
        smokeReport = "AldrenStoryReview";
        smokeFrame = -1; smokeReview = AldrenReview(boss, arena, player);
        EditorApplication.update += TickSmokeReview;
        Debug.Log("[AldrenReview] Cinematic review started manually. Temporary high player health; scene assets are unchanged.");
    }
    private static IEnumerator AldrenReview(BossLord boss, CoreSanctum arena, PlayerLocomotion player)
    {
        var hp = player.GetComponent<PlayerHealth>(); var original = hp.Max; hp.ConfigureMax(10000f);
        var state = player.GetComponent<PlayerState>(); var capsule = player.GetComponent<CharacterController>();
        // The first interruption deliberately happens while the camera owns the player.
        boss.Respawn(); Place(player.transform, arena.Center - arena.transform.forward * (arena.OuterRadius + 3f));
        boss.DebugStoryBeat(0); var until = Time.unscaledTime + 1.5f;
        while (Time.unscaledTime < until) yield return null;
        boss.Respawn();
        smokeNotes.Add("Intro interrupted by reset: " + (!BossCinematics.Playing && !state.IsRooted && !state.IsInvulnerable && player.enabled && capsule.enabled && Time.timeScale == 1f ? "PASS" : "FAIL"));
        for (var beat = 0; beat <= 4; beat++)
        {
            Place(player.transform, arena.Center - arena.transform.forward * (beat == 0 ? arena.OuterRadius + 3f : 9f));
            if (beat > 0) Place(boss.transform, arena.Center + arena.transform.forward * 3f);
            boss.DebugStoryBeat(beat);
            var bossCapsule = boss.GetComponent<CharacterController>();
            smokeNotes.Add("Beat " + beat + " staging: boss capsule " + bossCapsule.height.ToString("F2") + " m; arena " + arena.CombatRadius.ToString("F1") + " m radius");
            var starts = Time.unscaledTime;
            var times = beat == 0 ? new[] { 2f, 4.8f, 8.9f, 13f } : beat == 1 ? new[] { 1.4f, 2.5f } : beat == 2 ? new[] { 2f, 7f, 10f, 14.8f, 18.5f } : beat == 3 ? new[] { 2.5f, 4.7f, 6.3f, 8.6f } : new[] { 0.1f, 4.5f, 7.8f, 11.5f, 15.9f, 17.2f };
            var captured = 0; var sawCamera = false; var fadedHud = false;
            do
            {
                sawCamera |= BossCinematics.Playing; fadedHud |= BossCinematics.HudAlpha < 0.05f;
                var age = Time.unscaledTime - starts;
                if (captured < times.Length && age >= times[captured])
                {
                    ScreenCapture.CaptureScreenshot("Tools/WardenReview/Aldren_" + beat + "_" + captured + ".png");
                    captured++;
                }
                yield return null;
            } while ((BossCinematics.Playing || Time.unscaledTime < starts + times[times.Length - 1] + 0.8f) && Time.unscaledTime < starts + 30f);
            smokeNotes.Add("Story beat " + beat + ": " + (sawCamera && fadedHud && !BossCinematics.Playing && !state.IsRooted && !state.IsInvulnerable && player.enabled && capsule.enabled && Time.timeScale == 1f ? "PASS" : "FAIL") + "; duration " + (Time.unscaledTime - starts).ToString("F2") + " s; HUD faded " + fadedHud);
            File.WriteAllLines("Tools/WardenReview/AldrenStoryReview.txt", smokeNotes);
            if (beat == 2)
            {
                hp.Heal(); boss.DebugAirWorldsplitter(); starts = Time.unscaledTime; captured = 0; var sawAir = false; var sawColossus = false; var combatCamera = true;
                do
                {
                    var sword = Object.FindObjectsByType<SpectralBlade>(FindObjectsSortMode.None).FirstOrDefault(s => s.Length > 50f);
                    sawAir |= boss.transform.position.y > arena.Center.y + 10f; sawColossus |= sword != null;
                    combatCamera &= !BossCinematics.Playing;
                    if (captured < 2 && Time.unscaledTime - starts >= (captured == 0 ? 2.4f : 8f))
                    {
                        ScreenCapture.CaptureScreenshot("Tools/WardenReview/Aldren_Worldsplitter_" + captured + ".png"); captured++;
                        if (captured == 1) CaptureSignature("AldrenColossalSword");
                    }
                    yield return null;
                } while (bossMode.GetValue(boss).ToString() == "Sequence" && Time.unscaledTime < starts + 25f);
                smokeNotes.Add("Airborne Worldsplitter and follow-up: " + (sawAir && sawColossus && combatCamera && Time.unscaledTime < starts + 25f ? "PASS" : "FAIL") + "; huge blade " + sawColossus + "; player camera/control retained " + combatCamera);
            }
        }
        hp.ConfigureMax(original); hp.Heal();
        var gate = arena.GetComponent<WardenRoyalGate>();
        Physics.SyncTransforms();
        var exitSupport = gate != null && gate.SealedDoorOpened && gate.ExitFloorReady;
        for (var z = arena.PlatformRadius - 0.5f; z < arena.OuterRadius + 15f; z += 0.5f)
        {
            var p = arena.Center + arena.transform.forward * z;
            var support = Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => Mathf.Abs(h.point.y - arena.Center.y) < 0.1f);
            var blockers = Physics.OverlapCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.5f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
            exitSupport &= support && blockers.Length == 0;
            if (!support || blockers.Length > 0) smokeNotes.Add("Exit z=" + z.ToString("F1") + " support=" + support + " blocking=" + string.Join(", ", blockers.Select(c => c.name)));
        }
        smokeNotes.Add("Ending gate and supported approach: " + (exitSupport ? "PASS: door open; continuous floor; standing capsule clear" : "FAIL: inspect exit path"));
        smokeNotes.Add("Manual captures include the actual Game view UI. Debug staging does not certify player wall-run input, finishing input, balance or all camera clearance.");
        File.WriteAllLines("Tools/WardenReview/AldrenStoryReview.txt", smokeNotes);
        Debug.Log("[AldrenReview] " + string.Join("\n", smokeNotes));
    }
    [MenuItem("Tools/Project Restart/Warden/Audit Signature Attack Geometry")]
    public static void AuditSignatures()
    {
        var errors = new List<string>();
        var notes = new List<string>();
        foreach (var radius in new[] { 32.5f, 21f })
        foreach (var angle in new[] { 0f, 37f, 90f, 215f })
        {
            var band = new CoreSanctum.ArenaBand(new Vector3(120f, 2f, -70f), Quaternion.Euler(0f, angle, 0f) * Vector3.forward, radius);
            var floor = 0; var danger = 0;
            for (var x = 0; x < 256; x++)
            for (var z = 0; z < 256; z++)
            {
                var p = band.Center + new Vector3((x + 0.5f) / 128f - 1f, 0f, (z + 0.5f) / 128f - 1f) * radius;
                if (Vector3.ProjectOnPlane(p - band.Center, Vector3.up).sqrMagnitude > radius * radius) continue;
                floor++;
                if (band.Contains(p)) danger++;
            }
            var fraction = danger / (float)floor;
            if (Mathf.Abs(fraction - 1f / 3f) > 0.002f) errors.Add("Rupture area differs from one third: " + fraction);
            if (!band.Contains(band.Point(0f, band.HalfWidth - 0.01f)) || band.Contains(band.Point(0f, band.HalfWidth + 0.01f))
                || band.Contains(band.Point(radius + 0.01f, 0f))) errors.Add("Rupture boundary containment failed.");
            notes.Add($"Radius {radius:F1}, rotation {angle:F0}: {fraction:P2} of floor; band width {band.HalfWidth * 2f:F2} m.");
        }
        var shader = Shader.Find("Souls/WardenWeaponPuff");
        if (shader == null || ShaderUtil.ShaderHasError(shader)) errors.Add("Weapon puff shader is missing or has compile errors.");
        notes.Add("Rain impact prediction: 0.32 s forming + 0.75 s warning = 1.07 s. Active small-rain budget: " + RainStrike.ActiveLimit);
        notes.Add("A live smoke review additionally checks actual rupture mesh area, puff emission, sword visibility and death cleanup.");
        notes.AddRange(errors);
        notes.Insert(0, errors.Count == 0 ? "PASS: signature geometry and imported puff shader" : "FAIL: " + errors.Count + " issue(s)");
        Directory.CreateDirectory("Tools/WardenReview");
        File.WriteAllLines("Tools/WardenReview/SignatureAudit.txt", notes);
        if (errors.Count == 0) Debug.Log("[Warden] " + notes[0]); else Debug.LogError("[Warden] " + string.Join("\n", errors));
    }

    [MenuItem("Tools/Project Restart/Warden/Audit Burning Kingdom Arena")]
    public static void Audit()
    {
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        if (arena == null) { Debug.LogError("[WardenArena] No CoreSanctum in the open scene."); return; }
        var errors = new List<string>();
        Physics.SyncTransforms();
        if (Mathf.Abs(arena.OuterRadius - 32.5f) > 0.01f || Mathf.Abs(arena.PlatformRadius - 21f) > 0.01f)
            errors.Add("Expected 32.5 m outer radius / 21 m surviving radius.");
        // Probe both sides of the join and every radial seam, including the playable perimeter.
        var misses = 0;
        foreach (var radius in new[] { 0f, 10f, 20.85f, 21.05f, 26f, 31.9f })
        for (var a = 0; a < 128; a++)
        {
            var angle = a * Mathf.PI * 2f / 128f;
            var p = arena.Center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            var supported = Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider.transform.IsChildOf(arena.transform) && Mathf.Abs(h.point.y - arena.Center.y) < 0.1f);
            if (!supported) misses++;
        }
        if (misses > 0) errors.Add(misses + " floor probe(s) have no level arena support.");
        var court = arena.transform.Find("Forecourt")?.GetComponent<MeshCollider>();
        var approachMisses = 0;
        if (court != null && court.sharedMesh != null)
        {
            var start = court.sharedMesh.bounds.center; start.y = 0f;
            start = court.transform.TransformPoint(start);
            var steps = Mathf.CeilToInt(Vector3.Distance(start, arena.Center) / 0.35f);
            for (var step = 0; step <= steps; step++)
            foreach (var offset in new[] { -0.75f, 0f, 0.75f })
            {
                var p = Vector3.Lerp(start, arena.Center, step / (float)steps) + arena.transform.right * offset;
                if (!Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(h => h.collider.transform.IsChildOf(arena.transform) && Mathf.Abs(h.point.y - arena.Center.y) < 0.1f)) approachMisses++;
            }
            if (approachMisses > 0) errors.Add(approachMisses + " approach probe(s) lack continuous support.");
        }
        else errors.Add("Forecourt collision missing.");
        var checkpoint = GameObject.Find("Checkpoint Sanctum");
        if (checkpoint == null || !Physics.RaycastAll(checkpoint.transform.position + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)
            .Any(h => h.collider.transform.IsChildOf(arena.transform) && Mathf.Abs(h.point.y - arena.Center.y) < 0.1f))
            errors.Add("Sanctum checkpoint lacks forecourt floor support.");
        var serialized = new SerializedObject(arena);
        var pieces = serialized.FindProperty("pieces");
        var runways = 0;
        var faceProbes = 0;
        for (var i = 0; i < pieces.arraySize; i++)
        {
            var p = pieces.GetArrayElementAtIndex(i);
            if (p.FindPropertyRelative("role").enumValueIndex != (int)CoreSanctum.Role.WallSlab) continue;
            runways++;
            var pos = p.FindPropertyRelative("shatterPos").vector3Value;
            var gap = Vector3.ProjectOnPlane(pos - arena.Center, Vector3.up).magnitude - arena.PlatformRadius;
            if (gap < 0.5f || gap > 3.5f) errors.Add("Runway gap outside preserved traversal reach: " + gap);
            var wall = p.FindPropertyRelative("root").objectReferenceValue as Transform;
            var box = wall != null ? wall.GetComponent<BoxCollider>() : null;
            if (box == null || !box.enabled || box.isTrigger || wall.GetComponent<WallRunSurface>() == null)
            { errors.Add("Wall-run slab lacks an enabled solid marked collider."); continue; }
            var bottom = box.center.y - box.size.y * 0.5f;
            var top = box.center.y + box.size.y * 0.5f;
            if (Mathf.Abs(box.size.y - 18f) > 0.01f || Mathf.Abs(bottom + 3.75f) > 0.01f)
                errors.Add(wall.name + " must have an 18 m face extending upward from its preserved bottom.");
            foreach (var x in new[] { -box.size.x * 0.35f, box.size.x * 0.35f })
            foreach (var y in new[] { 1.25f, top - 0.5f })
            {
                var from = wall.TransformPoint(new Vector3(box.center.x + x, y, box.center.z + box.size.z * 0.5f + 1f));
                if (!box.Raycast(new Ray(from, -wall.forward), out _, 2f))
                    errors.Add(wall.name + " has no run-face collision at local height " + y);
                faceProbes++;
            }
            var shatterRotation = Quaternion.Euler(p.FindPropertyRelative("shatterEuler").vector3Value);
            if ((pos + shatterRotation * new Vector3(0f, top, 0f)).y - arena.Center.y < 14f)
                errors.Add(wall.name + " loses its taller face in the shattered pose.");
        }
        if (runways != 4) errors.Add("Expected four floating wall-run slabs.");
        var nets = arena.GetComponentsInChildren<FallReturn>(true).Select(n => n.GetComponent<BoxCollider>()).ToArray();
        for (var i = 0; i < nets.Length; i++)
        for (var j = i + 1; j < nets.Length; j++)
        {
            // Touching borders are fine; intersecting interior volumes can race different returns.
            var a = nets[i].bounds; var b = nets[j].bounds;
            var overlap = Vector3.Min(a.max, b.max) - Vector3.Max(a.min, b.min);
            if (overlap.x > 0.01f && overlap.y > 0.01f && overlap.z > 0.01f)
                errors.Add("Fall recovery volumes overlap: " + nets[i].name + " / " + nets[j].name);
        }
        var origin = arena.Center + arena.transform.right * 30f;
        if (arena.WaveReach(origin) < 63f) errors.Add("Off-centre wave does not reach opposite edge.");
        if (!arena.ContainsEncounter(origin) || arena.ContainsEncounter(arena.Center + arena.transform.right * 60f))
            errors.Add("Encounter containment is inconsistent.");
        var forwardReach = arena.RayDistanceToEdge(origin, -arena.transform.right, false);
        if (Mathf.Abs(forwardReach - 62.5f) > 0.1f) errors.Add("Cross-arena ray reach is inconsistent: " + forwardReach);
        var gate = Object.FindObjectsByType<FogGate>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(g => new SerializedObject(g).FindProperty("boss").objectReferenceValue is BossLord);
        if (gate == null) errors.Add("Warden fog gate missing.");
        else if (Mathf.Abs(arena.transform.InverseTransformPoint(gate.transform.position).z + 33f) > 0.1f)
            errors.Add("Fog gate is not aligned with enlarged entrance.");
        var path = Path.Combine("Tools", "WardenReview");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "ArenaAudit.txt"), errors.Count == 0
            ? "PASS: 768 floor probes; three continuous approach lanes at 0.35 m spacing; checkpoint support; radii; four traversal gaps; four 18 m wall-run faces with " + faceProbes + " lower/upper collision probes and preserved shattered height; recovery volumes; origin-aware reach; containment; fog gate.\nVisual/combat acceptance requires Play Mode."
            : string.Join("\n", errors));
        if (errors.Count == 0) Debug.Log("[WardenArena] PASS: 768 floor probes, continuous approach, checkpoint support, radii, four runway gaps, four 18 m run faces / " + faceProbes + " collision probes, recovery volumes, reach, containment and fog gate. Play Mode review still required.");
        else Debug.LogError("[WardenArena] FAIL:\n" + string.Join("\n", errors));
    }

    [MenuItem("Tools/Project Restart/Warden/Capture Burning Kingdom Views")]
    public static void CaptureViews()
    {
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        if (arena == null) return;
        var path = Path.Combine("Tools", "WardenReview");
        Directory.CreateDirectory(path);
        var atmosphere = arena.GetComponentInChildren<WardenAtmosphere>();
        var host = new GameObject("Temporary Warden Review Camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = host.AddComponent<Camera>(); camera.enabled = false;
        camera.fieldOfView = 65f; camera.farClipPlane = 320f; camera.nearClipPlane = 0.1f;
        camera.cullingMask = ~(1 << 5); camera.clearFlags = CameraClearFlags.Skybox;
        var rt = new RenderTexture(1280, 720, 24);
        var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            if (!Application.isPlaying) atmosphere?.BeginPreview();
            camera.targetTexture = rt;
            var positions = new[] { new Vector3(0f, 3.5f, -38f), new Vector3(-19f, 3f, -12f), new Vector3(0f, 42f, -48f) };
            var targets = new[] { new Vector3(0f, 10f, 25f), new Vector3(8f, 7f, 20f), new Vector3(0f, 2f, 3f) };
            var names = new[] { "Entrance", "Combat", "Overview" };
            for (var i = 0; i < positions.Length; i++)
            {
                camera.transform.position = arena.transform.TransformPoint(positions[i]);
                camera.transform.LookAt(arena.transform.TransformPoint(targets[i]));
                camera.backgroundColor = RenderSettings.fogColor;
                camera.Render(); RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(path, names[i] + (Application.isPlaying ? "_Live" : "") + ".png"), texture.EncodeToPNG());
            }
        }
        finally
        {
            if (!Application.isPlaying) atmosphere?.EndPreview();
            RenderTexture.active = previous; camera.targetTexture = null;
            Object.DestroyImmediate(texture); Object.DestroyImmediate(rt); Object.DestroyImmediate(host);
        }
        Debug.Log("[WardenArena] Three world-only views captured to Tools/WardenReview; scene unchanged.");
    }

    [MenuItem("Tools/Project Restart/Warden/Review Entrance (Play Mode)")]
    public static void ReviewEntrance()
    {
        if (!EditorApplication.isPlaying) return;
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        var player = Object.FindFirstObjectByType<PlayerLocomotion>();
        if (arena == null || player == null) return;
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(arena.transform.TransformPoint(new Vector3(0f, 0.15f, -(arena.OuterRadius + 3f))), arena.transform.rotation);
        if (cc != null) cc.enabled = true;
        player.ResumeVerticalMotion(0f);
        Debug.Log("[WardenArena] Player at entrance for a live review; no scene pose saved.");
    }

    private static readonly List<float> frameSamples = new List<float>();
    private static int lastFrame, warmFrames;
    private static string benchmarkLabel;

    private static IEnumerator smokeReview;
    private static readonly List<string> smokeNotes = new List<string>();
    private static readonly FieldInfo bossMode = typeof(BossLord).GetField("mode", BindingFlags.Instance | BindingFlags.NonPublic);
    private static int smokeFrame;
    private static string smokeReport = "LiveSmokeReview";

    [MenuItem("Tools/Project Restart/Warden/Run Burning Kingdom Smoke Review (Play Mode)")]
    public static void RunSmokeReview()
    {
        if (!EditorApplication.isPlaying || smokeReview != null) return;
        var boss = Object.FindFirstObjectByType<BossLord>();
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        var player = Object.FindFirstObjectByType<PlayerLocomotion>();
        if (boss == null || arena == null || player == null) return;
        Directory.CreateDirectory("Tools/WardenReview");
        smokeReport = "LiveSmokeReview";
        smokeNotes.Clear(); smokeFrame = -1;
        smokeReview = SmokeReview(boss, arena, player);
        EditorApplication.update += TickSmokeReview;
        Debug.Log("[WardenArena] Manual live smoke review started: opposite edges, signature sequences, collapse, finale and death/reset. Temporary player health lasts only this Play session.");
    }

    private static void TickSmokeReview()
    {
        if (!EditorApplication.isPlaying) { FinishSmokeReview(); return; }
        if (smokeFrame == Time.frameCount) return;
        smokeFrame = Time.frameCount;
        try { if (!smokeReview.MoveNext()) FinishSmokeReview(); }
        catch (System.Exception ex) { smokeNotes.Add("REVIEW ERROR: " + ex); FinishSmokeReview(); Debug.LogException(ex); }
    }

    private static void FinishSmokeReview()
    {
        EditorApplication.update -= TickSmokeReview;
        smokeReview = null;
        Directory.CreateDirectory("Tools/WardenReview");
        File.WriteAllLines("Tools/WardenReview/" + smokeReport + ".txt", smokeNotes);
        Debug.Log("[WardenArena] Live smoke review recorded. Manual wall-run execution, Core input, hazard damage/telegraph alignment and full combat balance still require player acceptance.");
    }

    private static void Place(Transform target, Vector3 position)
    {
        var cc = target.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        target.position = position;
        if (cc != null) cc.enabled = true;
        target.GetComponent<PlayerLocomotion>()?.ResumeVerticalMotion(0f);
    }

    private static IEnumerator SmokeReview(BossLord boss, CoreSanctum arena, PlayerLocomotion player)
    {
        var hp = player.GetComponent<PlayerHealth>();
        var originalMax = hp.Max;
        hp.ConfigureMax(10000f);
        boss.Respawn();
        Place(player.transform, arena.Center - arena.transform.right * 30f + Vector3.up * 0.15f);
        Place(boss.transform, arena.Center + arena.transform.right * 30f + Vector3.up * 0.15f);
        boss.Engage();
        var until = Time.time + 10f;
        var reset = false;
        var outOfBounds = false;
        while (Time.time < until)
        {
            reset |= bossMode.GetValue(boss).ToString() == "Dormant";
            outOfBounds |= Vector3.ProjectOnPlane(boss.transform.position - arena.Center, Vector3.up).magnitude > arena.CombatRadius - 0.3f;
            yield return null;
        }
        smokeNotes.Add("60 m initial separation / 10 s pursuit: " + (reset || outOfBounds ? "FAIL" : "PASS: engaged, boss stayed within floor"));
        boss.DebugStage(1);
        until = Time.time + 3.5f;
        while (Time.time < until) yield return null;
        // A real summoned weapon must retain its size until it is replaced by
        // particles. This checks the runtime object, rather than a second dissolve formula.
        var sample = SpectralBlade.Spawn(ArsenalKind.Own, 0, 2.8f, arena.Center + Vector3.up * 2f, Quaternion.identity, boss.transform, 0.2f, false);
        until = Time.time + 0.4f;
        while (Time.time < until) yield return null;
        var visual = sample.transform.Find("Spinner/Visual");
        var sampleScale = visual != null ? visual.localScale : Vector3.zero;
        sample.Dissolve(0.4f);
        var puffs = GameObject.Find("Warden weapon puffs")?.GetComponent<ParticleSystem>();
        smokeNotes.Add("Weapon vanish: " + (visual != null && !visual.gameObject.activeInHierarchy && visual.localScale == sampleScale && puffs != null && puffs.particleCount > 0
            ? "PASS: full-size model hidden, particles emitted" : "FAIL: inspect summoned weapon / puff renderer"));
        until = Time.time + 0.5f;
        while (Time.time < until) yield return null;
        Place(player.transform, arena.Center - arena.transform.forward * 12f + Vector3.up * 0.15f);
        boss.DebugSwordRain();
        var rainStart = Time.time; var rainCapture = false; var peakRain = 0;
        until = Time.time + 22f;
        do
        {
            peakRain = Mathf.Max(peakRain, RainStrike.ActiveCount);
            if (!rainCapture && Time.time >= rainStart + 4f) { rainCapture = true; CaptureSignature("SwordRain"); }
            yield return null;
        } while (bossMode.GetValue(boss).ToString() == "Sequence" && Time.time < until);
        smokeNotes.Add((Time.time < until ? "COMPLETED " : "TIMEOUT ") + "ThousandBladeJudgment; peak live strikes " + peakRain);
        WardenHazard.ClearAll();
        for (var phase = 2; phase <= 3; phase++)
        {
            var count = boss.DebugSignatureMoveCount();
            for (var i = 0; i < count; i++)
            {
                var r = phase == 2 ? 27f : 18f;
                var direction = Quaternion.AngleAxis(i * 45f, Vector3.up) * arena.transform.forward;
                Place(player.transform, arena.Center + direction * r + Vector3.up * 0.15f);
                hp.Heal();
                var name = boss.DebugNextMove();
                smokeNotes.Add("START " + name);
                var attackStart = Time.time; var captured = false; var checkedRift = false;
                until = Time.time + 22f;
                do
                {
                    var rift = Object.FindFirstObjectByType<WorldRift>();
                    if (rift != null && !checkedRift)
                    {
                        checkedRift = true;
                        var mesh = rift.GetComponent<MeshFilter>().sharedMesh;
                        var vertices = mesh.vertices; var triangles = mesh.triangles; var area = 0f;
                        for (var tri = 0; tri < triangles.Length; tri += 3)
                            area += Vector3.Cross(vertices[triangles[tri + 1]] - vertices[triangles[tri]], vertices[triangles[tri + 2]] - vertices[triangles[tri]]).magnitude * 0.5f;
                        var fraction = area / (Mathf.PI * rift.Band.Radius * rift.Band.Radius);
                        smokeNotes.Add("Live rupture warning mesh: " + (Mathf.Abs(fraction - 1f / 3f) < 0.002f ? "PASS " : "FAIL ") + fraction.ToString("P2") + " floor coverage");
                    }
                    if (!captured && Time.time >= attackStart + 2.2f && (name.StartsWith("ImpalersRing") || name.StartsWith("Worldsplitter")))
                    { captured = true; CaptureSignature(name.Split(' ')[0] + "_Phase" + phase); }
                    yield return null;
                } while (bossMode.GetValue(boss).ToString() == "Sequence" && Time.time < until);
                smokeNotes.Add((Time.time < until ? "COMPLETED " : "TIMEOUT ") + name);
                File.WriteAllLines("Tools/WardenReview/LiveSmokeReview.txt", smokeNotes);
                WardenHazard.ClearAll();
            }
            if (phase == 2)
            {
                Place(player.transform, arena.Center - arena.transform.forward * 16f + Vector3.up * 0.15f);
                boss.DebugStage(2);
                until = Time.time + 40f;
                while ((!arena.Shattered || bossMode.GetValue(boss).ToString() == "Sequence") && Time.time < until) yield return null;
                smokeNotes.Add("Collapse transition: " + (arena.Shattered ? "PASS: surviving radius " + arena.CombatRadius : "FAIL"));
                CaptureViews();
                foreach (var viewName in new[] { "Entrance", "Combat", "Overview" })
                    File.Copy("Tools/WardenReview/" + viewName + "_Live.png", "Tools/WardenReview/" + viewName + "_Shattered.png", true);
            }
        }
        boss.DebugStage(3);
        until = Time.time + 22f;
        while (Time.time < until) yield return null;
        CaptureViews();
        foreach (var viewName in new[] { "Entrance", "Combat", "Overview" })
            File.Copy("Tools/WardenReview/" + viewName + "_Live.png", "Tools/WardenReview/" + viewName + "_Finale.png", true);
        smokeNotes.Add("Finale: triggered and rendered; Core interaction was not executed by this smoke review.");
        hp.ConfigureMax(originalMax);
        until = Time.time + 2f;
        while (Time.time < until) yield return null;
        player.GetComponent<PlayerState>().IsInvulnerable = false;
        hp.TakeDamage(hp.Max + 1f, boss.transform.position);
        until = Time.time + 12f;
        while (Time.time < until) yield return null;
        smokeNotes.Add("Player death/reset: " + (!hp.IsDead && !arena.Shattered && bossMode.GetValue(boss).ToString() == "Dormant" ? "PASS: player revived, arena restored, boss dormant" : "FAIL / inspect state"));
        smokeNotes.Add("New hazard cleanup after death: " + (Object.FindObjectsByType<WorldRift>(FindObjectsSortMode.None).Length == 0 && RainStrike.ActiveCount == 0
            && Object.FindObjectsByType<SpectralBlade>(FindObjectsSortMode.None).Length == 0 ? "PASS: no summoned weapons, rain or rupture remain" : "FAIL: inspect live hazards"));
    }

    private static void CaptureSignature(string name)
    {
        CaptureViews();
        foreach (var view in new[] { "Combat", "Overview" })
            File.Copy("Tools/WardenReview/" + view + "_Live.png", "Tools/WardenReview/" + name + "_" + view + ".png", true);
    }

    [MenuItem("Tools/Project Restart/Warden/Sample Arena Frame Time (Play Mode)")]
    public static void SampleFrameTime()
    {
        if (!EditorApplication.isPlaying) return;
        var arena = Object.FindFirstObjectByType<CoreSanctum>();
        if (arena == null) return;
        EditorApplication.update -= SampleFrame;
        frameSamples.Clear(); lastFrame = -1; warmFrames = 90;
        benchmarkLabel = arena.OuterRadius < 20f ? "Before" : "BurningKingdom";
        EditorApplication.update += SampleFrame;
        Debug.Log("[WardenArena] Sampling 300 frames after 90 warm-up frames. Keep Game view, resolution and camera unchanged.");
    }

    private static void SampleFrame()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= SampleFrame; return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (warmFrames-- > 0) return;
        frameSamples.Add(Time.unscaledDeltaTime * 1000f);
        if (frameSamples.Count < 300) return;
        EditorApplication.update -= SampleFrame;
        var sorted = frameSamples.OrderBy(f => f).ToArray();
        var text = $"{benchmarkLabel}: mean {frameSamples.Average():F2} ms; median {sorted[150]:F2} ms; p95 {sorted[284]:F2} ms; 300 frames; {Screen.width}x{Screen.height}; quality {QualitySettings.GetQualityLevel()}.\nEditor Game view sample; includes editor overhead and encounter state.\n";
        Directory.CreateDirectory("Tools/WardenReview");
        File.WriteAllText("Tools/WardenReview/FrameTime_" + benchmarkLabel + ".txt", text);
        Debug.Log("[WardenArena] " + text);
    }
}
