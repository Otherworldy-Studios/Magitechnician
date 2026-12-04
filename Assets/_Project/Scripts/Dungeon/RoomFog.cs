using UnityEngine;
using _Project.Scripts.Dungeon;

public class RoomFog : MonoBehaviour
{
    [SerializeField] private Color _fogColor = Color.gray;
    [SerializeField] private float _fogStart = 20f;
    [SerializeField] private float _fogEnd = 50f;

    private Room _room;
    private GameManager _manager;
    private bool _fogActive;

    private bool _previousFog;
    private Color _previousColor;
    private FogMode _previousMode;
    private float _previousStart;
    private float _previousEnd;

    private void Start()
    {
        _room = GetComponentInParent<Room>();

        if (!GameManager.HasInstance || _room == null)
        {
            return;
        }

        _manager = GameManager.Instance;
        _manager.OnRoomEntered += HandleRoomEntered;

        HandleRoomEntered(_manager.CurrentRoom);
    }

    private void HandleRoomEntered(Room room)
    {
        if (room == _room)
        {
            if (_fogActive) return;

            _previousFog = RenderSettings.fog;
            _previousColor = RenderSettings.fogColor;
            _previousMode = RenderSettings.fogMode;
            _previousStart = RenderSettings.fogStartDistance;
            _previousEnd = RenderSettings.fogEndDistance;

            RenderSettings.fog = true;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;

            _fogActive = true;
        }
        else
        {
            RestoreFog();
        }
    }

    private void RestoreFog()
    {
        if (!_fogActive) return;

        RenderSettings.fog = _previousFog;
        RenderSettings.fogColor = _previousColor;
        RenderSettings.fogMode = _previousMode;
        RenderSettings.fogStartDistance = _previousStart;
        RenderSettings.fogEndDistance = _previousEnd;

        _fogActive = false;
    }

    private void OnDestroy()
    {
        if (_manager != null)
        {
            _manager.OnRoomEntered -= HandleRoomEntered;
        }

        RestoreFog();
    }
}