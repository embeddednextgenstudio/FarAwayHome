using Unity.FPS.Game;
using UnityEngine;

/// <summary>Continuous flame particles and synthesized loop audio while holding fire.</summary>
[RequireComponent(typeof(WeaponController))]
public sealed class FAHFlamethrowerFX : MonoBehaviour
{
    public Transform Muzzle;
    public float FlameLength = 6.5f;
    public float VisualTimeout = .16f;
    WeaponController weapon;
    ParticleSystem flame;
    AudioSource loop;
    float lastShot = -100f;

    void Awake()
    {
        weapon = GetComponent<WeaponController>();
        if (!Muzzle) Muzzle = weapon.WeaponMuzzle;
        var go = new GameObject("Continuous Orange Flame");
        go.transform.SetParent(Muzzle, false);
        flame = go.AddComponent<ParticleSystem>();
        flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flame.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .23f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(17f, 27f);
        main.startSize = new ParticleSystem.MinMaxCurve(.24f, .48f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f,.25f,.01f,.95f), new Color(1f,.78f,.07f,.75f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 320;
        var emission = flame.emission;
        emission.rateOverTime = 350f;
        var shape = flame.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = .09f;
        var color = flame.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new [] {new GradientColorKey(new Color(1f,.92f,.2f),0f),
                    new GradientColorKey(new Color(1f,.28f,.01f),.45f),
                    new GradientColorKey(new Color(.25f,.04f,.01f),1f)},
            new [] {new GradientAlphaKey(.9f,0f),new GradientAlphaKey(.85f,.4f),
                    new GradientAlphaKey(0f,1f)});
        color.color = gradient;
        var renderer = flame.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        // Built-in particle shader fallback; works without external texture assets.
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader != null)
        {
            var material = new Material(shader);
            material.color = new Color(1f,.5f,.1f,1f);
            renderer.material = material;
        }
        loop = gameObject.AddComponent<AudioSource>();
        loop.playOnAwake = false;
        loop.loop = true;
        loop.spatialBlend = 0f;
        loop.volume = .3f;
        const int rate = 22050;
        loop.clip = AudioClip.Create("SciFi Flame Loop",rate,1,rate,false);
        var samples = new float[rate];
        float smooth = 0f;
        for(int i=0;i<rate;i++)
        {
            float t=i/(float)rate;
            float noise = Mathf.PerlinNoise(t*160f,3.17f)*2f-1f;
            smooth = .76f*smooth+.24f*noise;
            samples[i]=Mathf.Clamp((smooth*.5f+Mathf.Sin(t*Mathf.PI*2f*65f)*.12f)*
                                  (.85f+.15f*Mathf.Sin(t*Mathf.PI*2f*3f)),-1f,1f);
        }
        loop.clip.SetData(samples,0);
    }

    void OnEnable() { if (weapon) weapon.OnShootProcessed += Shot; }
    void OnDisable()
    {
        if (weapon) weapon.OnShootProcessed -= Shot;
        if (flame) flame.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        if (loop) loop.Stop();
    }
    void Shot() { lastShot = Time.time; }
    void Update()
    {
        bool firing = weapon && weapon.IsWeaponActive && Time.time-lastShot < VisualTimeout;
        if (flame)
        {
            if (firing && !flame.isPlaying) flame.Play();
            else if (!firing && flame.isPlaying) flame.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        }
        if (loop)
        {
            if (firing && !loop.isPlaying) loop.Play();
            else if (!firing && loop.isPlaying) loop.Stop();
        }
    }
}
