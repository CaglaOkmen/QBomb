using UnityEngine;
using UnityEngine.UI;

public class TrainingUI : MonoBehaviour
{
    [Header("References")]
    public BomberAgent agent;

    [Header("UI Text Fields")]
    public Text episodeText;
    public Text phaseText;
    public Text stepText;
    public Text totalRewardText;

    void Start()
    {
        if (agent == null)
            agent = FindObjectOfType<BomberAgent>();
    }

    void Update()
    {
        if (agent == null) return;

        if (episodeText != null)
            episodeText.text = $"Episode: {agent.EpisodeCount}";

        if (phaseText != null)
            phaseText.text = $"Phase: {agent.CurrentPhase}";

        if (stepText != null)
            stepText.text = $"Step: {agent.StepCount}";

        if (totalRewardText != null)
            totalRewardText.text = $"Total Reward: {agent.TotalRewardAccum:F3}";
    }
}
