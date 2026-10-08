using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Aldren's story beats. Combat levitation never invokes this camera.</summary>
public sealed partial class BossLord
{
    private WardenRoyalGate royalGate;
    private WardenRelicArmour relicArmour;
    private Vector3 CourtForward => Sanctum != null ? Sanctum.transform.forward : Vector3.forward;
    private Vector3 CourtRight => Vector3.Cross(Vector3.up, CourtForward);
    private Vector3 VioletChest => playerLoco != null && playerLoco.BodyAnimator != null && playerLoco.BodyAnimator.isHuman
        ? (playerLoco.BodyAnimator.GetBoneTransform(HumanBodyBones.Chest)?.position ?? player.position + Vector3.up * 1.3f) + player.forward * 0.13f
        : player != null ? player.position + Vector3.up * 1.3f : ArenaCenter;

    private void PrepareAldrenCourt()
    {
        if (Sanctum == null) return;
        displayName = "KING ALDREN — THE LAST WARDEN";
        royalGate = Sanctum.GetComponent<WardenRoyalGate>() ?? Sanctum.gameObject.AddComponent<WardenRoyalGate>();
        royalGate.Build(Sanctum);
        relicArmour = GetComponent<WardenRelicArmour>() ?? gameObject.AddComponent<WardenRelicArmour>();
        relicArmour.Init(bossAnimator, Sanctum);
        if (mode != Mode.Dormant) return;
        home = Sanctum.Center + CourtForward * (Sanctum.OuterRadius - 5f);
        transform.SetPositionAndRotation(home, Quaternion.LookRotation(CourtForward));
        body.SetCore(WardenBody.CoreMode.Glimmer);
        body.NarrativeEmission(0.12f);
        body.PlantOpeningSword(FloorPoint(home + CourtRight * 1.2f));
        SyncSword();
    }

    private void VioletPulse(float intensity = 1f)
    {
        var p = VioletChest;
        WardenFx.Pulse(p, ToCam(p), 0.08f, 0.48f * intensity, 0.42f, WardenFx.PurpleBright, 1f, WardenFx.CoreSides);
        WardenFx.Converge(p, 6, 0.65f, 0.22f, WardenFx.Purple);
        WardenAudio.Play("pulse", p, 0.6f, 1.3f);
        PostPulse.Pulse(0.3f, 0.3f);
    }
    private float StoryHeight => Mathf.Max(2f, BodyHeight);
    private Transform StoryChest => bossAnimator != null && bossAnimator.isHuman
        ? bossAnimator.GetBoneTransform(HumanBodyBones.UpperChest) ?? bossAnimator.GetBoneTransform(HumanBodyBones.Chest) : transform;
    private Transform StoryHead => bossAnimator != null && bossAnimator.isHuman ? bossAnimator.GetBoneTransform(HumanBodyBones.Head) : transform;
    private BossCinematics.Key Shot(float t, Vector3 position, Vector3 look, float fov = 48f, bool cut = true)
        => new BossCinematics.Key(t, position, look, fov) { cut = cut };
    private BossCinematics.Key CloseShot(float t, Transform focus, Vector3 cameraOffset, float fov, Vector3 lookOffset = default)
        => new BossCinematics.Key(t, focus.position + cameraOffset, focus.position + lookOffset, fov)
        { cut = true, focus = focus, anchor = focus, anchorOffset = cameraOffset, focusOffset = lookOffset };
    private IEnumerator StoryWait(float seconds)
    {
        var t = 0f;
        while (t < seconds && !BossCinematics.Skipping) { t += Time.unscaledDeltaTime; yield return null; }
    }
    private IEnumerator FinishStory(bool keepPose = false)
    {
        while (BossCinematics.Playing) yield return null;
        if (!keepPose) { pose?.LookAt(Vector3.zero, 0f); pose?.Clear(0.3f); }
    }
    private IEnumerator WalkProtagonist(Vector3 destination, float seconds)
    {
        if (player == null) yield break;
        // Only narratively walk on supported floor. Never force a cinematic over a gap.
        if (!WardenHazard.FloorAt(destination + Vector3.up * 2f, 5f, out var floor)) yield break;
        var from = player.position;
        destination.y = floor.y;
        var direction = FlatDir(destination - from);
        var anim = playerLoco != null ? playerLoco.BodyAnimator : null;
        if (anim != null) anim.SetFloat("Speed", 1f / 3f);
        var t = 0f;
        while (t < seconds && !BossCinematics.Skipping)
        {
            t += Time.unscaledDeltaTime;
            player.SetPositionAndRotation(Vector3.Lerp(from, destination, Mathf.Clamp01(t / seconds)), Quaternion.LookRotation(direction));
            yield return null;
        }
        player.SetPositionAndRotation(destination, Quaternion.LookRotation(direction));
        if (anim != null) anim.SetFloat("Speed", 0f);
    }

