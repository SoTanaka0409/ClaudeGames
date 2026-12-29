using UnityEngine;

namespace SkyCrossing.Player
{
    /// <summary>
    /// 主人公のうしろを回るカメラ（試作用。Cinemachine を使うかは段階2で決める）。
    /// 壁や地面にめり込まないよう、間に物があれば手前に寄る。
    /// </summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private float distance = 5.5f;
        [SerializeField] private float glideDistance = 8f;
        [SerializeField] private float height = 1.6f;
        [SerializeField] private float sensitivity = 0.12f;

        /// <summary>マウスの感度（設定の画面で変える）。</summary>
        public float Sensitivity { get => sensitivity; set => sensitivity = Mathf.Clamp(value, 0.02f, 0.5f); }
        [SerializeField] private float minPitch = -35f;
        [SerializeField] private float maxPitch = 70f;

        private Camera cam;
        private float baseFov = 60f;
        private float yaw;
        private float pitch = 15f;
        private float currentDistance;
        private PlayerController player;

        public void Configure(Transform newTarget, PlayerInputReader newInput)
        {
            target = newTarget;
            input = newInput;
        }

        private Vector3 blendFrom;
        private float blendStart = -10f;
        private float blendTime = 0.4f;

        /// <summary>見るキャラを替える。seconds のあいだ、前の位置からなめらかに移る（設計図 第9版 3-3）。</summary>
        public void Retarget(Transform newTarget, PlayerInputReader newInput, float seconds = 0.4f)
        {
            if (target != null)
            {
                blendFrom = target.position;
                blendStart = Time.time;
                blendTime = Mathf.Max(0.01f, seconds);
            }
            target = newTarget;
            input = newInput;
            player = newTarget != null ? newTarget.GetComponent<PlayerController>() : null;
        }

        /// <summary>カメラを、ある向きへ向ける（試験・再開のとき）。</summary>
        public void LookTowards(Vector3 worldDirection, float newPitch = 8f)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude > 0.0001f)
            {
                yaw = Quaternion.LookRotation(worldDirection).eulerAngles.y;
            }
            pitch = newPitch;
        }

        private void Start()
        {
            if (target != null)
            {
                yaw = target.eulerAngles.y;
                player = target.GetComponent<PlayerController>();
            }
            currentDistance = distance;
            if (!Application.isBatchMode && !UI.MenuState.Open)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }
            Vector2 look = input != null ? input.Look : Vector2.zero;
            yaw += look.x * sensitivity;
            pitch = Mathf.Clamp(pitch - look.y * sensitivity, minPitch, maxPitch);

            bool wide = player != null && (player.State == MoveState.Glide || player.State == MoveState.WindCurrent || player.State == MoveState.DebugFly);
            float wanted = wide ? glideDistance : distance;

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 basePos = target.position;
            float bt = (Time.time - blendStart) / blendTime;
            if (bt < 1f)
            {
                basePos = Vector3.Lerp(blendFrom, target.position, Mathf.SmoothStep(0f, 1f, bt));
            }
            Vector3 pivot = basePos + Vector3.up * height;
            Vector3 back = rot * Vector3.back;

            float allowed = wanted;
            if (Physics.SphereCast(pivot, 0.25f, back, out RaycastHit hit, wanted, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target) && hit.collider.gameObject.layer != Data.GameData.CharacterLayer)
                {
                    allowed = Mathf.Max(0.8f, hit.distance - 0.1f);
                }
            }
            currentDistance = allowed < currentDistance
                ? allowed
                : Mathf.MoveTowards(currentDistance, allowed, 6f * Time.deltaTime);

            Vector3 camPos = pivot + back * currentDistance;
            camPos = KeepAboveGround(camPos, pivot);
            if (cam == null)
            {
                cam = GetComponent<Camera>();
                baseFov = cam != null ? cam.fieldOfView : 60f;
            }
            if (cam != null)
            {
                float kick = Core.GameFeel.FovOffset;
                if (kick != 0f || Mathf.Abs(cam.fieldOfView - baseFov) > 0.01f)
                {
                    cam.fieldOfView = baseFov + kick;
                }
            }
            transform.SetPositionAndRotation(camPos + Core.GameFeel.ShakeOffset, Quaternion.LookRotation(pivot - camPos + rot * Vector3.forward * 0.001f));
        }

        /// <summary>
        /// 坂でカメラが地面にめり込まないよう、地形の高さ＋余白より下なら持ち上げる（P0 の直し）。
        /// 持ち上げたときは、主人公の頭のあたりを見るように向きを直す。
        /// </summary>
        public static Vector3 KeepAboveGround(Vector3 camPos, Vector3 pivot, float clearance = 0.6f)
        {
            foreach (Terrain t in Terrain.activeTerrains)
            {
                if (t == null || t.terrainData == null) continue;
                Vector3 local = camPos - t.transform.position;
                Vector3 size = t.terrainData.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                float ground = t.SampleHeight(camPos) + t.transform.position.y;
                if (camPos.y < ground + clearance)
                {
                    camPos.y = ground + clearance;
                }
            }
            // 地形でない地面（島の岩・建物）にも、上から確かめる
            if (Physics.Raycast(camPos + Vector3.up * 3f, Vector3.down, out RaycastHit g, 3f + clearance, ~0, QueryTriggerInteraction.Ignore)
                && g.point.y > camPos.y - clearance && g.point.y < pivot.y)
            {
                camPos.y = g.point.y + clearance;
            }
            return camPos;
        }
    }
}
