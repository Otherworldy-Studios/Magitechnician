using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class VolumeText : MonoBehaviour
{
    [SerializeField] Slider slider;
    [SerializeField] TMP_Text text;


    public void OnEnable()
    {
        text.text = ((int)(slider.value * 10)).ToString();
    }
    public void UpdateNum()
    {
        text.text = ((int)(slider.value * 10)).ToString();
    }
}
