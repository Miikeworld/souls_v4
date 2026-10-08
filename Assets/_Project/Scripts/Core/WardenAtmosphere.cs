using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The burning city's light, haze and sound are local to the Warden's approach.
/// Scene lighting is captured on entry and restored on departure/disable; the
/// editor builder never permanently replaces the level's lighting settings.
/// </summary>
[DefaultExecutionOrder(900)]
public sealed class WardenAtmosphere : MonoBehaviour
{
    [SerializeField, Min(2f)] private float outerRadius = 32.5f;
    [SerializeField, Min(1f)] private float approachBlendDistance = 28f;
    [SerializeField] private Material sunsetSky;
    [SerializeField] private Light[] localLights = System.Array.Empty<Light>();
    [SerializeField] private AudioSource windSource;
    [SerializeField] private AudioSource fireSource;
    [SerializeField] private Color fogColour = new Color(0.28f, 0.185f, 0.145f);
    [SerializeField] private Color skyAmbient = new Color(0.31f, 0.28f, 0.35f);
    [SerializeField] private Color equatorAmbient = new Color(0.20f, 0.17f, 0.20f);
    [SerializeField] private Color groundAmbient = new Color(0.095f, 0.08f, 0.095f);
    [SerializeField] private Color sunlight = new Color(1f, 0.68f, 0.43f);
    [SerializeField, Range(0.001f, 0.02f)] private float fogDensity = 0.0085f;
    [SerializeField, Range(0.1f, 2f)] private float sunlightIntensity = 0.95f;

    private PlayerHealth player;
    private Camera view;
    private float nextLookup, blend, bossMood;
    private bool captured, preview;
    private float[] lightIntensities;
    private AudioClip windClip, fireClip;
    private Snapshot home;

    private struct Snapshot
    {
        public bool fog;
        public FogMode fogMode;
        public Color fogColor, ambientLight, ambientSky, ambientEquator, ambientGround;
        public float fogDensity, fogStart, fogEnd, ambientIntensity;
        public AmbientMode ambientMode;
        public Material skybox;
        public Light sun, renderSun;
        public Color sunColor, cameraColor;
        public float sunIntensity;
        public Quaternion sunRotation;
        public CameraClearFlags cameraFlags;
    }

    public void Configure(float radius, Material sky, Light[] lights, AudioSource wind, AudioSource fire)
    {
        outerRadius = radius;
        sunsetSky = sky;
        localLights = lights;
        windSource = wind;
        fireSource = fire;
    }

    /// <summary>Finale mood belongs to the same lighting owner as the zone blend.</summary>
    public void SetBossMood(float value) => bossMood = Mathf.Clamp01(value);

    private void Awake()
    {
        CacheLights();
        SetLocalGain(0f);
        if (windSource != null)
        {
            windClip = AmbientLoop(false);
            windSource.clip = windClip;
            windSource.Play();
        }
        if (fireSource != null)
        {
            fireClip = AmbientLoop(true);
            fireSource.clip = fireClip;
            fireSource.Play();
        }
    }

