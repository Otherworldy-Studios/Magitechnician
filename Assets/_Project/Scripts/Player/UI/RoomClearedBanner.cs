using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomClearedBanner : MonoBehaviour
{
    [SerializeField] private Image _bannerImage;
    [SerializeField] private TMP_Text _bannerText;

    [Header("Timing")]
    [Tooltip("Seconds the banner takes to fill.")]
    [SerializeField, Min(0.01f)] private float _fillDuration = 0.4f;
    [Tooltip("How full the banner is when the text appears, from 0 to 1.")]
    [SerializeField, Range(0f, 1f)] private float _showTextAt = 0.9f;
    [Tooltip("Seconds the full banner stays on screen before it hides.")]
    [SerializeField, Min(0f)] private float _holdDuration = 2f;

    private void OnEnable()
    {
        _bannerImage.fillAmount = 0f;
        _bannerText.enabled = false;

        if (SoundController.HasInstance)
            SoundController.Instance.PlaySFX("Room Clear");

        StartCoroutine(Display());
    }

    private IEnumerator Display()
    {
        yield return new WaitForSeconds(1);
        float elapsed = 0f;
        while (elapsed < _fillDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            _bannerImage.fillAmount = Mathf.Clamp01(elapsed / _fillDuration);
            _bannerText.enabled = _bannerImage.fillAmount >= _showTextAt;
            yield return null;
        }

        _bannerImage.fillAmount = 1f;
        _bannerText.enabled = true;

        yield return new WaitForSecondsRealtime(_holdDuration);

        _bannerText.enabled = false;
        gameObject.SetActive(false);
    }
}