using System;
using TMPro;
using UnityEngine;

public class CurrentGunPanel : MonoBehaviour
{
    [Serializable]
    private class PartRow
    {
        [SerializeField] private GunPartType _type;
        [SerializeField] private ItemSlotUI _slot;
        [SerializeField] private TMP_Text _nameText;
        [Tooltip("Turned on when the selected reward goes in this socket, such as a glow and a \"Replaces\" label.")]
        [SerializeField] private GameObject _replaceHighlight;

        public GunPartType Type => _type;
        public ItemSlotUI Slot => _slot;
        public TMP_Text NameText => _nameText;
        public GameObject ReplaceHighlight => _replaceHighlight;
    }

    [Tooltip("One row per socket, in the order they're shown.")]
    [SerializeField] private PartRow[] _rows = Array.Empty<PartRow>();
    [SerializeField] private string _emptyName = "Empty";

    public void Show(Gun gun)
    {
        foreach (PartRow row in _rows)
        {
            bool hasSocket = gun != null && gun.HasSocket(row.Type);
            GunPart part = hasSocket ? gun.GetEquippedPart(row.Type) : null;

            if (row.Slot != null)
                row.Slot.SetItem(part);

            if (row.NameText != null)
                row.NameText.text = part != null ? part.PartName : _emptyName;
        }

        Highlight(null);
    }

    public void Highlight(GunPart selectedPart)
    {
        foreach (PartRow row in _rows)
        {
            if (row.ReplaceHighlight == null) continue;

            bool replaces = selectedPart != null && selectedPart.PartType == row.Type;
            row.ReplaceHighlight.SetActive(replaces);
        }
    }

    public void Hide()
    {
        foreach (PartRow row in _rows)
        {
            if (row.Slot != null)
                row.Slot.Clear();

            if (row.ReplaceHighlight != null)
                row.ReplaceHighlight.SetActive(false);
        }
    }
}