using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum TowerTargetPriority
{
    ClosestEnemy,
    MostHealth,
    FastestEnemy
}

public enum TowerType
{
    Basic,
    Sniper,
    MultiTarget,
    Frost,
    AreaOfEffect
}

public class TowerBehavior : MonoBehaviour
{
    [Header("Combat")]
    [SerializeField] private TowerType towerType = TowerType.Basic;
    [SerializeField, Min(0)] private int towerCost = 100;
    [SerializeField, Min(0.1f)] private float range = 6.5f;
    [SerializeField, Min(0f)] private float damage = 20f;
    [SerializeField, Min(0.05f)] private float attacksPerSecond = 1f;
    [SerializeField, Min(0f)] private float turnSpeed = 360f;
    [SerializeField] private Transform turretHead;
    [SerializeField] private Transform turretMuzzle;
    [SerializeField] private AudioSource attackAudio;
    [SerializeField] private ParticleSystem attackParticles;
    [SerializeField, Min(0.01f)] private float turretTracerDuration = 0.06f;
    [SerializeField, Min(0.001f)] private float turretTracerWidth = 0.015f;
    [SerializeField] private TowerTargetPriority targetPriority = TowerTargetPriority.ClosestEnemy;
    [SerializeField, Min(1)] private int multiTargetCount = 3;
    [SerializeField, Min(0f)] private float multiTargetClusterRadius = 3.5f;
    [SerializeField, Min(0f)] private float frostSlowPerHit = 1f;
    [SerializeField, Min(0f)] private float frostMinimumSpeed = 0.3f;

    [Header("Range Indicator")]
    [SerializeField, Range(16, 128)] private int rangeCircleSegments = 64;
    [SerializeField, Range(0f, 1f)] private float rangeCircleOpacity = 0.1f;

    private float attackTimer;
    private GameObject rangeIndicator;
    private Mesh rangeIndicatorMesh;
    private Material rangeIndicatorMaterial;
    private MeshRenderer rangeIndicatorRenderer;
    private MeshFilter rangeIndicatorMeshFilter;
    private bool isPlacementPreview;
    private bool placementIsAffordable = true;

    public float Range => range;
    public int Cost => Mathf.Max(0, towerCost);
    public TowerTargetPriority TargetPriority => targetPriority;
    public float Damage => damage;
    public float AttacksPerSecond => attacksPerSecond;
    public TowerType Type => towerType;

    private void Awake()
    {
        FindTurretHead();
        attackTimer = 0f;
    }

    private void Update()
    {
        if (isPlacementPreview)
        {
            return;
        }

        if (towerType == TowerType.AreaOfEffect)
        {
            AttackAreaOfEffect();
            return;
        }

        Enemy target = towerType == TowerType.MultiTarget ? FindClosestEnemy() : FindTarget();
        if (target == null)
        {
            attackTimer = 0f;
            return;
        }

        if (towerType != TowerType.AreaOfEffect)
        {
            AimAt(target);
        }

        attackTimer += Time.deltaTime;
        float attackInterval = 1f / Mathf.Max(0.05f, attacksPerSecond);
        if (attackTimer >= attackInterval)
        {
            attackTimer -= attackInterval;
            PlayAttackAudio();
            if (towerType == TowerType.MultiTarget)
            {
                AttackCluster(target);
            }
            else
            {
                Transform muzzle = turretMuzzle != null ? turretMuzzle : turretHead;
                ShowTracer(muzzle, target.transform.position);
                ApplyHit(target, damage);
            }
        }
    }

    public void SetTargetPriority(TowerTargetPriority priority)
    {
        targetPriority = priority;
    }

    public void SetPlacementPreview(bool preview)
    {
        isPlacementPreview = preview;
        enabled = !preview;
        ShowRangeIndicator(preview);
        UpdateRangeIndicatorColor();
    }

    public void SetPlacementAffordable(bool affordable)
    {
        if (placementIsAffordable == affordable)
        {
            return;
        }

        placementIsAffordable = affordable;
        UpdateRangeIndicatorColor();
    }

    public void ShowRangeIndicator(bool visible)
    {
        EnsureRangeIndicator();
        rangeIndicator.SetActive(visible);
    }

    public void ShowTracer(Transform muzzle, Vector3 endPosition)
    {
        if (muzzle == null)
        {
            return;
        }

        GameObject tracerObject = new GameObject("Tower Tracer");
        tracerObject.transform.position = muzzle.position;

        LineRenderer tracer = tracerObject.AddComponent<LineRenderer>();
        tracer.positionCount = 2;
        tracer.SetPosition(0, muzzle.position);
        tracer.SetPosition(1, endPosition);
        tracer.startWidth = turretTracerWidth;
        tracer.endWidth = turretTracerWidth;
        tracer.material = new Material(Shader.Find("Sprites/Default"));
        tracer.startColor = Color.yellow;
        tracer.endColor = Color.yellow;

        Destroy(tracerObject, turretTracerDuration);
    }

