using UnityEngine;

// A robbanás-prefab gyökerére kerül. A particle systemek mellett fényvillanást és hangot is kezel.
public class ExplosionEffect : MonoBehaviour
{
    [SerializeField] Light flashLight;           // opcionális Point Light a robbanás közepén
    [SerializeField] float flashDuration = 0.25f;
    [SerializeField] AudioClip sound;            // opcionális robbanáshang
    [SerializeField] float lifetime = 4f;        // ennyi mp után törlődik az egész prefab

    float startTime;
    float startIntensity;

    // Makes a spawned explosion bigger or smaller (e.g. the creeper's is bigger than the grenade's).
    // The particles are switched to Hierarchy scaling, so the size of the root scales every part of them.
    public static void Scale(GameObject explosion, float scale)
    {
        if (explosion == null || Mathf.Approximately(scale, 1f)) return;
        foreach (ParticleSystem ps in explosion.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        foreach (Light light in explosion.GetComponentsInChildren<Light>(true))
            light.range *= scale;
        explosion.transform.localScale *= scale;
    }

    void Start()
    {
        startTime = Time.time;
        if (flashLight) startIntensity = flashLight.intensity;
        if (sound) AudioSource.PlayClipAtPoint(sound, transform.position);
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        if (!flashLight) return;
        float k = 1f - (Time.time - startTime) / flashDuration;
        flashLight.intensity = startIntensity * Mathf.Clamp01(k);
    }
}