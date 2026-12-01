using TMPro;
using UnityEngine;

public class LoadingScreen : UIScreen
{
    [Header("Text")]
    [SerializeField] private TMP_Text _loadingText;
    [SerializeField] private string _loadingLabel = "Loading";
    [Tooltip("Seconds between each added dot.")]
    [SerializeField, Min(0.05f)] private float _dotInterval = 0.35f;
    [SerializeField, Range(1, 5)] private int _maxDots = 3;


    private float _elapsed;

    public override void Show()
    {
        base.Show();

        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group != null) group.alpha = 1f;
    }

    protected override void OnShown()
    {
        _elapsed = 0f;
        UpdateText();

    }

    private void Update()
    {
        _elapsed += Time.unscaledDeltaTime;
        UpdateText();
    }

    private void UpdateText()
    {
        if (_loadingText == null) return;

        int dots = Mathf.FloorToInt(_elapsed / _dotInterval) % (_maxDots + 1);
        _loadingText.text = _loadingLabel + new string('.', dots);
    }
}