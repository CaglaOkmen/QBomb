using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.IO;
#endif

public class BomberAgent : Agent
{
    private QBombENV_sc env;
    private Pathfinder pathfinder;

    [Header("Guvenlik Modu")]
    public bool useSafetyRule = true;

    // --- DETAYLI ANALİZ SAYAÇLARI ---
    private float totalRewardAccum = 0;
    private int stepCount = 0;
    private int episodeCount = 0;
    private int safetyTriggerCount = 0;
    private int currentPhase = 1;
    private string csvFilePath;

    public int EpisodeCount => episodeCount;
    public int StepCount => stepCount;
    public int CurrentPhase => currentPhase;
    public float TotalRewardAccum => totalRewardAccum;
    public int SafetyTriggerCount => safetyTriggerCount;

    // 13 Hucre paterni...
    private readonly Vector2Int[] observationPattern = new Vector2Int[]
    {
        new Vector2Int(0, 0),
        new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0),
        new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1),
        new Vector2Int(0, 2), new Vector2Int(0, -2), new Vector2Int(2, 0), new Vector2Int(-2, 0)
    };

    public override void Initialize()
    {   
        MaxStep = 400;
        env = FindObjectOfType<QBombENV_sc>();
        if (pathfinder == null) pathfinder = gameObject.AddComponent<Pathfinder>();

#if !UNITY_WEBGL || UNITY_EDITOR
        string folderPath = Path.Combine(Application.dataPath, "..", "Logs");
        if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);
        csvFilePath = Path.Combine(folderPath, "mlagents_episodes.csv");
        if (!File.Exists(csvFilePath))
            File.WriteAllText(csvFilePath, "Episode;Phase;Outcome;Steps;TotalReward;SafetyTriggers\n");
#endif
    }

    public override void OnEpisodeBegin()
    {
        totalRewardAccum = 0;
        stepCount = 0;
        safetyTriggerCount = 0;
        currentPhase = (int)Academy.Instance.EnvironmentParameters.GetWithDefault("curriculum_phase", 1f);
        env.Reset();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // (Gözlem kodunuz aynı kalıyor...)
        float cellSize = env.cellSize;
        Vector2 agentPos = transform.position;

        foreach (Vector2Int offset in observationPattern)
        {
            Vector2 scanPos = agentPos + new Vector2(offset.x * cellSize, offset.y * cellSize);
            bool isWall = false, isBreakable = false, isTarget = false, isBomb = false;
            float bombTimer = 0f;
            bool isDangerous = false;

            Collider2D hit = Physics2D.OverlapBox(scanPos, Vector2.one * (cellSize * 0.9f), 0);
            if (hit != null)
            {
                if (hit.CompareTag("wall")) isWall = true;
                else if (hit.CompareTag("breakable")) isBreakable = true;
                else if (hit.CompareTag("target")) isTarget = true;
                else if (hit.CompareTag("bomb"))
                {
                    isBomb = true;
                    SimpleBomb sb = hit.GetComponent<SimpleBomb>();
                    bombTimer = (float)(sb.currentStep + 1) / (sb.explosionSteps + 1);
                }
            }

            int checkX = env.gridX + offset.x;
            int checkY = env.gridY + offset.y;
            if (checkX >= 0 && checkX < env.width && checkY >= 0 && checkY < env.height)
                isDangerous = env.dangerMap[checkX, checkY];

            sensor.AddObservation(isWall ? 1f : 0f);
            sensor.AddObservation(isBreakable ? 1f : 0f);
            sensor.AddObservation(isTarget ? 1f : 0f);
            sensor.AddObservation(isBomb ? 1f : 0f);
            sensor.AddObservation(bombTimer);
            sensor.AddObservation(isDangerous ? 1f : 0f);
        }

        sensor.AddObservation((env.targetX - env.gridX) / (float)env.width);
        sensor.AddObservation((env.targetY - env.gridY) / (float)env.height);
        sensor.AddObservation((Mathf.Abs(env.targetX - env.gridX) + Mathf.Abs(env.targetY - env.gridY)) / (float)(env.width + env.height));
        sensor.AddObservation(pathfinder.IsInDanger(env.gridX, env.gridY) ? 1.0f : 0.0f);
        sensor.AddObservation((pathfinder != null && pathfinder.currentPathType == Pathfinder.PathType.Clear) ? 1f : 0f);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        int action = actions.DiscreteActions[0];
        stepCount++;

        bool safetyTriggered = false;
        if (useSafetyRule && pathfinder != null && pathfinder.IsInDanger(env.gridX, env.gridY))
        {
            int safeMove = pathfinder.GetSafeMove(env.gridX, env.gridY);
            if (safeMove != -1)
            {
                action = safeMove;
                safetyTriggered = true;
                safetyTriggerCount++;
            }
        }

        var (reward, done) = env.Step(action);
        AddReward(reward);
        totalRewardAccum += reward;

        // Bölüm bittiğinde detaylı rapor yazdır ve CSV'ye kaydet
        if (done || stepCount >= MaxStep)
        {
            episodeCount++;
            int phase = (int)Academy.Instance.EnvironmentParameters.GetWithDefault("curriculum_phase", 1f);
            string outcome = done ? (env.kill ? "WIN" : "DEATH") : "TIMEOUT";
            string bitisNedeni = done ? (env.kill ? "<color=green>KAZANDI</color>" : "<color=red>ÖLDÜ</color>") : "<color=yellow>TIMEOUT</color>";
            Debug.Log($"[EPISODE SONU] Ep: {episodeCount} | Ph: {phase} | Neden: {bitisNedeni} | Adım: {stepCount} | Toplam Ödül: {totalRewardAccum:F2} | Güvenlik Sayısı: {safetyTriggerCount} | Son Adım Güvenlik: {safetyTriggered}");

#if !UNITY_WEBGL || UNITY_EDITOR
            if (!string.IsNullOrEmpty(csvFilePath))
            {
                string line = $"{episodeCount};{phase};{outcome};{stepCount};{totalRewardAccum:F4};{safetyTriggerCount}\n";
                File.AppendAllText(csvFilePath, line);
            }
#endif
            EndEpisode();
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var discrete = actionsOut.DiscreteActions;
        discrete[0] = 5;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) discrete[0] = 0;
        else if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) discrete[0] = 1;
        else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) discrete[0] = 2;
        else if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) discrete[0] = 3;
        else if (Input.GetKey(KeyCode.Space)) discrete[0] = 4;
    }
}