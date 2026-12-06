using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public class TowerPlacement : MonoBehaviour
{
    [SerializeField] private Camera editorCamera;
    [SerializeField] private LayerMask placementSurfaceMask = ~0;
    [Tooltip("Layers the placement ray passes through, such as invisible map borders.")]
    [SerializeField] private LayerMask ignoredPlacementLayers = 1 << 2;
    [SerializeField, Min(0f)] private float raycastDistance = 500f;
    [Header("Editor Button Audio")]
    [SerializeField] private AudioSource editorButtonAudioSource;
    [SerializeField] private AudioClip editorButtonPressSound;

    private GameObject currentPlacingTower;
    private GameObject currentPlacingTowerPrefab;
    private TowerBehavior selectedTower;
    private bool waitForMouseRelease;
    private bool currentPlacementIsValid;
    private static readonly Rect PriorityPanelRect = new Rect(20f, 20f, 300f, 330f);

    private void Awake()
    {
        EnsureInputSystemEventSystem();

        if (editorCamera == null)
        {
            SwitchCameraMode cameraMode = FindFirstObjectByType<SwitchCameraMode>();
            if (cameraMode != null)
            {
                editorCamera = cameraMode.topDownCamera;
            }
        }
    }

    private static void EnsureInputSystemEventSystem()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            eventSystem = FindFirstObjectByType<EventSystem>();
        }

        if (eventSystem == null)
        {
            eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
        }

        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
        }
    }

    private void Update()
    {
        if (editorCamera == null || !editorCamera.enabled)
        {
            CancelTowerPlacement();
            SelectTower(null);
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        if (currentPlacingTower == null)
        {
            if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI() && !IsPointerOverPriorityPanel(mouse.position.ReadValue()))
            {
                SelectTowerUnderPointer(mouse.position.ReadValue());
            }
            return;
        }

        if (waitForMouseRelease)
        {
            if (!mouse.leftButton.isPressed)
            {
                waitForMouseRelease = false;
            }

            return;
        }

        TowerBehavior placingTower = currentPlacingTower.GetComponent<TowerBehavior>();
        GameLoopManager gameLoopManager = GameLoopManager.Instance;
        bool canAffordTower = placingTower != null && gameLoopManager != null &&
            gameLoopManager.CanAfford(placingTower.Cost);
        if (placingTower != null)
        {
            placingTower.SetPlacementAffordable(canAffordTower);
        }

        Ray placementRay = editorCamera.ScreenPointToRay(mouse.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(
            placementRay,
            raycastDistance,
            placementSurfaceMask & ~ignoredPlacementLayers,
            QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (first, second) => first.distance.CompareTo(second.distance));

        // Find the first surface hit that is not part of the tower preview itself.
        foreach (RaycastHit hit in hits)
        {
            if ((ignoredPlacementLayers.value & (1 << hit.collider.gameObject.layer)) != 0)
            {
                continue;
            }

            if (hit.transform == currentPlacingTower.transform ||
                hit.transform.IsChildOf(currentPlacingTower.transform))
            {
                continue;
            }

            currentPlacingTower.transform.position = hit.point;
            // Only the designated CanPlace ground is valid; enemy and tower colliders are rejected too.
            currentPlacementIsValid = hit.collider.CompareTag("CanPlace") &&
                hit.collider.GetComponentInParent<Enemy>() == null &&
                hit.collider.GetComponentInParent<TowerBehavior>() == null;

            // Ignore clicks over UI; the UI click that selected the tower must not place it.
            if (currentPlacementIsValid && canAffordTower && mouse.leftButton.wasPressedThisFrame &&
                !IsPointerOverUI() && !IsPointerOverPriorityPanel(mouse.position.ReadValue()))
            {
                if (!gameLoopManager.TrySpendMoney(placingTower.Cost))
                {
                    placingTower.SetPlacementAffordable(false);
                    return;
                }

                placingTower.SetPlacementPreview(false);
                SelectTower(null);
                currentPlacingTower = null;
                currentPlacingTowerPrefab = null;
            }

            return;
        }
    }

    public void SetTowerToPlace(GameObject tower)
    {
        if (tower == null)
        {
            Debug.LogWarning("Cannot place a tower because no tower prefab was provided.", this);
            return;
        }

        PlayEditorButtonPressSound();

        if (currentPlacingTower != null && currentPlacingTowerPrefab == tower)
        {
            CancelTowerPlacement();
            return;
        }

        if (currentPlacingTower != null)
        {
            Destroy(currentPlacingTower);
        }

        SelectTower(null);

        currentPlacingTowerPrefab = tower;
        currentPlacingTower = Instantiate(tower, Vector3.zero, Quaternion.identity);
        TowerBehavior towerBehavior = currentPlacingTower.GetComponent<TowerBehavior>();
        if (towerBehavior != null)
        {
            towerBehavior.SetPlacementPreview(true);
        }
        currentPlacementIsValid = false;
        // Wait for the UI button click to finish before accepting a placement click.
        waitForMouseRelease = Mouse.current != null && Mouse.current.leftButton.isPressed;
    }

    private void CancelTowerPlacement()
    {
        if (currentPlacingTower != null)
        {
            Destroy(currentPlacingTower);
            currentPlacingTower = null;
        }

        currentPlacingTowerPrefab = null;
        currentPlacementIsValid = false;
        waitForMouseRelease = false;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void SelectTowerUnderPointer(Vector2 pointerPosition)
    {
        Ray ray = editorCamera.ScreenPointToRay(pointerPosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, raycastDistance, ~ignoredPlacementLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (first, second) => first.distance.CompareTo(second.distance));

        foreach (RaycastHit hit in hits)
        {
            TowerBehavior tower = hit.collider.GetComponentInParent<TowerBehavior>();
            if (tower != null)
            {
                SelectTower(tower);
                return;
            }
        }

        SelectTower(null);
    }

    private void SelectTower(TowerBehavior tower)
    {
        if (selectedTower == tower)
        {
            return;
        }

        if (selectedTower != null)
        {
            selectedTower.ShowRangeIndicator(false);
        }

        selectedTower = tower;
        if (selectedTower != null)
        {
            selectedTower.ShowRangeIndicator(true);
        }
    }

    private void OnGUI()
    {
        if (editorCamera == null || !editorCamera.enabled)
        {
            return;
        }

        bool isPlacingTower = currentPlacingTower != null;
        TowerBehavior towerInfo = isPlacingTower
            ? currentPlacingTower.GetComponent<TowerBehavior>()
            : selectedTower;
        if (towerInfo == null)
        {
            return;
        }

        GUI.Box(PriorityPanelRect, isPlacingTower ? "TOWER SELECTED" : "TURRET SETTINGS");
        GUI.Label(new Rect(35f, 52f, 270f, 24f), $"Type: {towerInfo.Type}  |  Cost: ${towerInfo.Cost}");
        GUI.Label(new Rect(35f, 76f, 270f, 24f), $"Range: {towerInfo.Range:0.0} m");
        GUI.Label(new Rect(35f, 100f, 270f, 24f), $"Damage: {towerInfo.Damage:0.#}");
        GUI.Label(new Rect(35f, 124f, 270f, 24f), $"Attacks per second: {towerInfo.AttacksPerSecond:0.##}");
        GUI.Label(new Rect(35f, 151f, 270f, 42f), GetTowerDescription(towerInfo.Type));

        if (!isPlacingTower && selectedTower != null && selectedTower.Type != TowerType.MultiTarget &&
            selectedTower.Type != TowerType.AreaOfEffect)
        {
            DrawPriorityButton(new Rect(35f, 198f, 270f, 28f), "Closest enemy", TowerTargetPriority.ClosestEnemy);
            DrawPriorityButton(new Rect(35f, 230f, 270f, 28f), "Most current health", TowerTargetPriority.MostHealth);
            DrawPriorityButton(new Rect(35f, 262f, 270f, 28f), "Fastest enemy", TowerTargetPriority.FastestEnemy);
        }

        if (!isPlacingTower && selectedTower != null && GUI.Button(new Rect(35f, 294f, 270f, 28f), "REMOVE TURRET"))
        {
            RemoveSelectedTower();
        }
    }

    private static string GetTowerDescription(TowerType towerType)
    {
        return towerType switch
        {
            TowerType.MultiTarget => "Targets the closest enemy and nearby enemies.",
            TowerType.Frost => "Damages enemies and slows survivors.",
            TowerType.AreaOfEffect => "Damages all enemies in range.",
            _ => "Attacks one enemy at a time."
        };
    }

    private void DrawPriorityButton(Rect rect, string label, TowerTargetPriority priority)
    {
        string buttonLabel = selectedTower.TargetPriority == priority ? $"✓  {label}" : label;
        if (GUI.Button(rect, buttonLabel))
        {
            PlayEditorButtonPressSound();
            selectedTower.SetTargetPriority(priority);
        }
    }

    private void PlayEditorButtonPressSound()
    {
        if (editorButtonAudioSource != null && editorButtonPressSound != null)
        {
            editorButtonAudioSource.PlayOneShot(editorButtonPressSound);
        }
    }

    private void RemoveSelectedTower()
    {
        if (selectedTower == null)
        {
            return;
        }

        PlayEditorButtonPressSound();
        TowerBehavior towerToRemove = selectedTower;
        selectedTower = null;
        towerToRemove.ShowRangeIndicator(false);
        Destroy(towerToRemove.gameObject);
    }

    private static bool IsPointerOverPriorityPanel(Vector2 pointerPosition)
    {
        Vector2 guiPosition = new Vector2(pointerPosition.x, Screen.height - pointerPosition.y);
        return PriorityPanelRect.Contains(guiPosition);
    }
}
