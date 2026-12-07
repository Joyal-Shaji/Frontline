using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using Unity.Collections;
using UnityEngine.Jobs;
using Unity.Jobs;
using TMPro;

public class GameLoopManager : MonoBehaviour
{
    public static Vector3[] NodePositions;
    private static Queue<Enemy> EnemiesToRemove;

    public Transform NodeParent;
    public bool loopShouldEnd;
    [SerializeField] private TextAsset waveConfigurationFile;

    [Header("Menu and Wave Audio")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip menuButtonPressSound;
    [SerializeField] private AudioClip nextWaveButtonPressSound;
    [SerializeField] private AudioClip waveStartSound;

    [Header("HUD Text")]
    [SerializeField] private TMP_Text fpsWaveNumberText;
    [SerializeField] private TMP_Text editorWaveNumberText;
    [SerializeField] private TMP_Text fpsMoneyText;
    [SerializeField] private TMP_Text editorMoneyText;
    [SerializeField] private TMP_Text playerHealthText;

    public static GameLoopManager Instance { get; private set; }
    private WaveConfiguration waveConfiguration;
    private WaveStartInteractable waveButton;
    private int nextWaveIndex;
    private int pendingSpawns;
    private bool waveActive;
    private bool campaignComplete;
    private bool infiniteModeEnabled;
    private int money;
    private int playerHealth = 1000;
    private int waveClearRewardPending;

    public bool CanStartNextWave => !waveActive && waveConfiguration != null &&
        waveConfiguration.waves != null && waveConfiguration.waves.Length > 0 &&
        (nextWaveIndex < waveConfiguration.waves.Length || infiniteModeEnabled);
    public bool IsWaveActive => waveActive;
    public int CurrentWaveNumber => waveActive ? nextWaveIndex : nextWaveIndex + 1;

    public bool CanAfford(int amount)
    {
        return amount >= 0 && money >= amount;
    }

    public bool TrySpendMoney(int amount)
    {
        if (!CanAfford(amount))
        {
            return false;
        }

        money -= amount;
        RefreshHud();
        return true;
    }

    public void PlayMenuButtonPressSound()
    {
        PlayUISound(menuButtonPressSound);
    }

    public void PlayNextWaveButtonPressSound()
    {
        PlayUISound(nextWaveButtonPressSound);
    }

    private void Awake()
    {
        Instance = this;
        if (uiAudioSource != null)
        {
            uiAudioSource.ignoreListenerPause = true;
        }
    }

    void Start()
    {
        MainMenu.EnsureMenuExists();
        EnemiesToRemove = new Queue<Enemy>();
        EntitySummoner.Init();

        if (NodeParent == null)
        {
            Debug.LogError("GameLoopManager needs a NodeParent assigned.", this);
            enabled = false;
            return;
        }

        NodePositions = new Vector3[NodeParent.childCount];
        for (int i = 0; i < NodeParent.childCount; i++)
        {
            NodePositions[i] = NodeParent.GetChild(i).position;
        }

        LoadWaveConfiguration();
        RefreshHud();
        ConnectWaveButton();
        StartCoroutine(GameLoop());
    }

    private void Update()
    {
        if (waveActive && pendingSpawns == 0 && EntitySummoner.EnemiesInGame.Count == 0)
        {
            waveActive = false;
            Debug.Log($"Wave {nextWaveIndex} complete. Press the Next Wave button to continue.", this);
            AwardMoney(waveClearRewardPending);
            waveClearRewardPending = 0;
            if (!infiniteModeEnabled && nextWaveIndex >= waveConfiguration.waves.Length)
            {
                campaignComplete = true;
                MainMenu.Instance?.ShowVictory();
            }
            UpdateWaveButton();
        }
    }

    private void LoadWaveConfiguration()
    {
        if (waveConfigurationFile == null)
        {
            waveConfigurationFile = Resources.Load<TextAsset>("Waves");
        }

        if (waveConfigurationFile == null)
        {
            Debug.LogError("Wave config not found. Add Assets/Resources/Waves.json or assign the file in the Inspector.", this);
            return;
        }

        try
        {
            waveConfiguration = JsonUtility.FromJson<WaveConfiguration>(waveConfigurationFile.text);
        }
        catch (Exception exception)
        {
            Debug.LogError($"Could not parse wave config '{waveConfigurationFile.name}': {exception.Message}", this);
            return;
        }

        if (waveConfiguration == null || waveConfiguration.waves == null || waveConfiguration.waves.Length == 0)
        {
            Debug.LogError("Wave config must contain at least one wave.", this);
            waveConfiguration = null;
            return;
        }

        money = Mathf.Max(0, waveConfiguration.startingMoney);
        playerHealth = Mathf.Max(0, waveConfiguration.startingPlayerHealth);
    }

    private void ConnectWaveButton()
    {
        GameObject buttonObject = GameObject.Find("Next Wave Button");
        if (buttonObject == null)
        {
            Debug.LogWarning("No GameObject named 'Next Wave Button' was found; wave-start can still be called from code.", this);
            return;
        }

        waveButton = buttonObject.GetComponent<WaveStartInteractable>();
        if (waveButton == null)
        {
            waveButton = buttonObject.AddComponent<WaveStartInteractable>();
        }
        waveButton.Initialize(this);
    }

    private void UpdateWaveButton()
    {
        if (waveButton != null)
        {
            waveButton.SetAvailable(CanStartNextWave);
        }
    }

    public void StartNextWave()
    {
        if (!CanStartNextWave)
        {
            return;
        }

        PlayUISound(waveStartSound);
        int waveNumber = nextWaveIndex + 1;
        WaveDefinition wave = nextWaveIndex < waveConfiguration.waves.Length
            ? waveConfiguration.waves[nextWaveIndex]
            : CreateEndlessWave(waveNumber);
        nextWaveIndex++;
        waveActive = true;
        waveClearRewardPending = Mathf.Max(0, wave.clearReward);
        pendingSpawns = 0;

        if (wave.enemies != null)
        {
            foreach (WaveEnemyEntry entry in wave.enemies)
            {
                if (entry != null && entry.count > 0)
                {
                    pendingSpawns += entry.count;
                }
            }
        }

        Debug.Log($"Starting wave {nextWaveIndex} ({pendingSpawns} enemies).", this);
        RefreshHud();
        UpdateWaveButton();
        StartCoroutine(SpawnWave(wave));
    }

    public bool EnterInfiniteMode()
    {
        if (!campaignComplete || waveActive || waveConfiguration == null ||
            waveConfiguration.waves == null || nextWaveIndex < waveConfiguration.waves.Length)
        {
            return false;
        }

        infiniteModeEnabled = true;
        UpdateWaveButton();
        return true;
    }

    private WaveDefinition CreateEndlessWave(int waveNumber)
    {
        int endlessWaveNumber = waveNumber - waveConfiguration.waves.Length;
        float health = 100000f + 5000f * endlessWaveNumber;
        float speed = Mathf.Min(5f, 4.5f + 0.05f * endlessWaveNumber);
        int killReward = (int)Math.Min(int.MaxValue, 100L + 10L * endlessWaveNumber);
        int clearReward = (int)Math.Min(int.MaxValue, 1500L + 100L * endlessWaveNumber);
        int scoutCount = Mathf.Min(30, 3 + (endlessWaveNumber - 1) / 5);
        int bruteCount = Mathf.Min(15, 2 + (endlessWaveNumber - 1) / 10);
        int scoutReward = (int)Math.Min(int.MaxValue, 10L + 2L * endlessWaveNumber);
        int bruteReward = (int)Math.Min(int.MaxValue, 40L + 5L * endlessWaveNumber);

        return new WaveDefinition
        {
            spawnInterval = 0.5f,
            clearReward = clearReward,
            enemies = new[]
            {
                new WaveEnemyEntry
                {
                    enemyID = 1,
                    count = scoutCount,
                    health = 100f + 50f * endlessWaveNumber,
                    speed = Mathf.Min(6.5f, 5f + 0.05f * endlessWaveNumber),
                    killReward = scoutReward
                },
                new WaveEnemyEntry
                {
                    enemyID = 1,
                    count = bruteCount,
                    health = 1000f + 250f * endlessWaveNumber,
                    speed = Mathf.Min(4f, 1.5f + 0.02f * endlessWaveNumber),
                    killReward = bruteReward
                },
                new WaveEnemyEntry
                {
                    enemyID = 1,
                    count = 1,
                    health = health,
                    speed = speed,
                    killReward = killReward
                }
            }
        };
    }

    public void AwardMoney(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        money += amount;
        RefreshHud();
    }

    private void RefreshHud()
    {
        string waveText = $"Wave {CurrentWaveNumber}";
        string moneyText = $"Money: ${money}";
        string healthText = $"Health: {playerHealth}";

        if (fpsWaveNumberText != null) fpsWaveNumberText.text = waveText;
        if (editorWaveNumberText != null) editorWaveNumberText.text = waveText;
        if (fpsMoneyText != null) fpsMoneyText.text = moneyText;
        if (editorMoneyText != null) editorMoneyText.text = moneyText;
        if (playerHealthText != null) playerHealthText.text = healthText;
    }

    private void DamagePlayerForLeak(Enemy enemy)
    {
        if (enemy == null || enemy.Health <= 0f)
        {
            return;
        }

        int damage = Mathf.CeilToInt(enemy.Health);
        playerHealth = Mathf.Max(0, playerHealth - damage);
        RefreshHud();
        if (playerHealth == 0)
        {
            MainMenu.Instance?.ShowGameOver();
        }
    }

    private void PlayUISound(AudioClip clip)
    {
        if (uiAudioSource != null && clip != null)
        {
            uiAudioSource.PlayOneShot(clip);
        }
    }

    private IEnumerator SpawnWave(WaveDefinition wave)
    {
        float spawnInterval = Mathf.Max(0f, wave.spawnInterval);
        if (wave.enemies != null)
        {
            foreach (WaveEnemyEntry entry in wave.enemies)
            {
                if (entry == null || entry.count <= 0)
                {
                    continue;
                }

                for (int i = 0; i < entry.count; i++)
                {
                    EntitySummoner.SummonEnemy(entry.enemyID, entry.health, entry.speed, entry.killReward);
                    pendingSpawns--;

                    if (spawnInterval > 0f && pendingSpawns > 0)
                    {
                        yield return new WaitForSeconds(spawnInterval);
                    }
                }
            }
        }
    }

    private IEnumerator GameLoop()
    {
        while (!loopShouldEnd)
        {
            if (EntitySummoner.EnemiesInGame.Count == 0)
            {
                yield return null;
                continue;
            }

            NativeArray<Vector3> nodes = new NativeArray<Vector3>(NodePositions, Allocator.TempJob);
            NativeArray<float> enemySpeeds = new NativeArray<float>(EntitySummoner.EnemiesInGame.Count, Allocator.TempJob);
            NativeArray<int> nodeIndices = new NativeArray<int>(EntitySummoner.EnemiesInGame.Count, Allocator.TempJob);
            TransformAccessArray enemyAccess = new TransformAccessArray(EntitySummoner.EnemiesInGameTransforms.ToArray(), 2);

            for (int i = 0; i < EntitySummoner.EnemiesInGame.Count; i++)
            {
                enemySpeeds[i] = EntitySummoner.EnemiesInGame[i].speed;
                nodeIndices[i] = EntitySummoner.EnemiesInGame[i].NodeIndex;
            }

            MoveEnemiesJob moveJob = new MoveEnemiesJob
            {
                NodePositions = nodes,
                EnemySpeeds = enemySpeeds,
                NodeIndices = nodeIndices,
                deltaTime = Time.deltaTime
            };

            JobHandle moveJobHandle = moveJob.Schedule(enemyAccess);
            moveJobHandle.Complete();

            for (int i = 0; i < EntitySummoner.EnemiesInGame.Count; i++)
            {
                EntitySummoner.EnemiesInGame[i].NodeIndex = nodeIndices[i];
                if (nodeIndices[i] >= NodePositions.Length)
                {
                    EnqueEnemyToRemove(EntitySummoner.EnemiesInGame[i]);
                }
            }

            enemySpeeds.Dispose();
            nodeIndices.Dispose();
            enemyAccess.Dispose();
            nodes.Dispose();

            while (EnemiesToRemove.Count > 0)
            {
                Enemy escapedEnemy = EnemiesToRemove.Dequeue();
                DamagePlayerForLeak(escapedEnemy);
                EntitySummoner.RemoveEnemy(escapedEnemy);
            }

            yield return null;
        }
    }

    public static void EnqueEnemyToRemove(Enemy EnemyToRemove)
    {
        if (EnemyToRemove != null && EnemiesToRemove != null)
        {
            EnemiesToRemove.Enqueue(EnemyToRemove);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            NodePositions = null;
            EnemiesToRemove = null;
            EntitySummoner.Reset();
        }
    }
}

[Serializable]
public class WaveConfiguration
{
    public int startingMoney;
    public int startingPlayerHealth = 1000;
    public WaveDefinition[] waves;
}

[Serializable]
public class WaveDefinition
{
    public float spawnInterval = 1f;
    public int clearReward;
    public WaveEnemyEntry[] enemies;
}

[Serializable]
public class WaveEnemyEntry
{
    public int enemyID;
    public int count;
    public float health;
    public float speed;
    public int killReward;
}

public struct MoveEnemiesJob : IJobParallelForTransform
{
    [NativeDisableParallelForRestriction]
    public NativeArray<Vector3> NodePositions;
    [NativeDisableParallelForRestriction]
    public NativeArray<float> EnemySpeeds;
    [NativeDisableParallelForRestriction]
    public NativeArray<int> NodeIndices;
    public float deltaTime;

    public void Execute(int index, TransformAccess transform)
    {
        if (NodeIndices[index] < NodePositions.Length)
        {
            Vector3 PositionToMoveTo = NodePositions[NodeIndices[index]];
            transform.position = Vector3.MoveTowards(transform.position, PositionToMoveTo, EnemySpeeds[index] * deltaTime);

            if (transform.position == PositionToMoveTo)
            {
                NodeIndices[index]++;
            }
        }

    }
}