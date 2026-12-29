using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>
    /// 遠くなったら細かい形をやめて軽い形にする（家などの模型用）。距離は 0.4 秒おきにだけ調べる。
    /// （LODGroup が書き出しの前の組み立てで使えなかったため、同じ働きを自前で行う。）
    /// </summary>
    public sealed class DistanceDetail : MonoBehaviour
    {
        [SerializeField] private Renderer[] near;
        [SerializeField] private Renderer[] far;
        [SerializeField] private float switchDistance = 55f;
        private float nextAt;
        private bool isFar = true;   // 最初の判定で必ず切り替わるように
        private bool started;

        public bool IsFar => isFar;
        public int NearCount => near != null ? near.Length : 0;

        public void Configure(Renderer[] nearRenderers, Renderer[] farRenderers, float distance)
        {
            near = nearRenderers;
            far = farRenderers;
            switchDistance = distance;
        }

        private void Update()
        {
            if (Time.time < nextAt)
            {
                return;
            }
            nextAt = Time.time + 0.4f + Mathf.Abs(transform.position.x.GetHashCode() % 8) * 0.02f;   // 全部が同じフレームに調べないように、少しずらす
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            float d = (cam.transform.position - transform.position).magnitude;
            bool wantFar = isFar ? d > switchDistance * 0.9f : d > switchDistance * 1.1f;   // 境目でちらつかない
            if (started && wantFar == isFar)
            {
                return;
            }
            started = true;
            isFar = wantFar;
            Set(near, !isFar);
            Set(far, isFar);
        }

        private static void Set(Renderer[] list, bool on)
        {
            if (list == null) return;
            foreach (Renderer r in list)
            {
                if (r != null) r.enabled = on;
            }
        }
    }
}
