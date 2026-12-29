using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>焚き火の炎をゆらし、明かりをちらつかせる（軽い見た目だけの動き）。</summary>
    public sealed class FireFlicker : MonoBehaviour
    {
        [SerializeField] private Transform flame;
        [SerializeField] private Light fireLight;
        private float seed;
        private float baseIntensity;
        private Vector3 baseScale = Vector3.one;

        public void Configure(Transform flameTransform, Light light)
        {
            flame = flameTransform;
            fireLight = light;
        }

        private void Awake()
        {
            seed = Random.value * 10f;
            if (fireLight != null) baseIntensity = fireLight.intensity;
            if (flame != null) baseScale = flame.localScale;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(Time.time * 6f, seed);
            if (flame != null) flame.localScale = new Vector3(baseScale.x * (0.95f + n * 0.1f), baseScale.y * (0.85f + n * 0.3f), baseScale.z * (0.95f + n * 0.1f));
            if (fireLight != null) fireLight.intensity = baseIntensity * (0.8f + n * 0.4f);
        }
    }
}