    private void CacheLights()
    {
        if (lightIntensities != null && lightIntensities.Length == localLights.Length) return;
        lightIntensities = new float[localLights.Length];
        for (var i = 0; i < localLights.Length; i++)
            if (localLights[i] != null) lightIntensities[i] = localLights[i].intensity;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || preview) return;
        if ((player == null || view == null) && Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 0.75f;
            if (player == null) player = FindFirstObjectByType<PlayerHealth>();
            if (view == null) view = Camera.main;
        }
        var subject = player != null ? player.transform : view != null ? view.transform : null;
        var target = 0f;
        if (subject != null)
        {
            var local = transform.InverseTransformPoint(subject.position);
            var distance = new Vector2(local.x, local.z).magnitude;
            var horizontal = 1f - Mathf.InverseLerp(outerRadius + 5f, outerRadius + approachBlendDistance, distance);
            // A falling player or the elevated finale still remains in the arena mood.
            var vertical = 1f - Mathf.InverseLerp(60f, 95f, Mathf.Abs(local.y));
            target = Mathf.SmoothStep(0f, 1f, horizontal * vertical);
        }
        blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime * 0.75f);
        if (blend > 0.001f)
        {
            if (!captured) Capture();
            Apply(blend);
        }
        else if (captured) Restore();
        SetLocalGain(blend);
        if (windSource != null) windSource.volume = blend * 0.10f;
        if (fireSource != null) fireSource.volume = blend * 0.07f;
    }

    private void Capture()
    {
        if (captured) return;
        view = Camera.main;
        var sun = RenderSettings.sun;
        if (sun == null)
            foreach (var candidate in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (candidate.type == LightType.Directional && candidate.enabled) { sun = candidate; break; }
        home = new Snapshot
        {
            fog = RenderSettings.fog,
            fogMode = RenderSettings.fogMode,
            fogColor = RenderSettings.fogColor,
            fogDensity = RenderSettings.fogDensity,
            fogStart = RenderSettings.fogStartDistance,
            fogEnd = RenderSettings.fogEndDistance,
            ambientMode = RenderSettings.ambientMode,
            ambientLight = RenderSettings.ambientLight,
            ambientSky = RenderSettings.ambientSkyColor,
            ambientEquator = RenderSettings.ambientEquatorColor,
            ambientGround = RenderSettings.ambientGroundColor,
            ambientIntensity = RenderSettings.ambientIntensity,
            skybox = RenderSettings.skybox,
            renderSun = RenderSettings.sun,
            sun = sun,
            sunColor = sun != null ? sun.color : Color.white,
            sunIntensity = sun != null ? sun.intensity : 1f,
            sunRotation = sun != null ? sun.transform.rotation : Quaternion.identity,
            cameraColor = view != null ? view.backgroundColor : Color.black,
            cameraFlags = view != null ? view.clearFlags : CameraClearFlags.Skybox,
        };
        captured = true;
    }

    private void Apply(float amount)
    {
        var fogTarget = Color.Lerp(fogColour, new Color(0.24f, 0.04f, 0.06f), bossMood * 0.45f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(home.fogColor, fogTarget, amount);
        // Keep the original fog outside the zone; a clear level starts from zero haze.
        var initialDensity = home.fog ? home.fogDensity : 0f;
        RenderSettings.fogDensity = Mathf.Lerp(initialDensity, fogDensity, amount);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        var sky0 = home.ambientMode == AmbientMode.Flat ? home.ambientLight : home.ambientSky;
        var equator0 = home.ambientMode == AmbientMode.Flat ? home.ambientLight : home.ambientEquator;
        var ground0 = home.ambientMode == AmbientMode.Flat ? home.ambientLight : home.ambientGround;
        RenderSettings.ambientSkyColor = Color.Lerp(sky0, skyAmbient, amount);
        RenderSettings.ambientEquatorColor = Color.Lerp(equator0, equatorAmbient, amount);
        RenderSettings.ambientGroundColor = Color.Lerp(ground0, groundAmbient, amount);
        RenderSettings.ambientIntensity = Mathf.Lerp(home.ambientIntensity, 1f, amount);
        if (sunsetSky != null && amount > 0.15f) RenderSettings.skybox = sunsetSky;
        else RenderSettings.skybox = home.skybox;
        if (home.sun != null)
        {
            RenderSettings.sun = home.sun;
            home.sun.color = Color.Lerp(home.sunColor, sunlight, amount);
            home.sun.intensity = Mathf.Lerp(home.sunIntensity, sunlightIntensity * (1f - bossMood * 0.3f), amount);
            home.sun.transform.rotation = Quaternion.Slerp(home.sunRotation, transform.rotation * Quaternion.Euler(16f, 205f, 0f), amount);
        }
        if (view != null)
        {
            view.backgroundColor = Color.Lerp(home.cameraColor, fogTarget, amount);
            view.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }
    }

    private void SetLocalGain(float amount)
    {
        CacheLights();
        for (var i = 0; i < localLights.Length; i++)
        {
            var light = localLights[i];
            if (light == null) continue;
            // Subtle, slow street-fire variation; combat tells keep the sharp pulses.
            var fire = light.type == LightType.Point ? 0.93f + 0.07f * Mathf.PerlinNoise(i * 3.71f, Time.unscaledTime * 0.7f) : 1f;
            light.intensity = lightIntensities[i] * amount * fire;
        }
    }

    /// <summary>Manual editor capture only. Call EndPreview before saving the scene.</summary>
    public void BeginPreview()
    {
        if (Application.isPlaying) return;
        CacheLights();
        Capture();
        preview = true;
        Apply(1f);
        SetLocalGain(1f);
        foreach (var particles in GetComponentsInChildren<ParticleSystem>(true))
            particles.Simulate(8f, true, true, true);
    }

    public void EndPreview()
    {
        if (!preview) return;
        preview = false;
        Restore();
        SetLocalGain(1f);
        foreach (var particles in GetComponentsInChildren<ParticleSystem>(true))
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void Restore()
    {
        if (!captured) return;
        RenderSettings.fog = home.fog;
        RenderSettings.fogMode = home.fogMode;
        RenderSettings.fogColor = home.fogColor;
        RenderSettings.fogDensity = home.fogDensity;
        RenderSettings.fogStartDistance = home.fogStart;
        RenderSettings.fogEndDistance = home.fogEnd;
        RenderSettings.ambientMode = home.ambientMode;
        RenderSettings.ambientLight = home.ambientLight;
        RenderSettings.ambientSkyColor = home.ambientSky;
        RenderSettings.ambientEquatorColor = home.ambientEquator;
        RenderSettings.ambientGroundColor = home.ambientGround;
        RenderSettings.ambientIntensity = home.ambientIntensity;
        RenderSettings.skybox = home.skybox;
        RenderSettings.sun = home.renderSun;
        if (home.sun != null)
        {
            home.sun.color = home.sunColor;
            home.sun.intensity = home.sunIntensity;
            home.sun.transform.rotation = home.sunRotation;
        }
        if (view != null)
        {
            view.backgroundColor = home.cameraColor;
            view.clearFlags = home.cameraFlags;
        }
        captured = false;
    }

    private void OnDisable()
    {
        Restore();
        if (Application.isPlaying)
        {
            SetLocalGain(0f);
            if (windSource != null) windSource.volume = 0f;
            if (fireSource != null) fireSource.volume = 0f;
        }
        preview = false;
    }

    private void OnDestroy()
    {
        Restore();
        if (windSource != null) windSource.Stop();
        if (fireSource != null) fireSource.Stop();
        if (windClip != null) Destroy(windClip);
        if (fireClip != null) Destroy(fireClip);
    }

    // Filtered deterministic noise: no downloaded audio, seamless quiet wind/fire bed.
    private static AudioClip AmbientLoop(bool fire)
    {
        const int rate = 24000, count = rate * 16, crossfade = rate / 2;
        var samples = new float[count + crossfade];
        var rng = new System.Random(fire ? 3317 : 901);
        float low = 0f, broad = 0f, crackle = 0f;
        var slow = 1f - Mathf.Exp(-2f * Mathf.PI * (fire ? 260f : 150f) / rate);
        var fast = 1f - Mathf.Exp(-2f * Mathf.PI * (fire ? 1600f : 750f) / rate);
        for (var i = 0; i < samples.Length; i++)
        {
            var noise = (float)rng.NextDouble() * 2f - 1f;
            low += slow * (noise - low);
            broad += fast * (noise - broad);
            if (fire && rng.NextDouble() > 0.99975) crackle = (float)rng.NextDouble() * 0.4f;
            crackle *= 0.9983f;
            var t = i / (float)rate;
            var gust = 0.62f + 0.21f * Mathf.Sin(2f * Mathf.PI * t / 16f) + 0.12f * Mathf.Sin(2f * Mathf.PI * t / 4f + 0.7f);
            samples[i] = fire ? low * 0.9f + (broad - low) * (0.34f + crackle) : (low * 1.7f + broad * 0.22f) * gust;
        }
        for (var i = 0; i < crossfade; i++)
        {
            var k = i / (float)crossfade;
            samples[i] = Mathf.Lerp(samples[count + i], samples[i], k);
        }
        System.Array.Resize(ref samples, count);
        var clip = AudioClip.Create(fire ? "Burning city fire" : "Cathedral wind", count, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
