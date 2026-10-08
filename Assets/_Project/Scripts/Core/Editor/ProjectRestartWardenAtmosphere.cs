using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Generated local ambience. Called by the manual arena builder after the city dress.</summary>
public static class ProjectRestartWardenAtmosphere
{
    private const string RootName = "Burning Kingdom Atmosphere";
    private const string MaterialDir = "Assets/_Project/ArtDirection/Materials/BurningKingdom";
    private const string SmokeTexture = "Assets/ThirdParty/Synty/PolygonParticles/Textures/PolygonParticles_Smoke_01.png";

    public static string Build(Transform root, float outerRadius)
    {
        var old = root.Find(RootName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var atmosphere = new GameObject(RootName).transform;
        atmosphere.SetParent(root, false);
        var sky = SunsetSky();
        var smokeMat = ParticleMaterial("City smoke", AssetDatabase.LoadAssetAtPath<Texture2D>(SmokeTexture));
        var fireMat = ParticleMaterial("City fire", null);
        var ashMat = ParticleMaterial("Cathedral ash", null);
        var lights = new List<Light>();
        lights.Add(Fill(atmosphere, "Cool nave fill west", new Vector3(-outerRadius * 0.55f, 24f, -9f), new Vector3(8f, 1f, 4f), outerRadius * 2.3f));
        lights.Add(Fill(atmosphere, "Cool nave fill east", new Vector3(outerRadius * 0.55f, 24f, 9f), new Vector3(-8f, 1f, -4f), outerRadius * 2.3f));
        foreach (var bearing in new[] { -60f, 60f, -120f, 120f })
        {
            var at = Bearing(bearing) * (outerRadius + 5f) + Vector3.up * 3f;
            var go = Child(atmosphere, "Street firelight " + bearing, at);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 16f;
            light.color = new Color(1f, 0.56f, 0.24f);
            light.intensity = 0.95f;
            light.shadows = LightShadows.None;
            lights.Add(light);
        }

        var sockets = root.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("City fire ", System.StringComparison.Ordinal))
            .OrderBy(t => t.name).Take(8).ToArray();
        var bearings = new[] { -35f, 35f, -70f, 70f, -110f, 110f, -145f, 145f };
        for (var i = 0; i < 8; i++)
        {
            var at = sockets.Length > i ? atmosphere.InverseTransformPoint(sockets[i].position)
                : Bearing(bearings[i]) * (outerRadius + 17.5f) - Vector3.up * 0.5f;
            // Decorative smoke/fire never occupies the fighting floor or the approach.
            var planar = new Vector2(at.x, at.z);
            if (planar.magnitude < outerRadius + 7f)
            {
                planar = planar.sqrMagnitude > 0.01f ? planar.normalized : Vector2.up;
                at.x = planar.x * (outerRadius + 17.5f);
                at.z = planar.y * (outerRadius + 17.5f);
            }
            Smoke(atmosphere, at + Vector3.up * 1.6f, i, smokeMat);
            Fire(atmosphere, at, i, fireMat);
        }
        Ash(atmosphere, outerRadius, ashMat);
        var wind = Source(atmosphere, "Cathedral wind", Vector3.up * 8f, 0f);
        var fire = Source(atmosphere, "Burning city rumble", Vector3.forward * (outerRadius + 14f), 0.3f);
        var owner = atmosphere.gameObject.AddComponent<WardenAtmosphere>();
        owner.Configure(outerRadius, sky, lights.ToArray(), wind, fire);
        EditorUtility.SetDirty(owner);
        return "Burning Kingdom ambience: amber sunset, cool nave fill, 4 shadow-free fire lights, 8 bounded distant smoke/fire clusters, sparse ash and local wind/fire audio. Level lighting restores on exit.";
    }

    private static Vector3 Bearing(float degrees)
    {
        var r = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
    }

    private static GameObject Child(Transform parent, string name, Vector3 at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        return go;
    }

    private static Light Fill(Transform parent, string name, Vector3 at, Vector3 target, float range)
    {
        var go = Child(parent, name, at);
        go.transform.localRotation = Quaternion.LookRotation(target - at);
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = new Color(0.49f, 0.58f, 0.82f);
        light.range = range;
        light.spotAngle = 108f;
        light.innerSpotAngle = 70f;
        light.intensity = 1.4f;
        light.shadows = LightShadows.None;
        return light;
    }

    private static ParticleSystem Particle(Transform parent, string name, Vector3 at, Material material, int max, float life, float rate)
    {
        var go = Child(parent, name, at);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.useAutoRandomSeed = false;
        ps.randomSeed = (uint)(19 + max * 31 + name.Length * 71);
        var main = ps.main;
        main.duration = 12f;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.cullingMode = ParticleSystemCullingMode.Automatic;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.maxParticleSize = 0.12f;
        return ps;
    }

    private static void Smoke(Transform parent, Vector3 at, int index, Material material)
    {
        var ps = Particle(parent, "Distant smoke " + index, at, material, 64, 15f, 3.1f);
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
        main.startColor = new Color(0.12f, 0.105f, 0.12f, 0.3f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.2f;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0.45f, 0.45f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.3f, 1.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, -0.2f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 3.4f));
        Fade(ps, 0.25f);
    }

    private static void Fire(Transform parent, Vector3 at, int index, Material material)
    {
        var ps = Particle(parent, "Distant street fire " + index, at, material, 28, 2.2f, 8f);
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.34f, 0.09f, 0.62f), new Color(1f, 0.65f, 0.25f, 0.72f));
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(3f, 0.15f, 1.8f);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.y = new ParticleSystem.MinMaxCurve(1.8f, 3.1f);
        velocity.x = new ParticleSystem.MinMaxCurve(0.15f, 0.15f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.08f));
        Fade(ps, 0.12f);
    }

    private static void Ash(Transform parent, float radius, Material material)
    {
        var ps = Particle(parent, "Sparse cathedral ash", Vector3.up * 16f, material, 96, 12f, 5f);
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.48f, 0.43f, 0.40f, 0.35f), new Color(0.77f, 0.63f, 0.43f, 0.4f));
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radius * 1.55f, 7f, radius * 1.55f);
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = 0.45f;
        velocity.y = -0.7f;
        velocity.z = -0.18f;
        Fade(ps, 0.15f);
    }

    private static void Fade(ParticleSystem ps, float fadeIn)
    {
        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;
    }

    private static AudioSource Source(Transform parent, string name, Vector3 at, float spatial)
    {
        var go = Child(parent, name, at);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0f;
        source.spatialBlend = spatial;
        source.minDistance = 25f;
        source.maxDistance = 140f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1800f;
        return source;
    }

    private static Material ParticleMaterial(string name, Texture2D texture)
    {
        EnsureFolder(MaterialDir);
        var path = MaterialDir + "/" + name.Replace(' ', '_') + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        else material.shader = shader;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetShaderPassEnabled("ShadowCaster", false);
        material.SetShaderPassEnabled("DepthOnly", false);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material SunsetSky()
    {
        EnsureFolder(MaterialDir);
        var path = MaterialDir + "/Smoky_Sunset.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Souls/Warden Sunset Sky");
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        else material.shader = shader;
        material.SetColor("_Zenith", new Color(0.27f, 0.24f, 0.32f));
        material.SetColor("_Horizon", new Color(0.72f, 0.32f, 0.16f));
        material.SetColor("_Ground", new Color(0.12f, 0.075f, 0.10f));
        material.SetFloat("_Exposure", 1f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