    private IEnumerator AldrenIntro()
    {
        inTransition = true; health.Invulnerable = true;
        GameHud.BossClear(); WardenAudio.Bed(false);
        var b = FloorPoint(transform.position); var f = CourtForward; var r = CourtRight;
        var p = player != null ? player.position : ArenaCenter - f * 27f;
        var heroChest = playerLoco != null && playerLoco.BodyAnimator != null && playerLoco.BodyAnimator.isHuman
            ? playerLoco.BodyAnimator.GetBoneTransform(HumanBodyBones.Chest) : player;
        Play(LocomotionId, 0.3f); SetSpeed(0f);
        royalGate?.OpenEntrance();
        BossCinematics.PlayWorld(transform, new[]
        {
            Shot(0f, p - f * 4.2f + Vector3.up * 2.2f, b + Vector3.up * StoryHeight * 0.65f, 57f),
            Shot(2.8f, p - f * 1.6f + Vector3.up * 2.2f, b + Vector3.up * StoryHeight * 0.65f, 57f, false),
            Shot(3.2f, b - f * 6f + r * 2.7f + Vector3.up * StoryHeight * 0.8f, b + Vector3.up * StoryHeight * 0.65f, 48f),
            CloseShot(4.6f, heroChest, f * 1.15f + r * 0.3f, 30f, f * 0.13f),
            CloseShot(6.2f, StoryHead, r * 3.1f - f * 0.3f + Vector3.up * 0.12f, 38f, -Vector3.up * 0.15f),
            Shot(8f, b - f * 5.8f - r * 3f + Vector3.up * StoryHeight * 0.8f, b + Vector3.up * StoryHeight * 0.65f, 48f),
            Shot(12f, b - f * 5.2f - r * 2.8f + Vector3.up * StoryHeight * 0.75f, b + Vector3.up * StoryHeight * 0.65f, 48f, false),
            Shot(14.5f, p - f * 1.4f + Vector3.up * 2.2f, b + Vector3.up * StoryHeight * 0.65f, 57f)
        });
        yield return WalkProtagonist(p + f * 2.6f, 2.8f);
        yield return StoryWait(0.6f);
        VioletPulse();
        pose?.LookAt(VioletChest, 1f);
        yield return StoryWait(1.7f);
        body.Beat(0.8f); WardenAudio.Play("thump", Chest, 0.65f, 0.7f);
        WardenFx.Pulse(Chest, ToCam(Chest), 0.05f, 0.65f, 0.6f, WardenFx.Crimson, 1f, WardenFx.CoreSides);
        VioletPulse(1.2f);
        yield return StoryWait(1.4f);
        body.TakeOpeningSword(); SyncSword();
        Play(DrawIntroId, 0.25f, 0.65f);
        WardenAudio.Play("metal", Chest, 0.6f, 0.7f);
        yield return StoryWait(1.5f);
        var t = 0f;
        while (t < 2.3f && !BossCinematics.Skipping) { t += Time.unscaledDeltaTime; Face(ToPlayerFlat, Time.unscaledDeltaTime, 85f); yield return null; }
        Play(LocomotionId, 0.3f); SetSpeed(0f); blade.Glint(0.7f);
        yield return FinishStory();
        health.Invulnerable = false; inTransition = false;
        body.NarrativeEmission(1f);
        GameHud.Boss(health, displayName, phaseAt); WardenAudio.Bed(true);
        // A full second of control before pursuit.
        yield return Wait(1f);
    }

