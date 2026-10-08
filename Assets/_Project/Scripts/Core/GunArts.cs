using UnityEngine;

/// <summary>
/// Gun arts (the Q slots): while an art with <see cref="WeaponArt.guns"/> runs,
/// pistols appear in the hands (one or two), the equipped blade stows, and
/// <see cref="Fire"/> launches each authored <see cref="GunShot"/> as an
/// <see cref="ArtProjectile"/> bullet from that hand's muzzle.
///
/// Aim comes from the animation itself: the barrel follows the hand
/// (wrist → middle knuckle, thumb side up), so the Around Attack spins spray in
/// whatever direction the arms point. Bullets fly level and bend toward the
/// nearest enemy inside <see cref="WeaponArt.aimAssistCone"/> (lock target first).
///
/// Model: <c>Resources/Weapons/GunModel</c> if present (grip at the origin,
/// barrel along +Z, top along +Y, optional child "Muzzle"); otherwise a
/// procedural placeholder pistol. Auto-added by AttackController — no scene wiring.
/// </summary>
[DefaultExecutionOrder(95)] // after WeaponSocket (80): pose on the animated hand, stow wins
public sealed class GunProps : MonoBehaviour
{
    public const string ModelResource = "Weapons/GunModel";
    private const float ForearmRef = 0.26f;  // adult forearm length the placeholder is sized for
    private const float HideGrace = 0.15f;   // keeps the guns out across combo-step handoffs

    private sealed class Gun
    {
        public Transform root, muzzle;
        public bool right;
    }

    private AttackController attack;
    private WeaponSocket socket;
    private TraversalEffects fx;
    private Animator animator;
    private readonly Gun[] guns = new Gun[2]; // 0 = right hand, 1 = left hand
    private bool stowedByUs;
    private float hideAt = -1f;
    private GunHold shown;

    private static GameObject model;
    private static bool modelLooked;
    private static Material bodyMat, accentMat, tracerMat;
    private static readonly Collider[] nearby = new Collider[64];

    private void Awake()
    {
        attack = GetComponent<AttackController>();
        socket = GetComponent<WeaponSocket>();
        fx = GetComponent<TraversalEffects>();
    }

    private void OnDisable()
    {
        SetShown(GunHold.None);
    }

    private void OnDestroy()
    {
        foreach (var g in guns)
            if (g != null && g.root != null) Destroy(g.root.gameObject);
    }

    private Animator Rig()
    {
        if (animator != null && animator.isActiveAndEnabled) return animator;
        animator = null;
        foreach (var a in GetComponentsInChildren<Animator>())
            if (a.enabled && a.avatar != null && a.avatar.isHuman && a.runtimeAnimatorController != null)
            { animator = a; break; }
        return animator;
    }

    private void LateUpdate()
    {
        var art = attack != null && attack.IsAttacking ? attack.ActiveArt : null;
        var want = art != null ? art.guns : GunHold.None;
        if (want != GunHold.None) hideAt = Time.time + HideGrace;
        else if (shown != GunHold.None && Time.time < hideAt) want = shown;
        SetShown(want);
        if (shown == GunHold.None) return;
        Pose(0);
        if (shown == GunHold.Two) Pose(1);
    }

    private void SetShown(GunHold hold)
    {
        if (hold == shown) return;
        var was = shown;
        shown = hold;
        for (var i = 0; i < 2; i++)
        {
            var on = hold == GunHold.Two || (hold == GunHold.One && i == 0);
            if (on && guns[i] == null) guns[i] = Build(i == 0);
            if (guns[i] == null || guns[i].root.gameObject.activeSelf == on) continue;
            if (on) Pose(i);
            guns[i].root.gameObject.SetActive(on);
            // Same forge puff the blade uses on draw/sheathe, so the pistols never pop.
            if (fx != null && Application.isPlaying) fx.WeaponFlash(guns[i].root.position);
        }
        // The blade stows while any gun is out; only release a stow we made
        // (the flask owns the same switch for sips).
        if (socket != null)
        {
            if (hold != GunHold.None && !socket.Stowed) { socket.Stowed = true; stowedByUs = true; }
            else if (hold == GunHold.None && was != GunHold.None && stowedByUs) { socket.Stowed = false; stowedByUs = false; }
        }
    }

