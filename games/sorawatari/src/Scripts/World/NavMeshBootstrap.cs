using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace SkyCrossing.World
{
    /// <summary>
    /// 敵が歩ける場所（ナビメッシュ）を用意し（ふつうは場面を組むときに作って保存済み。無ければここで作る）、
    /// そのあとで敵の歩く部品をオンにする（作る前にオンにすると注意が出るため）。
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class NavMeshBootstrap : MonoBehaviour
    {
        [SerializeField] private NavMeshSurface surface;

        public void Configure(NavMeshSurface newSurface)
        {
            surface = newSurface;
        }

        private void Awake()
        {
            if (surface == null)
            {
                surface = GetComponent<NavMeshSurface>();
            }
            if (surface == null)
            {
                return;
            }
            if (surface.navMeshData == null)
            {
                surface.BuildNavMesh();
            }
            else
            {
                surface.AddData(); // 二重には入らない
            }

            foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Include))
            {
                if (NavMesh.SamplePosition(agent.transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    agent.transform.position = hit.position;
                    agent.enabled = true;
                }
                else
                {
                    Debug.LogWarning($"[SkyCrossing] {agent.name} の近くに歩ける場所がありません。");
                }
            }
        }
    }
}
