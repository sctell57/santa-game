using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Makes a light buzz and dip like a dying bulb. Style guide: at most one flickering light per room.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("How much the light wavers all the time.")]
        float wobble = 0.15f;
        [SerializeField] float wobbleSpeed = 9f;
        [SerializeField, Tooltip("Average seconds between short blackouts.")]
        float dropoutEvery = 7f;
        [SerializeField] Renderer bulb;

        Light lamp;
        float baseIntensity;
        float seed;
        float dropoutUntil;
        Color bulbEmission;
        MaterialPropertyBlock block;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public void Configure(Renderer bulbRenderer) => bulb = bulbRenderer;

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
            if (bulb != null)
            {
                block = new MaterialPropertyBlock();
                bulbEmission = bulb.sharedMaterial.GetColor(EmissionId);
            }
        }

        void Update()
        {
            float t = Time.time;
            if (t > dropoutUntil && Random.value < Time.deltaTime / Mathf.Max(0.1f, dropoutEvery))
                dropoutUntil = t + Random.Range(0.05f, 0.35f);

            float k = 1f - wobble * Mathf.PerlinNoise(seed, t * wobbleSpeed);
            if (t < dropoutUntil) k *= 0.08f;
            lamp.intensity = baseIntensity * k;

            if (bulb != null)
            {
                block.SetColor(EmissionId, bulbEmission * k);
                bulb.SetPropertyBlock(block);
            }
        }
    }
}