    private IEnumerator AldrenPhaseTwo()
    {
        inTransition = true; health.Invulnerable = true; GameHud.BossClear(); WardenAudio.Bed(false);
        var b = FloorPoint(transform.position); var f = FlatDir(transform.forward); var r = transform.right;
        BossCinematics.PlayWorld(transform, new[]
        {
            Shot(0f, b + f * 5.8f + r * 3f + Vector3.up * StoryHeight * 0.8f, b + Vector3.up * StoryHeight * 0.65f, 48f),
            CloseShot(1.3f, StoryChest, f * 3.7f - r * 1.8f + Vector3.up * 0.3f, 43f),
            Shot(2.6f, b + f * 6.2f - r * 3f + Vector3.up * StoryHeight, b + Vector3.up * StoryHeight * 0.65f, 52f),
            Shot(3.5f, b + f * 6f - r * 3f + Vector3.up * StoryHeight * 0.85f, b + Vector3.up * StoryHeight * 0.6f, 52f, false)
        }, 0.25f, 0.5f);
        Play(StaggerId, 0.12f, 1f);
        var fallen = body.DropHeldSword();
        if (fallen != null) StartCoroutine(FallWeapon(fallen, b + r * 1.1f, 0.6f));
        yield return StoryWait(0.55f);
        body.SetCore(WardenBody.CoreMode.Glimmer); body.Beat(1.3f);
        WardenAudio.Play("thump", Chest, 1f, 0.8f);
        relicArmour?.Cracks(0.3f);
        Play(LocomotionId, 0.2f); pose?.Set(WardenPose.Kind.SuppressCore, 0.18f);
        pose?.LookAt(Chest, 0.7f);
        Sanctum?.Instability(0.3f); Sanctum?.CrackPillars(); body.SetOrbit(0.3f);
        WardenFx.Shards(b, 12, 1.5f, WardenFx.StoneCol, true, 1.4f, 2f, Vector3.up);
        yield return StoryWait(1.15f);
        body.Beat(1.5f); relicArmour?.Cracks(0.65f); body.ShedArmour(9);
        WardenFx.Ring(b + Vector3.up * 0.05f, Vector3.up, 0.3f, 13f, 0.45f, WardenFx.Crimson, 0.14f);
        // This narrative recoil is harmless and respects the floor footprint.
        if (player != null && PlayerDistance < 13f)
            yield return WalkProtagonist(Sanctum != null ? Sanctum.ClampToPlatform(player.position - ToPlayerFlat * -1.8f, 1f) : player.position + ToPlayerFlat * 1.8f, 0.22f);
        BeginLevitate();
        yield return LiftTo(0.65f, 0.4f);
        pose?.Clear(0.15f);
        for (var i = 0; i < 5; i++)
        {
            var s = SpectralBlade.Spawn(ArsenalKind.Greatsword, i, 3.2f, Chest - f * 1.2f + r * (i - 2) * 0.65f,
                Quaternion.identity, transform, 0.15f, false);
            s.Dissolve(0.65f);
        }
        yield return StoryWait(0.4f); SetY(floorY); EndLevitate();
        body.TakeOpeningSword(); SyncSword();
        Play(LocomotionId, 0.2f); SetSpeed(0f);
        if (fallen != null) Destroy(fallen.gameObject);
        WardenFx.Dust(b, 16, 2.4f, 1.3f); WardenAudio.Play("slam", b, 0.8f, 0.6f);
        yield return FinishStory();
        phase = 1; health.Invulnerable = false; inTransition = false;
        GameHud.Boss(health, displayName, phaseAt); WardenAudio.Bed(true);
    }

