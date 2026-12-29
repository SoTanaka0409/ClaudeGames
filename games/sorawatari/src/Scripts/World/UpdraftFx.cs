using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using SkyCrossing.Core;
using SkyCrossing.Data;

namespace SkyCrossing.World
{
    /// <summary>
    /// 上昇気流の見え方を、遠さで切り替える（120FPS を守るため）。距離は 0.5 秒おきにだけ調べる。
    /// ・上へ流れる粒：120m 以内だけ動かす／・遠くから見える光の柱：600m まで／・風の音：30m 以内だけ（専用の素材は無いので、風の道の音を小さく使う）。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class UpdraftFx : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particles;
        [SerializeField] private GameObject beam;
        [SerializeField] private GameObject vortex;
        [SerializeField] private Transform groundRing;

        private float nextCheckAt;
        private float nextSoundAt;
        private float distance = 9999f;

        public bool ParticlesPlaying => particles != null && particles.isPlaying;
        public bool BeamVisible => beam != null && beam.activeSelf;

        public void Configure(ParticleSystem newParticles, GameObject newBeam, GameObject newVortex, Transform newRing)
        {
            particles = newParticles;
            beam = newBeam;
            vortex = newVortex;
            groundRing = newRing;
        }

        private void Update()
        {
            if (Time.time >= nextCheckAt)
            {
                nextCheckAt = Time.time + 0.5f;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 d = cam.transform.position - transform.position;
                    d.y = 0f;
                    distance = d.magnitude;
                }
                bool near = distance <= 120f;
                if (particles != null && particles.isPlaying != near)
                {
                    if (near) particles.Play(); else particles.Pause();
                }
                if (vortex != null && vortex.activeSelf != near) vortex.SetActive(near);
                bool far = distance <= 600f;
                if (beam != null && beam.activeSelf != far) beam.SetActive(far);
            }
            if (distance <= 30f && Time.time >= nextSoundAt)
            {
                nextSoundAt = Time.time + 3.5f;
                AudioService.Play(SoundId.WindCurrent, transform.position);
            }
            if (groundRing != null && distance <= 120f)
            {
                float s = 1f + 0.12f * Mathf.Sin(Time.time * 2.2f);
                groundRing.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
