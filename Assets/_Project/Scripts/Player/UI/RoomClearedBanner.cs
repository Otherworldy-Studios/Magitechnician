using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomClearedBanner : MonoBehaviour
{
    [SerializeField]Image _bannerImage;
    [SerializeField] TMP_Text _bannerText;
    void OnEnable()
    {
        SoundController.Instance.PlaySFX("Room Clear", transform.position);
        StartCoroutine(Display());
    }

    IEnumerator Display()
    {
        _bannerImage.fillAmount = Mathf.Lerp(0, 1, 1f);
        if(_bannerImage.fillAmount >= 0.9f)
        {
            _bannerText.enabled = true;
        }
        yield return new WaitForSeconds(2);
        _bannerText.enabled = false;
        gameObject.SetActive(false);
    }
}