    private IEnumerator AldrenPhaseThree()
    {
        inTransition = true; health.Invulnerable = true; GameHud.BossClear();
        WardenHazard.ClearAll(); WardenAudio.Bed(false); Mood(0f); Sanctum?.Instability(0f);
        body.SetOrbit(0f); body.SetCore(WardenBody.CoreMode.Hidden); pose?.Kill();
        body.NarrativeEmission(0f);
        var b = FloorPoint(transform.position); var f = FlatDir(transform.forward); var r = transform.right;
        // Collapse is staged on the surviving floor even if the last blow landed at an outer edge.
        if (Sanctum != null)
        {
            var radial = Vector3.ProjectOnPlane(b - Sanctum.Center, Vector3.up);
            b = Sanctum.Center + Vector3.ClampMagnitude(radial, Sanctum.PlatformRadius - ArenaMargin);
            transform.position = b;
        }
        var p = player != null ? player.position : b + f * 8f;
        BossCinematics.PlayWorld(transform, new[]
        {
            Shot(0f, b + f * 5f + r * 3f + Vector3.up * 1.8f, b + Vector3.up * 0.9f, 48f),
            Shot(2.5f, p - FlatDir(b - p) * 3f + Vector3.up * 1.8f, b + Vector3.up * 0.9f, 48f),
            Shot(4.5f, p + FlatDir(b - p) * 1.2f + r * 0.35f + Vector3.up * 1.35f, VioletChest, 32f),
            CloseShot(6.3f, StoryChest, f * 3.8f + r * 2.1f + Vector3.up * 0.2f, 44f),
            Shot(9f, b + f * 6f - r * 4f + Vector3.up * StoryHeight * 0.9f, b + Vector3.up * StoryHeight * 0.65f, 52f),
            Shot(12.2f, b - f * 5f - r * 4f + Vector3.up * 2.8f, b + f * 1.4f + Vector3.up * 2f, 56f),
            Shot(15.3f, ArenaCenter - CourtForward * 22f + CourtRight * 12f + Vector3.up * 12f, ArenaCenter + Vector3.up * 2f, 66f),
            Shot(18f, b + f * 6.5f + r * 4f + Vector3.up * StoryHeight * 0.9f, b + Vector3.up * StoryHeight * 0.7f, 49f),
            Shot(20.3f, p - FlatDir(b - p) * 4f + Vector3.up * 2.3f, b + Vector3.up * 1.5f, 56f)
        });
        if (grounding != null) grounding.enabled = false;
        Play(LocomotionId, 0.1f); pose?.Set(WardenPose.Kind.Kneel, 0.45f); body.BreakP2Sword(); SyncSword();
        WardenAudio.Play("thud", b, 0.6f, 0.6f); yield return StoryWait(2f);
        if (PlayerDistance > 6f) yield return WalkProtagonist(Vector3.Lerp(p, b, 0.12f), 1.8f);
        else yield return StoryWait(1.8f);
        for (var i = 0; i < 3; i++) { VioletPulse(1.3f); yield return StoryWait(0.38f); }
        yield return StoryWait(0.6f);
        Play(LocomotionId, 0.2f);
        WardenFx.Cracks(b, 8, Sanctum != null ? Sanctum.CombatRadius : 21f, WardenFx.Crimson, 0.18f, 3f);
        WardenAudio.Play("stone", b, 1f, 0.6f); Sanctum?.Thump(3, b);
        body.SplitChest(); pose?.Set(WardenPose.Kind.SuppressCore, 0.25f); pose?.LookAt(Chest, 0.8f);
        if (grounding != null) grounding.enabled = true;
        body.NarrativeEmission(1f);
        yield return StoryWait(1.6f);
        body.ShedArmour(18); body.SetOrbit(1f); relicArmour?.Cracks(1f);
        if (relicArmour != null) StartCoroutine(relicArmour.Assemble(3.2f));
        Sanctum?.Instability(0.7f);
        yield return StoryWait(3.2f);
        pose?.Clear(0.2f); body.RiseGreatsword(b + f * 1.4f, 1.7f);
        yield return StoryWait(1.7f);
        Play(GreatswordPullId, 0.25f, 0.8f);
        yield return StoryWait(0.7f); body.GrabGreatsword(); SyncSword();
        blade.Glint(1.1f); pose?.Plant(b + f * 1.2f, 0.2f);
        WardenFx.Dust(b + f * 1.2f, 18, 2.6f, 1.6f); WardenAudio.Play("slam", b, 1f, 0.55f);
        yield return StoryWait(0.7f);
        StartCoroutine(GrowTo(1.15f, 1.1f));
        pose?.Clear(0.2f); Play(WorldsplitterId, 0.15f, 0.9f);
        yield return StoryWait(0.8f); pose?.Set(WardenPose.Kind.Overhead, 0.15f);
        yield return StoryWait(0.5f); pose?.Clear(0.04f); AnimSpeed(1.5f);
        yield return StoryWait(0.35f);
        // A world strike, not a hit on the protagonist.
        Sanctum?.Shatter(b); Sanctum?.ChargeWalls(1f);
        WardenFx.Impact(b + f * 2f, 3f, 0.65f, 0f, 28, 3f, 2f);
        WardenAudio.Play("boom", b, 1f, 0.65f); WardenAudio.Play("sub", b, 1f, 0.85f);
        BossCinematics.Flash(0.12f); phase = 2; poise = corePoiseMax;
        // Put the protagonist on the surviving floor before physics resumes.
        if (player != null && Sanctum != null) player.position = Sanctum.ClampToPlatform(FloorPoint(player.position), 1.2f);
        yield return StoryWait(2f);
        body.SetOrbit(0.3f); Play(LocomotionHeavyId, 0.3f); SetSpeed(0f);
        yield return FinishStory();
        health.Invulnerable = false; inTransition = false; GameHud.Boss(health, displayName, finaleAt); WardenAudio.Bed(true, 0.38f);
        var now = Time.time;
        twin.nextAllowed = now + 3f; flood.nextAllowed = now + 6f; splitter.nextAllowed = now + 9f;
        kingsFall.nextAllowed = now + 13f; guillotine.nextAllowed = now + 11f; ruinous.nextAllowed = now + 16f;
        armory.nextAllowed = now + 18f; grave.nextAllowed = now + 22f;
    }

