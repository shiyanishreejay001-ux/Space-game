using UnityEngine;

// Marker for a scannable checkpoint. Place on any scene object. Optionally follows
// a moving body (e.g. Earth) while keeping its starting offset, so a checkpoint
// "around Earth" stays around Earth as Earth orbits the Sun. Does not rotate.
public class MissionCheckpoint : MonoBehaviour
{
    [Tooltip("Optional. If set, this checkpoint keeps its starting offset from this transform.")]
    [SerializeField] private Transform follow;

    private Vector3 offset;

    public bool Scanned { get; private set; }
    public float ScanProgress { get; set; }

    void Start()
    {
        if (follow != null) offset = transform.position - follow.position;
    }

    void LateUpdate()
    {
        if (follow != null) transform.position = follow.position + offset;
    }

    public void MarkScanned()
    {
        Scanned = true;
        ScanProgress = 1f;
    }

    public void ResetScan()
    {
        Scanned = false;
        ScanProgress = 0f;
    }
}