    private void Pose(int i)
    {
        var g = guns[i];
        var rig = Rig();
        if (g == null || rig == null) return;
        var right = g.right;
        var hand = rig.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        var fore = rig.GetBoneTransform(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        if (hand == null || fore == null) return;
        var mid = rig.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        var thumb = rig.GetBoneTransform(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal);

        var forearm = hand.position - fore.position;
        var scale = Mathf.Clamp(forearm.magnitude / ForearmRef, 0.3f, 4f);
        var axis = (mid != null ? mid.position - hand.position : forearm).normalized;
        // Pistol top = thumb side; without finger bones fall back to world up.
        var up = thumb != null ? Vector3.ProjectOnPlane(thumb.position - hand.position, axis) : Vector3.zero;
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Vector3.up, axis);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(transform.forward, axis);
        var palm = hand.position + axis * (mid != null ? Vector3.Distance(hand.position, mid.position) * 0.5f : 0.045f * scale);
        g.root.SetPositionAndRotation(palm, Quaternion.LookRotation(axis, up.normalized));
        g.root.localScale = Vector3.one * scale;
    }

    // ------------------------------------------------------------------ firing

    /// <summary>Fires one authored shot. Called by AttackController.TickArt at
    /// the shot's normalized time.</summary>
    public void Fire(WeaponArt art, GunHand hand, Transform lockTarget, float poise)
    {
        if (art == null || art.projectile == null) return;
        if (shown == GunHold.None) SetShown(art.guns);
        if (hand == GunHand.Both)
        {
            FireFrom(0, art, lockTarget, poise);
            if (art.guns == GunHold.Two) FireFrom(1, art, lockTarget, poise);
            return;
        }
        // A one-gun art fires every shot from the right-hand pistol.
        FireFrom(hand == GunHand.Left && art.guns == GunHold.Two ? 1 : 0, art, lockTarget, poise);
    }