    private IEnumerator AldrenDesperation()
    {
        var b = FloorPoint(transform.position); var f = FlatDir(transform.forward); var r = transform.right;
        var p = player != null ? FloorPoint(player.position) : b + f * 8f;
        BossCinematics.PlayWorld(transform, new[]
        {
            CloseShot(0f, StoryChest, f * 5f + r * 2.5f + Vector3.up * 0.4f, 48f),
            CloseShot(2f, StoryChest, f * 4.3f - r * 2f + Vector3.up * 0.25f, 44f),
            Shot(4.8f, b + f * 12f - r * 8f + Vector3.up * 7f, b + Vector3.up * 6f, 58f),
            Shot(6f, p - f * 3f + r * 2f + Vector3.up * 2.8f, p + Vector3.up * 1.7f, 49f),
            Shot(7.5f, b + f * 10f + r * 3f + Vector3.up * 5.5f, b + Vector3.up * 7f, 55f)
        }, 0.4f, 0.6f);
        WardenAudio.Bed(false); Play(LocomotionHeavyId, 0.2f);
        pose?.Set(WardenPose.Kind.SuppressCore, 0.15f); pose?.LookAt(Chest, 0.85f);
        yield return StoryWait(1.8f);
        pose?.Clear(0.6f); body.Beat(1.5f); relicArmour?.Cracks(1f);
        WardenAudio.Play("thump", Chest, 1f, 0.65f); Sanctum?.Ascend(1f); body.SetOrbit(1f);
        WardenFx.Shards(b, 20, 3f, WardenFx.StoneCol, true, 1.8f, 3f, Vector3.up);
        yield return LiftTo(7.8f, 2.5f);
        if (player != null)
        {
            var t = 0f;
            while (t < 0.7f && !BossCinematics.Skipping) { t += Time.unscaledDeltaTime; player.position = p + Vector3.up * Mathf.Lerp(0f, 0.8f, t / 0.7f); yield return null; }
            VioletPulse(1.8f); WardenFx.Pulse(VioletChest, Vector3.up, 0.2f, 2f, 0.4f, WardenFx.PurpleBright, 1.2f);
            t = 0f;
            while (t < 0.5f && !BossCinematics.Skipping) { t += Time.unscaledDeltaTime; player.position = p + Vector3.up * Mathf.Lerp(0.8f, 0f, t / 0.5f); yield return null; }
            player.position = p; WardenFx.Dust(p, 10, 2f, 1.3f);
        }
        yield return FinishStory();
        body.SetOrbit(0.5f); pose?.LookAt(Vector3.zero, 0f);
        // A readable gameplay height for the existing Core leap and final approach.
        yield return LiftTo(4.6f, 0.45f);
    }

    private IEnumerator BlinkToAir(Vector3 floor, Vector3 face, float height)
    {
        Play(TeleportOutId, 0.1f, 1.3f); yield return Wait(0.18f);
        BlinkOut(floor); WardenFx.Shards(Chest, 26, 4f, WardenFx.Crimson, false, 1.5f, 0.7f);
        SetVisible(false); SetTangible(false); yield return Wait(0.3f);
        BeginLevitate();
        transform.SetPositionAndRotation(FloorPoint(floor) + Vector3.up * height, Quaternion.LookRotation(FlatDir(face)));
        WardenFx.Converge(Chest, 28, 2.5f, 0.2f, WardenFx.Crimson);
        yield return Wait(0.2f); SetVisible(true); SetTangible(true); body.Beat(1.4f);
        WardenAudio.Play("shatter", Chest, 0.8f, 0.65f);
    }
    private IEnumerator WorldsplitterPursuit()
    {
        if (!WardenHazard.Alive) yield break;
        var away = FlatDir(transform.position - WardenHazard.Feet);
        var destination = WardenHazard.Feet + away * 3.4f;
        if (Sanctum != null) destination = Sanctum.ClampToPlatform(destination, ArenaMargin);
        // Arrival warning precedes teleport, and every cut retains its authored startup.
        var arrival = WardenMark.Circle(FloorPoint(destination), 1.7f, WardenFx.Crimson);
        WardenAudio.Play("chime", destination, 0.7f, 0.65f);
        yield return Wait(0.45f);
        yield return BlinkTo(destination, WardenHazard.Feet - destination);
        EndLevitate(); arrival.Release(0.25f);
        seqRootMotion = true;
        var ids = new[] { ThreeCut1Id, ThreeCut2Id, ThreeCut3Id };
        var from = new[] { 0.2f, 0.14f, 0.55f }; var to = new[] { 0.46f, 0.42f, 0.82f };
        var damage = new[] { 20f, 20f, 28f };
        for (var i = 0; i < 3; i++)
        {
            var id = Play(ids[i], 0.12f, i < 2 ? 1.05f : 1f);
            var swing = Swing(id, from[i], to[i], damage[i], edge: true);
            while (swing.MoveNext())
            {
                if (StateTime(id) < from[i]) Face(ToPlayerFlat, Time.deltaTime, 150f);
                yield return swing.Current;
            }
            yield return Until(id, Mathf.Min(0.92f, to[i] + 0.08f), 0.6f);
        }
        seqRootMotion = false; exposedUntil = Time.time + 1.2f; yield return Wait(1.2f);
    }

