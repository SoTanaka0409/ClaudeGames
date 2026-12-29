using SkyCrossing.Player;
using SkyCrossing.World;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SkyCrossing.UI
{
    /// <summary>
    /// 今の目的地に立つ目印：地面に立つ光の輪（Marker_WindRing）と、遠くからも見える空の地図の印（Marker_MapPin）。
    /// 輪はゆっくり回り、印は上下にゆれる。遠いほど大きくして、見失わないようにする。模型が無ければ何も出さない。
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class ObjectiveBeacon : MonoBehaviour
    {
        private Transform ring;
        private Transform pin;
        private Transform root;

        public bool IsShowing => root != null && root.gameObject.activeSelf;

        private void Start()
        {
            GameObject ringModel = Resources.Load<GameObject>("Props/RingMarker");
            GameObject pinModel = Resources.Load<GameObject>("Props/PinMarker");
            if (ringModel == null && pinModel == null)
            {
                enabled = false;
                return;
            }
            root = new GameObject("ObjectiveBeacon").transform;
            root.SetParent(transform, false);
            if (ringModel != null) ring = Instantiate(ringModel, root).transform;
            if (pinModel != null) pin = Instantiate(pinModel, root).transform;
            root.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            PlayerController player = PlayerController.Main;
            if (root == null || player == null || !NavTargets.TryGetObjective(player.transform.position, out NavMarker target))
            {
                if (root != null) root.gameObject.SetActive(false);
                return;
            }
            Vector3 flatDelta = target.Position - player.transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            // 目的地のすぐそばでは、輪だけ（印は消す）
            root.gameObject.SetActive(true);
            root.position = target.Position;
            float far = Mathf.Clamp(dist / 30f, 1.5f, 8f);   // 遠いほど大きく
            if (ring != null)
            {
                ring.localPosition = new Vector3(0f, 2.2f * far, 0f);
                ring.localRotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
                ring.localScale = Vector3.one * far;
            }
            if (pin != null)
            {
                pin.gameObject.SetActive(dist > 12f);
                pin.localPosition = new Vector3(0f, (5.5f + Mathf.Sin(Time.time * 2f) * 0.4f) * far, 0f);
                pin.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
                pin.localScale = Vector3.one * far;
            }
        }
    }
}