    private void FindTurretHead()
    {
        if (turretMuzzle == null)
        {
            turretMuzzle = FindChildByName("Muzzle");
            if (turretMuzzle == null)
            {
                turretMuzzle = FindChildByName("Barrel");
            }
        }

        if (turretHead != null)
        {
            return;
        }

        Transform candidate = transform.Find("TurretStand/TurretHead");
        if (candidate == null)
        {
            candidate = transform.Find("TurretHead");
        }

        turretHead = candidate != null ? candidate : transform;
    }

    private Enemy FindTarget()
    {
        if (EntitySummoner.EnemiesInGame == null)
        {
            return null;
        }

        Enemy bestTarget = null;
        float bestValue = targetPriority == TowerTargetPriority.ClosestEnemy ? float.PositiveInfinity : float.NegativeInfinity;
        float rangeSquared = range * range;

        foreach (Enemy enemy in EntitySummoner.EnemiesInGame)
        {
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.Health <= 0f)
            {
                continue;
            }

            float distanceSquared = (enemy.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared > rangeSquared)
            {
                continue;
            }

            float value = targetPriority switch
            {
                TowerTargetPriority.MostHealth => enemy.Health,
                TowerTargetPriority.FastestEnemy => enemy.speed,
                _ => distanceSquared
            };

            bool isBetter = targetPriority == TowerTargetPriority.ClosestEnemy
                ? value < bestValue
                : value > bestValue;
            if (isBetter)
            {
                bestValue = value;
                bestTarget = enemy;
            }
        }