    private IEnumerator FallWeapon(Transform sword, Vector3 ground, float seconds)
    {
        if (sword == null) yield break;
        var from = sword.position; var rot = sword.rotation;
        var goal = Quaternion.FromToRotation(sword.up, CourtRight) * rot;
        var t = 0f;
        while (t < seconds && sword != null && !BossCinematics.Skipping)
        {
            t += Time.unscaledDeltaTime; var k = Mathf.Clamp01(t / seconds);
            sword.position = Vector3.Lerp(from, ground + Vector3.up * 0.22f, k * k);
            sword.rotation = Quaternion.Slerp(rot, goal, k); yield return null;
        }
        if (sword != null) { sword.position = ground + Vector3.up * 0.22f; sword.rotation = goal; }
        WardenAudio.Play("slam", ground, 1f, 0.55f); WardenFx.Dust(ground, 20, 3f, 1.8f); WardenFx.Shake(0.35f);
    }

    private IEnumerator AldrenDeath()
    {
        WardenHazard.ClearAll(); CorePrompt(false); playerAttack?.Cancel();
        // The aerial interaction owned these flags before the ending camera.
        // Its handoff baseline must be normal gameplay, so the final blend cannot leave a rooted player.
        if (playerState != null) { playerState.IsRooted = false; playerState.IsInvulnerable = false; }
        WardenAudio.StopLoop(drone); drone = null; WardenAudio.Bed(false);
        var b = FloorPoint(transform.position); var f = FlatDir(transform.forward); var r = transform.right;
        Play(LocomotionHeavyId, 0.05f); pose?.Clear(0.05f);
        if (grounding != null) grounding.enabled = false;
        body.ExposeDyingCore();
        var core = body.CorePosition;
        BossCinematics.PlayWorld(transform, new[]
        {
            CloseShot(0f, body.CoreTransform, f * 2.7f + r * 1.4f, 38f),
            Shot(1.3f, b + f * 7f - r * 4f + Vector3.up * 3.2f, b + Vector3.up * 2.2f, 54f),
            CloseShot(3.8f, StoryChest, f * 5f + r * 2.7f + Vector3.up * 0.4f, 49f),
            CloseShot(7f, StoryHead, f * 3.7f - r * 2.2f + Vector3.up * 0.2f, 43f, -Vector3.up * 0.25f),
            Shot(10.5f, b + f * 7f - r * 4f + Vector3.up * 3f, b + Vector3.up * 1f, 53f),
            Shot(13.5f, b - CourtForward * 10f + CourtRight * 5f + Vector3.up * 5f, royalGate != null ? royalGate.SealedDoor + Vector3.up * 7f : ArenaCenter + CourtForward * 40f, 58f),
            Shot(18.4f, ArenaCenter + CourtForward * 24f + Vector3.up * 4.5f, royalGate != null ? royalGate.SealedDoor + Vector3.up * 6f : ArenaCenter + CourtForward * 40f, 56f, false)
        }, 0.12f, 0.6f);
        Sanctum?.Freeze(true);
        var heroAnimator = playerLoco != null ? playerLoco.BodyAnimator : null;
        var aerialStrike = Animator.StringToHash("Base Layer.AirStrike3");
        if (heroAnimator != null && heroAnimator.HasState(0, aerialStrike)) heroAnimator.CrossFadeInFixedTime(aerialStrike, 0.03f, 0);
        Shader.SetGlobalFloat("_WardenAftermath", 1f);
        BossCinematics.CoreColours(body, playerLoco != null && playerLoco.BodyAnimator != null && playerLoco.BodyAnimator.isHuman
            ? playerLoco.BodyAnimator.GetBoneTransform(HumanBodyBones.Chest) : player);
        VioletPulse(1.6f); body.Beat(1.5f); WardenAudio.Play("shatter", core, 0.65f, 0.85f);
        yield return StoryWait(0.16f);
        BossCinematics.Flash(0.12f);
        finishing = true; health.Invulnerable = false;
        health.TakeDamage(health.Current + 1f, core, 999f, DamageKind.Crit, playerAttack);
        var fallen = body.DropHeldSword();
        if (fallen != null) StartCoroutine(FallWeapon(fallen, b + r * 1.7f, 0.85f));
        SetTangible(false);
        if (player != null) StartCoroutine(LandProtagonist(b + f * 5f, 1.7f));
        // The weapon reaches the floor before Aldren falls onto one knee.
        yield return StoryWait(0.85f);
        pose?.Set(WardenPose.Kind.Kneel, 1.3f);
        var from = transform.position; var t = 0f;
        while (t < 1.7f && !BossCinematics.Skipping)
        {
            t += Time.unscaledDeltaTime; transform.position = Vector3.Lerp(from, b, Mathf.Clamp01(t / 1.7f)); yield return null;
        }
        transform.position = b;
        EndLevitate(); if (grounding != null) grounding.enabled = false;
        pose?.Set(WardenPose.Kind.Kneel, 0.1f);
        Shader.SetGlobalFloat("_WardenAftermath", 0f);
        yield return StoryWait(0.7f);
        if (player != null)
        {
            player.position = b + f * 5f;
            yield return WalkProtagonist(b + f * 2.6f, 2f);
        }
        for (var i = 1; i <= 4; i++)
        {
            body.QuietShutdown(i / 5f); relicArmour?.Shutdown(i / 5f);
            yield return StoryWait(0.65f);
        }
        pose?.LookAt(VioletChest, 0.9f);
        yield return StoryWait(1.7f);
        body.QuietShutdown(1f); relicArmour?.Shutdown(1f); pose?.LookAt(b, 1f);
        Sanctum?.Extinguish();
        yield return StoryWait(0.8f);
        Shader.SetGlobalFloat("_WardenAftermath", 0f);
        Sanctum?.Crash(3f); StartCoroutine(MoodTo(0f, 2.5f));
        yield return StoryWait(2.1f);
        VioletPulse(0.9f); royalGate?.OpenSealedDoor();
        yield return StoryWait(4.9f); BossCinematics.Black(1f);
        yield return FinishStory(true);
        GameHud.Banner("GREAT ENEMY FELLED", 3.2f); mode = Mode.Dormant;
    }