    private void FireFrom(int i, WeaponArt art, Transform lockTarget, float poise)
    {
        var g = guns[i];
        if (g == null) return;
        Pose(i);
        var origin = g.muzzle.position;
        var flat = Vector3.ProjectOnPlane(g.muzzle.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
        flat.Normalize();

        var target = Assist(origin, flat, art, lockTarget);
        var dir = flat;
        if (target != null)
        {
            var aimAt = target.position + Vector3.up * 1.0f;
            var to = aimAt - origin;
            if (to.sqrMagnitude > 0.01f) dir = to.normalized;
        }
        var bullet = ArtProjectile.Launch(art.projectile, origin, dir, target, transform, poise);
        if (bullet != null) Tracer(bullet);
        if (fx != null) fx.HitFlash(origin, CoreConduit.Bright, dir, 0.3f);
        SfxBank.Play("gun.shot", origin);
    }

    /// <summary>Nearest living enemy inside the art's cone around the arm's
    /// aim — the lock target wins whenever it sits inside 1.5× the cone.</summary>
    private Transform Assist(Vector3 origin, Vector3 flat, WeaponArt art, Transform lockTarget)
    {
        var cone = art.aimAssistCone;
        if (cone <= 0f) return null;
        if (lockTarget != null && FlatAngle(origin, flat, lockTarget.position) <= cone * 1.5f
            && (lockTarget.position - origin).sqrMagnitude <= art.shotRange * art.shotRange)
            return lockTarget;
        Transform best = null;
        var bestScore = float.MaxValue;
        var count = Physics.OverlapSphereNonAlloc(origin, art.shotRange, nearby, ~0, QueryTriggerInteraction.Ignore);
        for (var k = 0; k < count; k++)
        {
            var h = nearby[k].GetComponentInParent<Health>();
            if (h == null || h.IsDead || h.transform.IsChildOf(transform)) continue;
            var angle = FlatAngle(origin, flat, h.transform.position);
            if (angle > cone) continue;
            // Angle dominates; distance breaks ties so the closest of a pack wins.
            var score = angle + Vector3.Distance(origin, h.transform.position) * 0.5f;
            if (score < bestScore) { bestScore = score; best = h.transform; }
        }
        return best;
    }

    private static float FlatAngle(Vector3 origin, Vector3 flat, Vector3 point)
    {
        var to = Vector3.ProjectOnPlane(point - origin, Vector3.up);
        return to.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(flat, to);
    }

    private static void Tracer(GameObject bullet)
    {
        if (tracerMat == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            tracerMat = new Material(shader) { name = "GunTracer (runtime)" };
        }
        var trail = bullet.AddComponent<TrailRenderer>();
        trail.sharedMaterial = tracerMat;
        trail.time = 0.07f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(1f, 0f));
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(CoreConduit.Bright, 0.35f), new GradientColorKey(CoreConduit.Main, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) },
        };
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
    }

    // ------------------------------------------------------------------ model

    private Gun Build(bool right)
    {
        var root = new GameObject(right ? "Gun R" : "Gun L").transform;
        root.gameObject.SetActive(false);
        Transform muzzle = null;
        if (!modelLooked) { modelLooked = true; model = Resources.Load<GameObject>(ModelResource); }
        if (model != null)
        {
            var inst = Instantiate(model, root, false);
            inst.name = "Model";
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Destroy(c);
            muzzle = inst.transform.Find("Muzzle");
            if (muzzle == null)
            {
                // No authored muzzle: the front of the mesh bounds along +Z.
                var b = new Bounds(Vector3.zero, Vector3.zero);
                var first = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var lb = root.InverseTransformPoint(r.bounds.center);
                    if (first) { b = new Bounds(lb, Vector3.zero); first = false; }
                    b.Encapsulate(root.InverseTransformPoint(r.bounds.min));
                    b.Encapsulate(root.InverseTransformPoint(r.bounds.max));
                }
                muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(root, false);
                muzzle.localPosition = new Vector3(b.center.x, b.center.y + b.extents.y * 0.4f, b.max.z);
            }
        }
        else muzzle = Placeholder(root);
        return new Gun { root = root, muzzle = muzzle, right = right };
    }

    /// <summary>Blocky dark pistol with a Core-violet stripe — sized for an
    /// adult hand (grip at origin, barrel +Z, top +Y). Returns the muzzle.</summary>
    private static Transform Placeholder(Transform root)
    {
        if (bodyMat == null)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            bodyMat = new Material(lit) { name = "GunPlaceholder (runtime)", color = new Color(0.11f, 0.11f, 0.13f) };
            if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", 0.55f);
            if (bodyMat.HasProperty("_Metallic")) bodyMat.SetFloat("_Metallic", 0.6f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            accentMat = new Material(unlit) { name = "GunPlaceholderAccent (runtime)", color = CoreConduit.Main };
        }
        Part(root, "Slide", new Vector3(0f, 0.035f, 0.06f), new Vector3(0.03f, 0.035f, 0.19f), 0f, bodyMat);
        Part(root, "Barrel", new Vector3(0f, 0.03f, 0.165f), new Vector3(0.02f, 0.02f, 0.035f), 0f, bodyMat);
        Part(root, "Grip", new Vector3(0f, -0.03f, -0.005f), new Vector3(0.028f, 0.1f, 0.04f), 15f, bodyMat);
        Part(root, "Guard", new Vector3(0f, -0.005f, 0.03f), new Vector3(0.008f, 0.02f, 0.045f), 0f, bodyMat);
        Part(root, "StripeR", new Vector3(0.0155f, 0.04f, 0.06f), new Vector3(0.002f, 0.008f, 0.15f), 0f, accentMat);
        Part(root, "StripeL", new Vector3(-0.0155f, 0.04f, 0.06f), new Vector3(0.002f, 0.008f, 0.15f), 0f, accentMat);
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(root, false);
        muzzle.localPosition = new Vector3(0f, 0.03f, 0.185f);
        return muzzle;
    }

    private static void Part(Transform root, string name, Vector3 pos, Vector3 size, float pitch, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