        return bestTarget;
    }

    private Enemy FindClosestEnemy()
    {
        Enemy closest = null;
        float closestDistanceSquared = range * range;
        if (EntitySummoner.EnemiesInGame == null)
        {
            return null;
        }

        foreach (Enemy enemy in EntitySummoner.EnemiesInGame)
        {
            if (!IsValidEnemy(enemy))
            {
                continue;
            }

            float distanceSquared = (enemy.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared <= closestDistanceSquared)
            {
                closestDistanceSquared = distanceSquared;
                closest = enemy;
            }
        }

        return closest;
    }

    private void AttackCluster(Enemy primaryTarget)
    {
        if (!IsValidEnemy(primaryTarget) || EntitySummoner.EnemiesInGame == null)
        {
            return;
        }

        float rangeSquared = range * range;
        float clusterRadiusSquared = multiTargetClusterRadius * multiTargetClusterRadius;
        Vector3 primaryDirection = primaryTarget.transform.position - transform.position;
        List<Enemy> cluster = new List<Enemy>(multiTargetCount) { primaryTarget };
        List<Enemy> nearbyEnemies = new List<Enemy>();

        foreach (Enemy enemy in EntitySummoner.EnemiesInGame)
        {
            if (enemy == primaryTarget || !IsValidEnemy(enemy))
            {
                continue;
            }

            Vector3 fromTower = enemy.transform.position - transform.position;
            Vector3 fromPrimary = enemy.transform.position - primaryTarget.transform.position;
            bool isSameSideOfTower = Vector3.Dot(fromTower, primaryDirection) >= 0f;
            if (isSameSideOfTower && fromTower.sqrMagnitude <= rangeSquared &&
                fromPrimary.sqrMagnitude <= clusterRadiusSquared)
            {
                nearbyEnemies.Add(enemy);
            }
        }

        nearbyEnemies.Sort((first, second) =>
            (first.transform.position - primaryTarget.transform.position).sqrMagnitude.CompareTo(
                (second.transform.position - primaryTarget.transform.position).sqrMagnitude));

        int additionalTargets = Mathf.Min(Mathf.Max(0, multiTargetCount - 1), nearbyEnemies.Count);
        for (int i = 0; i < additionalTargets; i++)
        {
            cluster.Add(nearbyEnemies[i]);
        }

        float damagePerEnemy = damage / cluster.Count;
        foreach (Enemy enemy in cluster)
        {
            Transform muzzle = turretMuzzle != null ? turretMuzzle : turretHead;
            ShowTracer(muzzle, enemy.transform.position);
            ApplyHit(enemy, damagePerEnemy);
        }
    }

    private void AttackAreaOfEffect()
    {
        if (EntitySummoner.EnemiesInGame == null)
        {
            attackTimer = 0f;
            return;
        }

        float rangeSquared = range * range;
        List<Enemy> targets = new List<Enemy>();
        foreach (Enemy enemy in EntitySummoner.EnemiesInGame)
        {
            if (IsValidEnemy(enemy) && (enemy.transform.position - transform.position).sqrMagnitude <= rangeSquared)
            {
                targets.Add(enemy);
            }
        }

        if (targets.Count == 0)
        {
            attackTimer = 0f;
            return;
        }

        attackTimer += Time.deltaTime;
        float attackInterval = 1f / Mathf.Max(0.05f, attacksPerSecond);
        if (attackTimer < attackInterval)
        {
            return;
        }

        attackTimer -= attackInterval;
        PlayAttackAudio();
        foreach (Enemy enemy in targets)
        {
            ApplyHit(enemy, damage);
        }
    }

    private void ApplyHit(Enemy enemy, float hitDamage)
    {
        if (!IsValidEnemy(enemy))
        {
            return;
        }

        enemy.Health -= hitDamage;
        if (towerType == TowerType.Frost && enemy.Health > 0f && enemy.speed > frostMinimumSpeed)
        {
            enemy.speed = Mathf.Max(frostMinimumSpeed, enemy.speed - frostSlowPerHit);
        }
    }

    private static bool IsValidEnemy(Enemy enemy)
    {
        return enemy != null && enemy.gameObject.activeInHierarchy && enemy.Health > 0f;
    }

    private void AimAt(Enemy target)
    {
        Vector3 direction = target.transform.position - turretHead.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion desiredRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        turretHead.rotation = Quaternion.RotateTowards(turretHead.rotation, desiredRotation, turnSpeed * Time.deltaTime);
    }

    private void EnsureRangeIndicator()
    {
        if (rangeIndicator != null)
        {
            return;
        }

        GameObject circle = new GameObject("Range Indicator");
        circle.transform.SetParent(transform, false);
        circle.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        rangeIndicatorMeshFilter = circle.AddComponent<MeshFilter>();
        rangeIndicatorRenderer = circle.AddComponent<MeshRenderer>();
        rangeIndicatorRenderer.shadowCastingMode = ShadowCastingMode.Off;
        rangeIndicatorRenderer.receiveShadows = false;
        rangeIndicatorRenderer.sortingOrder = 5000;

        rangeIndicator = circle;
        rangeIndicatorMesh = new Mesh { name = "Turret Range Disc" };
        rangeIndicatorMeshFilter.sharedMesh = rangeIndicatorMesh;

        Shader discShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (discShader == null)
        {
            discShader = Shader.Find("Sprites/Default");
        }

        if (discShader != null)
        {
            rangeIndicatorMaterial = new Material(discShader);
            rangeIndicatorMaterial.SetFloat("_Surface", 1f);
            rangeIndicatorMaterial.SetFloat("_Blend", 0f);
            rangeIndicatorMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            rangeIndicatorMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            rangeIndicatorMaterial.SetInt("_ZWrite", 0);
            rangeIndicatorMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
            rangeIndicatorMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rangeIndicatorMaterial.renderQueue = (int)RenderQueue.Transparent;
            rangeIndicatorRenderer.sharedMaterial = rangeIndicatorMaterial;
            UpdateRangeIndicatorColor();
        }

        rangeIndicator.SetActive(false);
        UpdateRangeCircle();
    }

    private void UpdateRangeIndicatorColor()
    {
        if (rangeIndicatorMaterial == null)
        {
            return;
        }

        Color color = isPlacementPreview && !placementIsAffordable
            ? new Color(1f, 0f, 0f, rangeCircleOpacity)
            : new Color(0.82f, 0.84f, 0.86f, rangeCircleOpacity);

        if (rangeIndicatorMaterial.HasProperty("_BaseColor"))
        {
            rangeIndicatorMaterial.SetColor("_BaseColor", color);
        }
        if (rangeIndicatorMaterial.HasProperty("_Color"))
        {
            rangeIndicatorMaterial.SetColor("_Color", color);
        }
    }

    private void UpdateRangeCircle()
    {
        if (rangeIndicatorMesh == null)
        {
            return;
        }

        int segments = Mathf.Max(3, rangeCircleSegments);
        Vector3[] vertices = new Vector3[segments + 1];
        int[] triangles = new int[segments * 3];
        vertices[0] = Vector3.zero;

        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * range, 0f, Mathf.Sin(angle) * range);

            int triangleIndex = i * 3;
            triangles[triangleIndex] = 0;
            triangles[triangleIndex + 1] = (i + 1) % segments + 1;
            triangles[triangleIndex + 2] = i + 1;
        }

        rangeIndicatorMesh.Clear();
        rangeIndicatorMesh.vertices = vertices;
        rangeIndicatorMesh.triangles = triangles;
        rangeIndicatorMesh.RecalculateNormals();
        rangeIndicatorMesh.RecalculateBounds();
    }

    private void OnValidate()
    {
        if (rangeIndicatorMesh != null)
        {
            UpdateRangeCircle();
        }
    }

    private void OnDestroy()
    {
        if (rangeIndicatorMesh != null)
            Destroy(rangeIndicatorMesh);
        if (rangeIndicatorMaterial != null)
            Destroy(rangeIndicatorMaterial);
    }

    private Transform FindChildByName(string childName)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name.Contains(childName))
            {
                return child;
            }
        }

        return null;
    }

    private void PlayAttackAudio()
    {
        if (attackAudio != null)
        {
            attackAudio.Play();
        }

        if (attackParticles != null)
        {
            attackParticles.Play();
        }
    }
}
