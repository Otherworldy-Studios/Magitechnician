using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shown when the run ends in a loss. Shows the run time and several other
/// stats during gameplay which is used in a calculation which determines player ranking.
/// Also has a button back to the Hub.</summary>
public class DeathScreen : UIScreen
{
    [Serializable]
    private struct Rank
    {
        [SerializeField] private string _letter;
        [SerializeField] private Color _color;
        [Tooltip("The lowest score that earns this rank.")]
        [SerializeField, Min(0)] private int _minScore;

        public Rank(string letter, Color color, int minScore)
        {
            _letter = letter;
            _color = color;
            _minScore = minScore;
        }

        public string Letter => _letter;
        public Color Color => _color;
        public int MinScore => _minScore;
    }

    [Header("Buttons")]
    [SerializeField] private Button _hubButton;

    [Header("Text Objects")]
    [SerializeField] private TMP_Text _runTimeText;
    [SerializeField] private TMP_Text _crystalsCollectedText;
    [SerializeField] private TMP_Text _damageTakenText;
    [SerializeField] private TMP_Text _damageDealtText;
    [SerializeField] private TMP_Text _enemiesKilledText;
    [SerializeField] private TMP_Text _totalScoreText;
    [SerializeField] private TMP_Text _statsText;

    [Header("Rank")]
    [SerializeField] private TMP_Text _finalRankText;
    [Tooltip("Ranks in ascending order, lowest rank first.")]
    [SerializeField]
    private Rank[] _ranks =
    {
        new("F", new Color(0.6f, 0.6f, 0.6f), 0),
        new("D", new Color(0.85f, 0.3f, 0.25f), 2000),
        new("C", new Color(0.95f, 0.6f, 0.2f), 5000),
        new("B", new Color(0.95f, 0.85f, 0.3f), 9000),
        new("A", new Color(0.4f, 0.85f, 0.4f), 14000),
        new("S", new Color(1f, 0.75f, 0.1f), 20000)
    };
    [Tooltip("The background. Not read by this script.")]
    [SerializeField] private Image _deathImage;

    [Header("Score")]
    [Tooltip("Points per crystal collected.")]
    [SerializeField, Min(0f)] private float _crystalsCollectedMultiplier = 5f;
    [Tooltip("Points per point of damage dealt.")]
    [SerializeField, Min(0f)] private float _damageDealtMultiplier = 1f;
    [Tooltip("Points per enemy killed.")]
    [SerializeField, Min(0f)] private float _enemiesKilledMultiplier = 100f;
    [Tooltip("Points per room cleared.")]
    [SerializeField, Min(0f)] private float _roomsClearedMultiplier = 250f;
    [Tooltip("Points lost per point of damage taken.")]
    [SerializeField, Min(0f)] private float _damageTakenMultiplier = 2f;

    [Header("Crystal Reward")]
    [Tooltip("Bonus crystals are this times the square root of the score.")]
    [SerializeField, Min(0f)] private float _crystalRewardFactor = 0.44f;
    [SerializeField, Min(0)] private int _minCrystalsToGive = 20;

    private bool _rewardGiven;

    private void Awake()
    {
        _hubButton.onClick.AddListener(OnHub);
    }

    protected override void OnShown()
    {
        RunStats stats = GameManager.Instance.RunStats;
        int score = TotalScoreCalculation(stats);
        int crystalsToGive = Mathf.Max(_minCrystalsToGive, Mathf.RoundToInt(_crystalRewardFactor * Mathf.Sqrt(score)));

        _runTimeText.text = $"{FormatTime(GameManager.Instance.EndTime)}";
        _crystalsCollectedText.text = $"{stats.CrystalsCollected} (+{crystalsToGive} bonus)";
        _damageTakenText.text = $"{stats.DamageTaken}";
        _damageDealtText.text = $"{stats.DamageDealt}";
        _enemiesKilledText.text = $"{stats.EnemiesKilled}";
        _totalScoreText.text = $"{score}";
        //_statsText.text = stats.RoomTimes.Count == 0
         //   ? "Room Times: N/A"
         //   : $"Room Times: {string.Join(", ", stats.RoomTimes.Select(time => $"{time:F1}s"))}";

        ShowRank(score);
        GiveReward(crystalsToGive);
    }

    private void OnHub()
    {
        _rewardGiven = false;
        UIManager.Instance.ResetButtonPressed();
    }

    private void GiveReward(int crystals)
    {
        if (_rewardGiven) return;

        GameObject player = GameManager.Instance.Player;
        PlayerRoot root = player != null ? player.GetComponent<PlayerRoot>() : null;
        if (root == null || root.Inventory == null)
        {
            Debug.LogWarning("DeathScreen couldn't find the player's Inventory, so no bonus crystals were given.", this);
            return;
        }

        root.Inventory.AddCrystals(crystals);
        _rewardGiven = true;
    }

    /// <summary>
    /// Adds crystals, damage dealt, kills, and rooms cleared, and subtracts damage taken, each times its multiplier.
    /// Run time doesn't count on a loss. Never below 0.
    /// </summary>
    private int TotalScoreCalculation(RunStats stats)
    {
        float score =
            stats.CrystalsCollected * _crystalsCollectedMultiplier +
            stats.DamageDealt * _damageDealtMultiplier +
            stats.EnemiesKilled * _enemiesKilledMultiplier +
            stats.RoomsCleared * _roomsClearedMultiplier -
            stats.DamageTaken * _damageTakenMultiplier;

        return Mathf.Max(0, Mathf.RoundToInt(score));
    }

    /// <summary>Shows the highest rank in _ranks whose Min Score the score reaches, in that rank's color.</summary>
    private void ShowRank(int score)
    {
        if (_ranks == null || _ranks.Length == 0)
        {
            Debug.LogWarning("The Ranks array is empty. Check the DeathScreen in UIManager.", this);
            _finalRankText.text = "";
            return;
        }

        Rank earned = _ranks[0];
        foreach (Rank rank in _ranks)
        {
            if (score >= rank.MinScore) earned = rank;
        }

        _finalRankText.text = earned.Letter;
        _finalRankText.color = earned.Color;
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{total / 60}:{total % 60:00}";
    }
}