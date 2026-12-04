using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public class Gun : MonoBehaviour
{
    public UnityEvent OnGunShoot;   // Event triggered when the gun is shot
    public float FireCooldown;  // Time in seconds between shots
    public bool isAutomatic;
    private float CurrentCooldown;  // Current cooldown timer
    public ParticleSystem MuzzleFlash;  // Particle system for muzzle flash effect
    [SerializeField] private AudioSource gunshotAudio;
    private SwitchCameraMode cameraMode;

    private void Awake()
    {
        cameraMode = FindFirstObjectByType<SwitchCameraMode>();
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.timeScale <= 0f ||
            (cameraMode != null && cameraMode.topDownCamera != null && cameraMode.topDownCamera.enabled))
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            bool fireInput = isAutomatic
                ? mouse.leftButton.isPressed
                : mouse.leftButton.wasPressedThisFrame;

            if (fireInput && CurrentCooldown <= 0f)
            {
                OnGunShoot?.Invoke();
                gunshotAudio?.Play();
                CurrentCooldown = Mathf.Max(0f, FireCooldown);
                MuzzleFlash?.Play();
            }
        }

        CurrentCooldown = Mathf.Max(0f, CurrentCooldown - Time.deltaTime);
    }
}
