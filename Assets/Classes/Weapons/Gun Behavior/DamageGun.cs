using System.Collections;
using UnityEngine;

public class DamageGun : MonoBehaviour
{
    public float Damage;
    public float BulletRange;

    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform tracerOrigin;
    [SerializeField] private float crosshairSize = 8f;
    [SerializeField] private float crosshairThickness = 2f;
    [SerializeField] private float tracerDuration = 0.06f;

    private LineRenderer tracer;
    private Coroutine tracerCoroutine;

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        if (playerCamera == null)
        {
            Debug.LogError("DamageGun needs an assigned player camera or an enabled camera tagged MainCamera.", this);
        }

        tracer = GetComponent<LineRenderer>();
        if (tracer == null)
        {
            tracer = gameObject.AddComponent<LineRenderer>();
        }

        tracer.positionCount = 2;
        tracer.enabled = false;
        tracer.startWidth = 0.015f;
        tracer.endWidth = 0.015f;
        tracer.material = new Material(Shader.Find("Sprites/Default"));
        tracer.startColor = Color.yellow;
        tracer.endColor = Color.yellow;
    }

    private void OnGUI()
    {
        if (!ShouldShowGameplayHud())
        {
            return;
        }

        if (playerCamera == null)
        {
            return;
        }

        float centerX = Screen.width * 0.5f;
        float centerY = Screen.height * 0.5f;
        float gap = 4f;

        GUI.DrawTexture(new Rect(centerX - gap - crosshairSize, centerY - crosshairThickness * 0.5f,
            crosshairSize, crosshairThickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(centerX + gap, centerY - crosshairThickness * 0.5f,
            crosshairSize, crosshairThickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(centerX - crosshairThickness * 0.5f, centerY - gap - crosshairSize,
            crosshairThickness, crosshairSize), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(centerX - crosshairThickness * 0.5f, centerY + gap,
            crosshairThickness, crosshairSize), Texture2D.whiteTexture);
    }

    private void Update()
    {
        if (tracer != null && tracer.enabled && !ShouldShowGameplayHud())
        {
            tracer.enabled = false;
        }
    }

    public void Shoot()
    {
        if (!ShouldShowGameplayHud())
        {
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        Vector3 tracerStart = tracerOrigin != null ? tracerOrigin.position : transform.position;
        Vector3 tracerEnd = ray.origin + ray.direction * BulletRange;

        if (Physics.Raycast(ray, out RaycastHit hit, BulletRange))
        {
            tracerEnd = hit.point;

            // Enemy colliders are often on child objects rather than the Enemy root.
            Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
            if (enemy != null)
            {
                int currentWave = GameLoopManager.Instance != null
                    ? GameLoopManager.Instance.CurrentWaveNumber
                    : 0;
                enemy.Health -= Damage + currentWave;
            }
        }

        ShowTracer(tracerStart, tracerEnd);
    }

    private void ShowTracer(Vector3 start, Vector3 end)
    {
        if (tracer == null)
        {
            return;
        }

        tracer.enabled = true;
        tracer.SetPosition(0, start);
        tracer.SetPosition(1, end);

        if (tracerCoroutine != null)
        {
            StopCoroutine(tracerCoroutine);
        }

        tracerCoroutine = StartCoroutine(HideTracerAfterDelay());
    }

    private IEnumerator HideTracerAfterDelay()
    {
        yield return new WaitForSeconds(tracerDuration);
        tracer.enabled = false;
        tracerCoroutine = null;
    }

    private bool ShouldShowGameplayHud()
    {
        if (playerCamera == null || !playerCamera.enabled)
        {
            return false;
        }

        SwitchCameraMode cameraMode = FindFirstObjectByType<SwitchCameraMode>();
        if (cameraMode != null && cameraMode.topDownCamera != null && cameraMode.topDownCamera.enabled)
        {
            return false;
        }

        MainMenu menu = FindFirstObjectByType<MainMenu>();
        return menu == null || menu.IsGameplayActive;
    }
}
