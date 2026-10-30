using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;

public class BomberAgent : Agent
{
    private QBombENV_sc env;
    private Pathfinder pathfinder;

    // 13 Hucre 
    private readonly Vector2Int[] observationPattern = new Vector2Int[]
    {
        // Mesafe 0 (Merkez)
        new Vector2Int(0, 0),

        // Mesafe 1 (3x3 Karenin geri kalani - 8 hucre)
        new Vector2Int(0, 1),   // Yukari
        new Vector2Int(0, -1),  // Asagi
        new Vector2Int(1, 0),   // Sag
        new Vector2Int(-1, 0),  // Sol
        new Vector2Int(1, 1),   // Sag-Ust
        new Vector2Int(-1, 1),  // Sol-Ust
        new Vector2Int(1, -1),  // Sag-Alt
        new Vector2Int(-1, -1), // Sol-Alt

        // Mesafe 2 (Sadece Arti Sekli - 4 hucre)
        new Vector2Int(0, 2),   // Yukari 2
        new Vector2Int(0, -2),  // Asagi 2
        new Vector2Int(2, 0),   // Sag 2
        new Vector2Int(-2, 0)   // Sol 2
    };

    public override void Initialize()
    {   
        env = FindObjectOfType<QBombENV_sc>();
        if (pathfinder == null) pathfinder = gameObject.AddComponent<Pathfinder>();
    }

    public override void OnEpisodeBegin()
    {
        env.Reset();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        float cellSize = env.cellSize;
        Vector2 agentPos = transform.position;

        // 1 birim tam cevre ve 2 birim uzaklik + seklindeki alanlar
        foreach (Vector2Int offset in observationPattern)
        {
            Vector2 scanPos = agentPos + new Vector2(offset.x * cellSize, offset.y * cellSize);

            bool isWall = false;
            bool isBreakable = false;
            bool isTarget = false;
            bool isBomb = false;
            float bombTimer = 0f; // 0: Yok, 0-1 arasi: patlama suresi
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
                    // Bombanin patlamasina ne kadar kaldi
                    SimpleBomb sb = hit.GetComponent<SimpleBomb>();

                    // +1 ekleyerek 0 olmamasini sagliyoruz (0 bomba yok demek)
                    // Ornegin 3 adimli bombada: 1/4, 2/4, 3/4, 4/4 gibi degerler alir
                    bombTimer = (float)(sb.currentStep + 1) / (sb.explosionSteps + 1);
                }
            }

            int checkX = env.gridX + offset.x;
            int checkY = env.gridY + offset.y;

            if (checkX >= 0 && checkX < env.width && checkY >= 0 && checkY < env.height)
            {
                isDangerous = env.dangerMap[checkX, checkY];
            }

            // Onehot kodlama ve Bomba zamani
            sensor.AddObservation(isWall ? 1f : 0f);
            sensor.AddObservation(isBreakable ? 1f : 0f);
            sensor.AddObservation(isTarget ? 1f : 0f);
            sensor.AddObservation(isBomb ? 1f : 0f);
            sensor.AddObservation(bombTimer);
            sensor.AddObservation(isDangerous ? 1f : 0f);

        }

        // hedefin yonu
        float relativeTargetX = (env.targetX - env.gridX) / (float)env.width;
        float relativeTargetY = (env.targetY - env.gridY) / (float)env.height;
        sensor.AddObservation(relativeTargetX);
        sensor.AddObservation(relativeTargetY);

        // hedefin mesafesi
        float manhattanDist = (Mathf.Abs(env.targetX - env.gridX) + Mathf.Abs(env.targetY - env.gridY));
        float normalizedDist = manhattanDist / (env.width + env.height);
        sensor.AddObservation(normalizedDist);

        // Tehlike durumu
        bool inDanger = pathfinder.IsInDanger(env.gridX, env.gridY);
        sensor.AddObservation(inDanger ? 1.0f : 0.0f);

        // Yol Acik, kapali
        bool pathClear = pathfinder != null && pathfinder.currentPathType == Pathfinder.PathType.Clear;
        sensor.AddObservation(pathClear ? 1f : 0f);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        int action = actions.DiscreteActions[0];

        // 1) Zaman cezasi (kucuk, her adimda)
        AddReward(-0.001f);

        // 2) Cevreyi adimla — odul ve bitis buradan geliyor
        var (reward, done) = env.Step(action);

        // 3) Cevrenin verdigi odulu ekle
        AddReward(reward);

        // 4) Bolum bittiyse kapat
        if (done) EndEpisode();
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var discrete = actionsOut.DiscreteActions;
        discrete[0] = 5; // varsayilan: bekle

        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))         discrete[0] = 0;
        else if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  discrete[0] = 1;
        else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) discrete[0] = 2;
        else if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  discrete[0] = 3;
        else if (Input.GetKey(KeyCode.Space))                                  discrete[0] = 4;
    }

}
