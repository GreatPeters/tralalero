using System.Collections.Generic;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    public enum BulletKind { Water, Bomb }

    public class BulletPooler : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject bulletPrefab;        // Water
        [SerializeField] private GameObject bulletPrefab_bomb;   // Bomb

        [Header("Pool Size (per kind)")]
        [SerializeField] private int poolSize = 100;

        // 종류별 큐
        private readonly Queue<GameObject> poolWater = new Queue<GameObject>();
        private readonly Queue<GameObject> poolBomb = new Queue<GameObject>();

        // 어떤 bullet이 어떤 kind인지 역추적용
        private readonly Dictionary<GameObject, BulletKind> reverse = new Dictionary<GameObject, BulletKind>();
        private readonly HashSet<GameObject> queued = new HashSet<GameObject>();
        private readonly Dictionary<GameObject,BulletScript> singleProjectiles = new();
        internal BulletScript Projectile(GameObject root)
            => singleProjectiles.TryGetValue(root,out var shot) && shot && shot.gameObject.activeInHierarchy
                ? shot : root.GetComponentInChildren<BulletScript>();

        private void Awake()
        {
            // Water 사전 빌드
            for (int i = 0; i < poolSize; ++i)
                EnqueueNew(BulletKind.Water);

            // Bomb 사전 빌드
            for (int i = 0; i < poolSize; ++i)
                EnqueueNew(BulletKind.Bomb);
        }

        private GameObject Create(BulletKind kind)
        {
            GameObject prefab = kind == BulletKind.Water ? bulletPrefab : bulletPrefab_bomb;
            if (prefab == null) return null;

            var obj = Instantiate(prefab, transform);
            obj.SetActive(false);
            var projectiles=obj.GetComponentsInChildren<BulletScript>(true);
            foreach (var projectile in projectiles)
                projectile.BindPool(this);
            if(projectiles.Length==1)singleProjectiles[obj]=projectiles[0];
            reverse[obj] = kind;
            return obj;
        }

        private void EnqueueNew(BulletKind kind)
        {
            var obj = Create(kind);
            if (obj == null) return;
            queued.Add(obj);
            if (kind == BulletKind.Water) poolWater.Enqueue(obj);
            else poolBomb.Enqueue(obj);
        }

        private Queue<GameObject> GetQueue(BulletKind kind)
        {
            return kind == BulletKind.Water ? poolWater : poolBomb;
        }

        // ✅ 새 API: 종류 지정해서 꺼내기
        public GameObject Get(BulletKind kind, Transform callerTransform)
        {
            if (callerTransform == null) return null;
            var q = GetQueue(kind);
            if (q.Count == 0) EnqueueNew(kind); // 필요시 1개 확장

            if (q.Count == 0) return null;     // prefab 미지정 등 안전장치

            var bullet = q.Dequeue();
            queued.Remove(bullet);
            bullet.SetActive(true);
            bullet.transform.SetParent(callerTransform);
            bullet.transform.position = callerTransform.position;
            return bullet;
        }

        // ✅ 새 API: 어떤 종류였는지 자동 판별해 반납
        public void Return(GameObject bullet)
        {
            // A stale contact must not queue a root twice or destroy an unregistered child.
            if (!bullet || !reverse.TryGetValue(bullet, out var kind) || !queued.Add(bullet)) return;

            bullet.SetActive(false);
            bullet.transform.SetParent(transform);
            bullet.transform.position = transform.position;

            GetQueue(kind).Enqueue(bullet);
        }

        // ⏪ 하위 호환(예전 코드 유지 시): 기본 Water로 꺼내기
        public GameObject GetObjectFromPool_Bullet(Transform callerTransform)
        {
            return Get(BulletKind.Water, callerTransform);
        }

        // ⏪ 하위 호환(예전 코드 유지 시): 자동 판별 반납
        public void ReturnObjectToPool_Bullet(GameObject bullet)
        {
            Return(bullet);
        }
    }
}
