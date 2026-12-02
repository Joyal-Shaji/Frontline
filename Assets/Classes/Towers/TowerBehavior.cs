using UnityEngine;
using UnityEngine.Rendering;

public enum TowerTargetPriority
{
    ClosestEnemy,
    MostHealth,
    FastestEnemy
}

public class TowerBehavior : MonoBehaviour
{
    [Header("Combat")]
    [SerializeField, Min(0.1f)] private float range = 8f;
    [SerializeField, Min(0f)] private float damage = 20f;
    [SerializeField, Min(0.05f)] private float attacksPerSecond = 1f;
    [SerializeField, Min(0f)] private float turnSpeed = 360f;
    [SerializeField] private Transform turretHead;
    [SerializeField] private TowerTargetPriority targetPriority = TowerTargetPriority.ClosestEnemy;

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

    public float Range => range;
    public TowerTargetPriority TargetPriority => targetPriority;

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

        Enemy target = FindTarget();
        if (target == null)
        {
            attackTimer = 0f;
            return;
        }

        AimAt(target);
        attackTimer += Time.deltaTime;
        float attackInterval = 1f / Mathf.Max(0.05f, attacksPerSecond);
        if (attackTimer >= attackInterval)
        {
            attackTimer -= attackInterval;
            target.Health -= damage;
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
    }

    public void ShowRangeIndicator(bool visible)
    {
        EnsureRangeIndicator();
        rangeIndicator.SetActive(visible);
    }

    private void FindTurretHead()
    {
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
            Color color = new Color(0.82f, 0.84f, 0.86f, rangeCircleOpacity);
            if (rangeIndicatorMaterial.HasProperty("_BaseColor"))
            {
                rangeIndicatorMaterial.SetColor("_BaseColor", color);
            }
            if (rangeIndicatorMaterial.HasProperty("_Color"))
            {
                rangeIndicatorMaterial.SetColor("_Color", color);
            }

            rangeIndicatorMaterial.SetFloat("_Surface", 1f);
            rangeIndicatorMaterial.SetFloat("_Blend", 0f);
            rangeIndicatorMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            rangeIndicatorMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            rangeIndicatorMaterial.SetInt("_ZWrite", 0);
            rangeIndicatorMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
            rangeIndicatorMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rangeIndicatorMaterial.renderQueue = (int)RenderQueue.Transparent;
            rangeIndicatorRenderer.sharedMaterial = rangeIndicatorMaterial;
        }

        rangeIndicator.SetActive(false);
        UpdateRangeCircle();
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
}
