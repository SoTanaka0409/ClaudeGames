using UnityEngine;

namespace SkyCrossing.World
{
    /// <summary>ゆっくり回し続ける（風車の羽根など）。自分の軸（ローカル）で回る。</summary>
    public sealed class Spin : MonoBehaviour
    {
        [SerializeField] private Vector3 axis = Vector3.forward;
        [SerializeField] private float degreesPerSecond = 25f;

        public void Configure(Vector3 localAxis, float speed)
        {
            axis = localAxis;
            degreesPerSecond = speed;
        }

        private void Update()
        {
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