    private IEnumerator LandProtagonist(Vector3 floor, float seconds)
    {
        var from = player.position;
        var t = 0f;
        while (t < seconds && player != null && !BossCinematics.Skipping)
        {
            t += Time.unscaledDeltaTime; var k = Mathf.Clamp01(t / seconds);
            player.position = Vector3.Lerp(from, floor, k * k); yield return null;
        }
        if (player != null) player.position = floor;
        var anim = playerLoco != null ? playerLoco.BodyAnimator : null;
        var land = Animator.StringToHash("Base Layer.CombatLand");
        if (anim != null && anim.HasState(0, land)) anim.CrossFadeInFixedTime(land, 0.1f, 0);
    }
}

/// <summary>Copies loose cathedral stone into orbit, then attaches it as the corrupted silhouette.</summary>
public sealed class WardenRelicArmour : MonoBehaviour
{
    private Animator anim;
    private CoreSanctum arena;
    private readonly List<Transform> relics = new List<Transform>();
    private readonly List<Transform> bones = new List<Transform>();
    private readonly List<Vector3> offsets = new List<Vector3>();
    private readonly List<LineRenderer> cracks = new List<LineRenderer>();
    private readonly List<Mesh> fragments = new List<Mesh>();
    private Material relicStone, relicMetal, relicCorestone;
    private static readonly HumanBodyBones[] RelicBones = { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
    private static readonly HumanBodyBones[] CrackBones = { HumanBodyBones.LeftShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, HumanBodyBones.Head };
    private float corruption, shutdown;
    private bool assembled;
    public void Init(Animator animator, CoreSanctum sanctum) { anim = animator; arena = sanctum; }
    public void Cracks(float k) => corruption = Mathf.Clamp01(k);
    public void Shutdown(float k) => shutdown = Mathf.Clamp01(k);
    public void ResetVisuals()
    {
        StopAllCoroutines(); foreach (var t in relics) if (t != null) Destroy(t.gameObject);
        foreach (var mesh in fragments) if (mesh != null) Destroy(mesh); fragments.Clear();
        relics.Clear(); bones.Clear(); offsets.Clear(); assembled = false; corruption = shutdown = 0f;
    }
    public IEnumerator Assemble(float seconds)
    {
        if (anim == null || !anim.isHuman || arena == null || assembled) yield break;
        assembled = true;
        var sources = arena.GetComponentsInChildren<MeshFilter>();
        if (relicStone == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            relicStone = new Material(shader) { name = "Aldren ruined masonry", color = new Color(0.28f, 0.25f, 0.24f) };
            relicMetal = new Material(shader) { name = "Aldren torn iron", color = new Color(0.11f, 0.09f, 0.1f) };
            relicMetal.SetFloat("_Metallic", 0.7f);
            relicCorestone = new Material(shader) { name = "Aldren ancient Corestone", color = new Color(0.19f, 0.08f, 0.1f) };
        }
        var starts = new List<Vector3>();
        for (var i = 0; i < 12; i++)
        {
            MeshFilter src = null;
            for (var j = i; j < sources.Length; j += 12)
            {
                var candidate = sources[j];
                var architectural = candidate.name.Contains("Rubble") || candidate.name.Contains("Wall") || candidate.name.Contains("Pillar") || candidate.name.Contains("Archway");
                if (candidate.sharedMesh == null || candidate.sharedMesh.vertexCount > 3500 || candidate.GetComponent<Renderer>() == null
                    || !architectural || Vector3.ProjectOnPlane(candidate.transform.position - arena.Center, Vector3.up).magnitude < arena.PlatformRadius) continue;
                src = candidate; break;
            }
            var bone = anim.GetBoneTransform(RelicBones[i % RelicBones.Length]); if (bone == null) continue;
            var go = new GameObject("Cathedral armour relic " + i); go.transform.SetParent(transform, false);
            // A broken chunk from this architectural location, rather than an
            // entire window, candle or wall compressed onto the body.
            var fragment = Fragment(i); fragments.Add(fragment);
            var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = fragment;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = i < 4 ? relicStone : i < 8 ? relicMetal : relicCorestone;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one;
            var start = src != null ? src.transform.position : arena.Center + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * arena.CombatRadius;
            starts.Add(start); relics.Add(go.transform); bones.Add(bone);
            offsets.Add(new Vector3((i % 2 == 0 ? -1f : 1f) * (i < 6 ? 0.18f : 0.24f), 0.04f, -0.08f));
        }
        var t = 0f;
        while (t < seconds && !BossCinematics.Skipping)
        {
            t += Time.unscaledDeltaTime; var k = Mathf.Clamp01(t / seconds);
            for (var i = 0; i < relics.Count; i++)
            {
                var end = bones[i].position + transform.rotation * offsets[i];
                var orbit = transform.position + Vector3.up * 2f + Quaternion.Euler(0f, t * 120f + i * 30f, 0f) * Vector3.forward * 3f;
                relics[i].position = k < 0.6f ? Vector3.Lerp(starts[i], orbit, Mathf.SmoothStep(0f, 1f, k / 0.6f)) : Vector3.Lerp(orbit, end, (k - 0.6f) / 0.4f);
                relics[i].rotation = Quaternion.Euler(t * 45f, i * 47f + t * 90f, i * 32f);
            }
            yield return null;
        }
        for (var i = 0; i < relics.Count; i++)
        {
            var scale = relics[i].lossyScale;
            relics[i].SetParent(bones[i], true); relics[i].position = bones[i].position + transform.rotation * offsets[i];
            relics[i].localScale = new Vector3(scale.x / bones[i].lossyScale.x, scale.y / bones[i].lossyScale.y, scale.z / bones[i].lossyScale.z);
        }
    }
    private void LateUpdate()
    {
        if (anim == null || !anim.isHuman) return;
        while (cracks.Count < 4)
        {
            var go = new GameObject("Armour crimson fracture"); go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = WardenFx.GlowMaterial; line.useWorldSpace = true;
            line.positionCount = 4; line.startWidth = 0.035f; line.endWidth = 0.015f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; cracks.Add(line);
        }
        for (var i = 0; i < cracks.Count; i++)
        {
            var bone = anim.GetBoneTransform(CrackBones[i]); var on = corruption > i * 0.18f && shutdown < (i + 1f) / 5f;
            cracks[i].enabled = on && bone != null; if (!on || bone == null) continue;
            var p = bone.position + transform.forward * (i == 2 ? 0.23f : 0.14f);
            for (var j = 0; j < 4; j++) cracks[i].SetPosition(j, p + transform.right * ((j % 2 == 0 ? -1f : 1f) * 0.045f) + Vector3.up * (j - 1.5f) * 0.09f);
            cracks[i].startColor = cracks[i].endColor = WardenFx.Glow(WardenFx.Crimson, corruption);
        }
    }
    private static Mesh Fragment(int variant)
    {
        var width = variant < 4 ? 0.48f : 0.25f;
        var height = variant < 4 ? 0.34f : 0.6f;
        var depth = variant < 4 ? 0.25f : 0.14f;
        var corners = new[] { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(0.5f,-0.4f,-0.5f), new Vector3(0.4f,0.5f,-0.4f), new Vector3(-0.35f,0.35f,-0.5f),
            new Vector3(-0.4f,-0.5f,0.5f), new Vector3(0.5f,-0.4f,0.35f), new Vector3(0.35f,0.4f,0.5f), new Vector3(-0.5f,0.5f,0.25f) };
        var indices = new[] { 0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5 };
        var vertices = new Vector3[indices.Length]; var triangles = new int[indices.Length];
        for (var i = 0; i < indices.Length; i++) { vertices[i] = Vector3.Scale(corners[indices[i]], new Vector3(width, height, depth)); triangles[i] = i; }
        var mesh = new Mesh { name = "Aldren fractured court chunk " + variant };
        mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }
    private void OnDestroy()
    {
        foreach (var mesh in fragments) if (mesh != null) Destroy(mesh);
        if (relicStone != null) Destroy(relicStone); if (relicMetal != null) Destroy(relicMetal); if (relicCorestone != null) Destroy(relicCorestone);
    }
}
