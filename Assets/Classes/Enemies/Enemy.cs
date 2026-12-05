using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;

public class Enemy : MonoBehaviour
{
    public int NodeIndex;
    public float maxHealth;
    public float health;
    public float speed;
    public int ID;
    private int killReward;
    [SerializeField] private TMP_Text healthDisplay;
    private float defaultMaxHealth;
    private float defaultSpeed;
    private bool defaultsCached;
    private Camera playerCamera;

    private void Awake()
    {
        CacheDefaults();
        if (healthDisplay == null)
        {
            healthDisplay = GetComponentInChildren<TMP_Text>(true);
        }

        SwitchCameraMode cameraMode = FindFirstObjectByType<SwitchCameraMode>();
        playerCamera = cameraMode != null && cameraMode.playerCamera != null
            ? cameraMode.playerCamera
            : Camera.main;
    }

    private void LateUpdate()
    {
        if (healthDisplay != null && playerCamera != null)
        {
            healthDisplay.transform.LookAt(playerCamera.transform.position, Vector3.up);
            healthDisplay.transform.Rotate(0f, 180f, 0f, Space.Self);
        }
    }

    public float Health
    {
        get { return health; }
        set
        {
            health = value;
            UpdateHealthDisplay();
            if (health <= 0)
            {
                if (EntitySummoner.EnemiesInGame != null && EntitySummoner.EnemiesInGame.Contains(this))
                {
                    GameLoopManager.Instance?.AwardMoney(killReward);
                    EntitySummoner.RemoveEnemy(this);
                }
            }
        }
    }

    public void Init(float healthOverride = 0f, float speedOverride = 0f, int killRewardOverride = 0)
    {
        CacheDefaults();
        maxHealth = defaultMaxHealth;
        speed = defaultSpeed;

        if (healthOverride > 0f)
        {
            maxHealth = healthOverride;
        }
        if (speedOverride > 0f)
        {
            speed = speedOverride;
        }

        killReward = Mathf.Max(0, killRewardOverride);
        health = maxHealth;
        UpdateHealthDisplay();
        transform.position = GameLoopManager.NodePositions[0];
        NodeIndex = 0;
    }

    private void UpdateHealthDisplay()
    {
        if (healthDisplay != null)
        {
            healthDisplay.text = $"{Mathf.CeilToInt(health)}/{Mathf.CeilToInt(maxHealth)}";
            float healthFraction = maxHealth > 0f ? health / maxHealth : 0f;
            healthDisplay.color = healthFraction <= 0.25f
                ? Color.red
                : healthFraction <= 0.75f ? Color.yellow : Color.green;
        }
    }

    private void CacheDefaults()
    {
        if (defaultsCached)
        {
            return;
        }

        defaultMaxHealth = maxHealth;
        defaultSpeed = speed;
        defaultsCached = true;
    }
}
