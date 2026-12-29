using UnityEngine;

namespace SkyCrossing.Party
{
    /// <summary>
    /// 手に持った物を、動きに関わらず「立てた向き」に保つ（杖は縦に、弓は上下を縦に）。
    /// 手の骨の向きは動きによって大きく回る（構えで杖が横に突き出す・弓が腕と同じ向きに寝る）ため、持ち物だけは世界の上を基準に置く。
    /// 位置（握る場所）は、親の手の骨にそのまま付いてくる。
    /// </summary>
    public sealed class KeepUpright : MonoBehaviour
    {
        public enum Mode { Staff, Bow }

        private Transform body;
        private Mode mode;
        private float tilt;

        public void Configure(Transform bodyRoot, Mode newMode, float tiltDegrees = 0f)
        {
            body = bodyRoot;
            mode = newMode;
            tilt = tiltDegrees;
        }

        private void LateUpdate()
        {
            if (body == null)
            {
                return;
            }
            Vector3 fwd = body.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Quaternion q = mode == Mode.Bow
                ? Quaternion.LookRotation(Vector3.up, fwd)        // 弓：+Z を上へ、+Y を前へ
                : Quaternion.LookRotation(fwd, Vector3.up);        // 杖：+Y を上へ
            transform.rotation = q * Quaternion.Euler(tilt, 0f, 0f);
        }
    }
}
